#!/usr/bin/env python3
"""Deterministic, fail-closed diff-based governance classifier for Bethuya PRs.

Uses Python standard library only. Never prints raw diff lines, secrets, or PII.
"""

from __future__ import annotations

import argparse
import json
import re
import subprocess
import sys
from dataclasses import dataclass, field
from pathlib import Path
from typing import Iterable

SCHEMA_VERSION = 1

GATE_GOVERNANCE = "Governance"
GATE_SECURITY = "Security"
GATE_CONTRACT = "Contract"
GATE_DATA_MIGRATIONS = "Data:Migrations"
GATE_DATA_OTHER = "Data:Other"
GATE_PRODUCTION = "Production"

ALL_GATES = (
    GATE_GOVERNANCE,
    GATE_SECURITY,
    GATE_CONTRACT,
    GATE_DATA_MIGRATIONS,
    GATE_DATA_OTHER,
    GATE_PRODUCTION,
)

LOW_RISK_LABELS = frozenset(
    {
        "light",
        "tier:light",
        "tier/light",
        "docs-only",
        "doc-only",
        "low-risk",
        "risk:low",
        "trivial",
    }
)

_DIFF_GIT_HEADER_RE = re.compile(r"^diff --git (.+)$")
_HUNK_HEADER_RE = re.compile(r"^@@ -(\d+)(?:,(\d+))? \+(\d+)(?:,(\d+))? @@(?: .*)?$")
_INDEX_RE = re.compile(r"^index [0-9a-fA-F]+\.\.[0-9a-fA-F]+(?: [0-7]{6})?$")
_MODE_RE = re.compile(r"^(?:old|new|new file|deleted file) mode [0-7]{6}$")
_SIMILARITY_RE = re.compile(r"^(?:similarity|dissimilarity) index \d+%$")
_BINARY_FILES_RE = re.compile(r"^Binary files .+ and .+ differ$")

_REQUIRE_AUTH_CALL_RE = re.compile(r"\.RequireAuthorization\s*\(")
_MIDDLEWARE_AUTH_CALL_RE = re.compile(
    r"\b(UseAuthentication|UseAuthorization|UseBethuyaAuthentication|UseSecurityDefaults)\s*\("
)
_ALLOW_ANON_CALL_RE = re.compile(r"\bAllowAnonymous\s*\(")
_DISABLE_ANTIFORGERY_RE = re.compile(r"\b(?:DisableAntiforgery\s*\(|IgnoreAntiforgeryToken\b)")
_RENDERMODE_RE = re.compile(r"@rendermode\b")
_REFIT_ATTR_RE = re.compile(r"\[\s*(?:Get|Post|Put|Patch|Delete|Head)\s*\(")
_ATTR_TARGET_PREFIX_RE = re.compile(
    r"^(?:assembly|module|field|event|method|param|property|return|type)\s*:\s*",
    re.IGNORECASE,
)
_ATTR_QUALIFIED_NAME_RE = re.compile(r"^(?:global::)?(?:[A-Za-z_]\w*\.)*([A-Za-z_]\w*)$")
_MULTILINE_ATTR_FRAGMENT_RE = re.compile(
    r"^\s*(?:,\s*)?(?:(?:assembly|module|field|event|method|param|property|return|type)\s*:\s*)?"
    r"(?:global::)?(?:[A-Za-z_]\w*\.)*(Authorize|AllowAnonymous)(?:Attribute)?"
    r"(?:\s*\([^;]*$|\s*[,\]]\s*$|\s*$)"
)

_TEST_ATTR_RE = re.compile(r"\[\s*(?:Test|Fact|Theory|TestMethod|Arguments)\b")
_ASSERT_RE = re.compile(r"\bAssert\.")
_TEST_SKIP_RE = re.compile(
    r"(?:\[\s*(?:Skip|Ignore)\b|\bSkip\s*=|@unittest\.skip\b|\bunittest\.SkipTest\b)"
)

_GOVERNANCE_EXACT_RE = re.compile(
    r"^(?:"
    r"\.github/.*"
    r"|(?:.+/)?Directory\.[^/]+\.props"
    r"|(?:.+/)?AGENTS\.md"
    r"|\.coderabbit\.ya?ml"
    r"|\.security/.*"
    r"|\.gitleaksallowlist"
    r"|\.githooks/.*"
    r"|(?:.+/)?\.gitattributes"
    r"|global\.json"
    r"|(?:.+/)?nuget\.config"
    r"|scripts/.*"
    r"|.+\.(?:slnx|sln|csproj)"
    r")$",
    re.IGNORECASE,
)

_ARCH_TEST_RE = re.compile(
    r"^(?:tests/(?:.+/)?Architecture/.*|(?:.+/)?Architecture[^/]*Tests\.cs)$",
    re.IGNORECASE,
)

_SECURITY_TEST_RE = re.compile(
    r"^tests/(?:.+/)?(?:Auth|Security)/.*$"
    r"|^tests/.*(?:Authorization|Auth|Security|Guard|Hardening)[^/]*Tests\.cs$",
    re.IGNORECASE,
)

_TEST_FILE_RE = re.compile(
    r"^(?:tests/.*\.(?:cs|py|ps1|csproj)|scripts/test_.*\.py)$",
    re.IGNORECASE,
)

_SECURITY_PATH_RE = re.compile(
    r"^(?:"
    r"ServiceDefaults/(?:Extensions\.cs|(?:Auth|Security)/.*)"
    r"|src/(?:.+/)?(?:Auth|Security)/.*"
    r"|src/Hackmum\.Bethuya\.AI/.*"
    r"|src/Hackmum\.Bethuya\.Agents/.*"
    r"|src/(?:.+/)?(?:CurationFairnessService|InclusionSignalsNormalizer|CommunityPassportAccessPolicy)\.cs"
    r"|AppHost/(?:.+/)?Security/.*"
    r"|AppHost/(?:.+/)?Extensions/AuthExtensions\.cs"
    r")$",
    re.IGNORECASE,
)

_CONTRACT_PATH_RE = re.compile(
    r"^(?:"
    r"src/(?:.+/)?Contracts/.*"
    r"|src/(?:.+/)?Services/I[^/]*Api\.cs"
    r"|src/(?:.+/)?Endpoints/.*"
    r"|src/.*(?:Contracts|Dto|Dtos)\.cs"
    r")$",
    re.IGNORECASE,
)

_DATA_MIGRATIONS_RE = re.compile(
    r"^(?:(?:.+/)?Migrations/.*|(?:.+/)?Bethuya\.MigrationService/.*)$",
    re.IGNORECASE,
)

_DATA_OTHER_RE = re.compile(
    r"^(?:"
    r"src/(?:.+/)?Data/.*"
    r"|AppHost/(?:.+/)?Extensions/DatabaseExtension\.cs"
    r"|tests/(?:.+/)?Data/.*"
    r")$",
    re.IGNORECASE,
)

_PRODUCTION_PATH_RE = re.compile(
    r"^(?:"
    r"azure\.yaml"
    r"|(?:.+/)?Dockerfile[^/]*"
    r"|(?:.+/)?docker-compose[^/]*\.ya?ml"
    r"|.+\.bicepparam"
    r"|.+\.bicep"
    r"|infra/.*"
    r"|AppHost/.*"
    r"|(?:.+/)?appsettings\.json"
    r"|(?:.+/)?appsettings\.(?:Production|Staging)\.json"
    r")$",
    re.IGNORECASE,
)

_PRODUCTION_EXCLUSION_RE = re.compile(
    r"^(?:AppHost/(?:.+/)?(?:appsettings\.Development\.json|Properties/launchSettings\.json))$",
    re.IGNORECASE,
)


class ClassificationError(ValueError):
    """Raised when diff input or git history cannot be safely classified."""


@dataclass
class LineChange:
    side: str  # "old" or "new"
    line_no: int
    content: str


@dataclass
class FileDiff:
    status: str = "M"  # A, D, M, R, C
    old_path: str | None = None
    new_path: str | None = None
    has_metadata: bool = False
    is_binary: bool = False
    changes: list[LineChange] = field(default_factory=list)

    @property
    def primary_path(self) -> str:
        return self.new_path or self.old_path or ""


def fail(msg: str) -> None:
    print(f"::error::{msg}")
    sys.exit(1)


def sanitize_text(value: str, max_len: int = 200) -> str:
    """Strip control characters and Markdown-breaking tokens for safe summaries."""
    cleaned = re.sub(r"[\x00-\x1f\x7f`<>]", "", str(value))
    cleaned = " ".join(cleaned.split())
    if len(cleaned) > max_len:
        return cleaned[: max_len - 3] + "..."
    return cleaned


def normalize_path(path: str) -> str:
    norm = path.replace("\\", "/")
    while norm.startswith("./"):
        norm = norm[2:]
    return norm


def _unquote_git_token(token: str) -> str:
    if len(token) >= 2 and token[0] == '"' and token[-1] == '"':
        inner = token[1:-1]
        out = bytearray()
        i = 0
        escapes = {
            "a": 0x07,
            "b": 0x08,
            "f": 0x0C,
            "n": 0x0A,
            "r": 0x0D,
            "t": 0x09,
            "v": 0x0B,
            "\\": 0x5C,
            '"': 0x22,
        }
        while i < len(inner):
            ch = inner[i]
            if ch != "\\":
                out.extend(ch.encode("utf-8"))
                i += 1
                continue
            if i + 1 >= len(inner):
                raise ClassificationError("Malformed escaped path in diff header.")
            nxt = inner[i + 1]
            if nxt in escapes:
                out.append(escapes[nxt])
                i += 2
            elif i + 3 < len(inner) and all(c in "01234567" for c in inner[i + 1 : i + 4]):
                out.append(int(inner[i + 1 : i + 4], 8))
                i += 4
            else:
                raise ClassificationError("Unsupported escape sequence in diff path.")
        try:
            return out.decode("utf-8")
        except UnicodeDecodeError as exc:
            raise ClassificationError("Invalid UTF-8 byte sequence in diff path.") from exc
    return token


def _strip_prefix(path: str, prefix: str) -> str:
    if path.startswith(prefix):
        return path[len(prefix) :]
    return path


def _parse_single_diff_path(raw: str, expected_prefix: str) -> str:
    raw = raw.strip()
    if raw == "/dev/null":
        return "/dev/null"
    unquoted = _unquote_git_token(raw)
    return normalize_path(_strip_prefix(unquoted, expected_prefix))


def _read_maybe_quoted(s: str, pos: int) -> tuple[str, int]:
    if pos >= len(s):
        raise ClassificationError("Malformed 'diff --git' header: missing path.")
    if s[pos] == '"':
        end = pos + 1
        while end < len(s):
            if s[end] == "\\":
                end += 2
                continue
            if s[end] == '"':
                return _unquote_git_token(s[pos : end + 1]), end + 1
            end += 1
        raise ClassificationError("Malformed 'diff --git' header: unterminated quoted path.")
    end = s.find(" ", pos)
    if end == -1:
        return s[pos:], len(s)
    return s[pos:end], end


def _parse_diff_git_paths(rest: str) -> tuple[str, str]:
    rest = rest.strip()
    if not rest:
        raise ClassificationError("Malformed 'diff --git' header: empty paths.")

    if rest[0] == '"':
        first, idx = _read_maybe_quoted(rest, 0)
        if idx >= len(rest) or rest[idx] != " ":
            raise ClassificationError("Malformed 'diff --git' header: expected two paths.")
        if idx + 1 < len(rest) and rest[idx + 1] == '"':
            second, end = _read_maybe_quoted(rest, idx + 1)
            if end != len(rest):
                raise ClassificationError("Malformed 'diff --git' header: trailing tokens after quoted path.")
        else:
            second = rest[idx + 1 :]
    elif rest.endswith('"'):
        # Unquoted source (possibly containing spaces) and quoted destination.
        first = ""
        second = ""
        search_pos = 0
        while True:
            split_idx = rest.find(' "b/', search_pos)
            if split_idx == -1:
                raise ClassificationError(
                    "Malformed 'diff --git' header: missing quoted 'b/' destination path."
                )
            candidate_first = rest[:split_idx]
            try:
                candidate_second, end = _read_maybe_quoted(rest, split_idx + 1)
            except ClassificationError:
                search_pos = split_idx + 1
                continue
            if end == len(rest):
                first = candidate_first
                second = candidate_second
                break
            search_pos = split_idx + 1
    else:
        split_idx = rest.find(" b/")
        if split_idx == -1:
            raise ClassificationError("Malformed 'diff --git' header: missing 'a/' and 'b/' paths.")
        first = rest[:split_idx]
        second = rest[split_idx + 1 :]

    if not first.startswith("a/") or not second.startswith("b/"):
        raise ClassificationError("Malformed 'diff --git' header: paths must start with 'a/' and 'b/'.")

    old_path = normalize_path(first[2:])
    new_path = normalize_path(second[2:])
    if not old_path or not new_path:
        raise ClassificationError("Malformed 'diff --git' header: empty path component.")
    return old_path, new_path


def parse_unified_diff(raw_diff: str) -> list[FileDiff]:
    """Parse git unified diff text strictly; fail closed on malformed records."""
    if not isinstance(raw_diff, str):
        raise ClassificationError("Diff input must be text.")

    normalized = raw_diff.replace("\r\n", "\n")
    if normalized.strip() == "":
        return []

    lines = normalized.split("\n")
    if lines and lines[-1] == "":
        lines.pop()

    if not lines[0].startswith("diff --git "):
        raise ClassificationError(
            "Malformed diff: non-empty diff must start with 'diff --git '."
        )

    files: list[FileDiff] = []
    i = 0
    total = len(lines)

    while i < total:
        line = lines[i]
        m_git = _DIFF_GIT_HEADER_RE.match(line)
        if not m_git:
            raise ClassificationError(
                f"Malformed diff record at line {i + 1}: expected 'diff --git ' header."
            )

        old_header, new_header = _parse_diff_git_paths(m_git.group(1))
        entry = FileDiff(status="M", old_path=old_header, new_path=new_header)
        saw_rename_from = False
        saw_rename_to = False
        saw_copy_from = False
        saw_copy_to = False
        saw_minus_header = False
        saw_plus_header = False
        i += 1

        while i < total and not lines[i].startswith("diff --git "):
            cur = lines[i]
            if cur.startswith("@@ "):
                m_hunk = _HUNK_HEADER_RE.match(cur)
                if not m_hunk:
                    raise ClassificationError(f"Malformed hunk header at line {i + 1}.")
                old_start = int(m_hunk.group(1))
                old_count = int(m_hunk.group(2)) if m_hunk.group(2) is not None else 1
                new_start = int(m_hunk.group(3))
                new_count = int(m_hunk.group(4)) if m_hunk.group(4) is not None else 1
                old_seen = 0
                new_seen = 0
                old_ln = old_start
                new_ln = new_start
                entry.has_metadata = True
                i += 1

                while old_seen < old_count or new_seen < new_count:
                    if i >= total:
                        raise ClassificationError(
                            f"Malformed diff: truncated hunk in '{entry.primary_path}'."
                        )
                    hline = lines[i]
                    if hline == r"\ No newline at end of file":
                        i += 1
                        continue
                    if hline.startswith("+"):
                        entry.changes.append(LineChange("new", new_ln, hline[1:]))
                        new_seen += 1
                        new_ln += 1
                    elif hline.startswith("-"):
                        entry.changes.append(LineChange("old", old_ln, hline[1:]))
                        old_seen += 1
                        old_ln += 1
                    elif hline.startswith(" "):
                        old_seen += 1
                        new_seen += 1
                        old_ln += 1
                        new_ln += 1
                    else:
                        raise ClassificationError(
                            f"Malformed hunk line at line {i + 1} in '{entry.primary_path}'."
                        )
                    if old_seen > old_count or new_seen > new_count:
                        raise ClassificationError(
                            f"Malformed hunk line count mismatch in '{entry.primary_path}'."
                        )
                    i += 1

                # Optional trailing "\ No newline at end of file"
                if i < total and lines[i] == r"\ No newline at end of file":
                    i += 1
                continue

            if cur.startswith("new file mode "):
                if not _MODE_RE.match(cur):
                    raise ClassificationError(f"Malformed mode header at line {i + 1}.")
                entry.status = "A"
                entry.has_metadata = True
            elif cur.startswith("deleted file mode "):
                if not _MODE_RE.match(cur):
                    raise ClassificationError(f"Malformed mode header at line {i + 1}.")
                entry.status = "D"
                entry.has_metadata = True
            elif cur.startswith("old mode ") or cur.startswith("new mode "):
                if not _MODE_RE.match(cur):
                    raise ClassificationError(f"Malformed mode header at line {i + 1}.")
                entry.has_metadata = True
            elif cur.startswith("similarity index ") or cur.startswith("dissimilarity index "):
                if not _SIMILARITY_RE.match(cur):
                    raise ClassificationError(f"Malformed similarity header at line {i + 1}.")
                entry.has_metadata = True
            elif cur.startswith("rename from "):
                entry.old_path = normalize_path(_unquote_git_token(cur[len("rename from ") :]))
                entry.status = "R"
                saw_rename_from = True
                entry.has_metadata = True
            elif cur.startswith("rename to "):
                entry.new_path = normalize_path(_unquote_git_token(cur[len("rename to ") :]))
                entry.status = "R"
                saw_rename_to = True
                entry.has_metadata = True
            elif cur.startswith("copy from "):
                entry.old_path = normalize_path(_unquote_git_token(cur[len("copy from ") :]))
                entry.status = "C"
                saw_copy_from = True
                entry.has_metadata = True
            elif cur.startswith("copy to "):
                entry.new_path = normalize_path(_unquote_git_token(cur[len("copy to ") :]))
                entry.status = "C"
                saw_copy_to = True
                entry.has_metadata = True
            elif cur.startswith("index "):
                if not _INDEX_RE.match(cur):
                    raise ClassificationError(f"Malformed index header at line {i + 1}.")
                entry.has_metadata = True
            elif cur.startswith("--- "):
                if saw_minus_header:
                    raise ClassificationError(f"Duplicate '---' header at line {i + 1}.")
                minus_path = _parse_single_diff_path(cur[4:], "a/")
                if minus_path == "/dev/null":
                    entry.old_path = None
                    if entry.status == "M":
                        entry.status = "A"
                else:
                    entry.old_path = minus_path
                saw_minus_header = True
                entry.has_metadata = True
            elif cur.startswith("+++ "):
                if saw_plus_header:
                    raise ClassificationError(f"Duplicate '+++' header at line {i + 1}.")
                plus_path = _parse_single_diff_path(cur[4:], "b/")
                if plus_path == "/dev/null":
                    entry.new_path = None
                    if entry.status == "M":
                        entry.status = "D"
                else:
                    entry.new_path = plus_path
                saw_plus_header = True
                entry.has_metadata = True
            elif _BINARY_FILES_RE.match(cur):
                entry.is_binary = True
                entry.has_metadata = True
            elif cur == "GIT binary patch":
                entry.is_binary = True
                entry.has_metadata = True
                i += 1
                while i < total and not lines[i].startswith("diff --git "):
                    i += 1
                continue
            else:
                raise ClassificationError(
                    f"Unsupported or malformed diff record at line {i + 1}."
                )
            i += 1

        if saw_rename_from != saw_rename_to:
            raise ClassificationError(
                f"Malformed rename metadata for '{entry.primary_path}'."
            )
        if saw_copy_from != saw_copy_to:
            raise ClassificationError(
                f"Malformed copy metadata for '{entry.primary_path}'."
            )
        if not entry.has_metadata:
            raise ClassificationError(
                f"Incomplete diff block for '{entry.primary_path}': missing metadata or hunks."
            )
        if saw_minus_header != saw_plus_header:
            raise ClassificationError(
                f"Malformed diff block for '{entry.primary_path}': mismatched '---'/'+++' headers."
            )

        files.append(entry)

    return files


def _matches_any(paths: Iterable[str], pattern: re.Pattern[str]) -> bool:
    return any(pattern.match(p) for p in paths)


def _is_production_path(path: str) -> bool:
    if _PRODUCTION_EXCLUSION_RE.match(path):
        return False
    return bool(_PRODUCTION_PATH_RE.match(path))


def _extract_attr_base_name(raw_item: str) -> str | None:
    item = _ATTR_TARGET_PREFIX_RE.sub("", raw_item.strip())
    if not item:
        return None
    paren_idx = item.find("(")
    name_part = item[:paren_idx].strip() if paren_idx != -1 else item.strip()
    m = _ATTR_QUALIFIED_NAME_RE.match(name_part)
    if not m:
        return None
    ident = m.group(1)
    if ident in ("Authorize", "AuthorizeAttribute"):
        return "Authorize"
    if ident in ("AllowAnonymous", "AllowAnonymousAttribute"):
        return "AllowAnonymous"
    return None


def _find_csharp_attributes(line: str) -> set[str]:
    """Return canonical {'Authorize', 'AllowAnonymous'} names found in C# attribute lists."""
    found: set[str] = set()
    n = len(line)
    i = 0
    while i < n:
        ch = line[i]
        # Skip line comments outside attribute lists
        if ch == "/" and i + 1 < n and line[i + 1] == "/":
            break
        if ch == '"':
            i += 1
            while i < n:
                if line[i] == "\\":
                    i += 2
                    continue
                if line[i] == '"':
                    i += 1
                    break
                i += 1
            continue
        if ch != "[":
            i += 1
            continue

        # Collect content up to matching ']' respecting strings and parentheses
        start = i + 1
        i += 1
        paren_depth = 0
        bracket_depth = 1
        segments: list[str] = []
        seg_start = start
        while i < n and bracket_depth > 0:
            c = line[i]
            if c == '"':
                i += 1
                while i < n:
                    if line[i] == "\\":
                        i += 2
                        continue
                    if line[i] == '"':
                        i += 1
                        break
                    i += 1
                continue
            if c == "'":
                i += 1
                while i < n:
                    if line[i] == "\\":
                        i += 2
                        continue
                    if line[i] == "'":
                        i += 1
                        break
                    i += 1
                continue
            if c == "(":
                paren_depth += 1
            elif c == ")" and paren_depth > 0:
                paren_depth -= 1
            elif c == "[" and paren_depth == 0:
                bracket_depth += 1
            elif c == "]" and paren_depth == 0:
                bracket_depth -= 1
                if bracket_depth == 0:
                    segments.append(line[seg_start:i])
                    i += 1
                    break
            elif c == "," and paren_depth == 0 and bracket_depth == 1:
                segments.append(line[seg_start:i])
                seg_start = i + 1
            i += 1

        # Flush trailing segment when '[' is unclosed (multiline attribute list,
        # e.g. `[Authorize(` or `[HttpGet, AllowAnonymous`).
        if bracket_depth > 0:
            segments.append(line[seg_start:n])

        for seg in segments:
            # Strip trailing line comment from an unclosed attribute segment.
            if bracket_depth > 0 and "//" in seg:
                seg = seg.split("//", 1)[0]
            base = _extract_attr_base_name(seg)
            if base:
                found.add(base)

    # Also detect standalone/fragment lines from multi-line attribute lists
    # (e.g. `AllowAnonymous`, `AllowAnonymous]`, `Authorize(`, `AllowAnonymous,`).
    m_frag = _MULTILINE_ATTR_FRAGMENT_RE.match(_strip_line_comment(line))
    if m_frag:
        found.add(m_frag.group(1))
    return found


def _strip_line_comment(line: str) -> str:
    """Strip a trailing C# // line comment outside string/char literals."""
    i = 0
    n = len(line)
    in_quote: str | None = None
    while i < n:
        ch = line[i]
        if in_quote is not None:
            if ch == "\\":
                i += 2
                continue
            if ch == in_quote:
                in_quote = None
            i += 1
            continue
        if ch in ('"', "'"):
            in_quote = ch
            i += 1
            continue
        if ch == "/" and i + 1 < n and line[i + 1] == "/":
            return line[:i]
        i += 1
    return line


def _record_finding(
    findings: list[dict[str, object]],
    kind: str,
    path: str,
    description: str,
    line: int | None = None,
    side: str | None = None,
) -> None:
    item: dict[str, object] = {
        "kind": kind,
        "path": sanitize_text(path, 260),
        "description": sanitize_text(description, 200),
    }
    if line is not None:
        item["line"] = line
    if side is not None:
        item["side"] = side
    findings.append(item)


def classify_files(
    file_diffs: list[FileDiff],
    base_sha: str | None = None,
    head_sha: str | None = None,
    merge_base_sha: str | None = None,
    labels: list[str] | None = None,
) -> dict[str, object]:
    """Classify parsed diffs into Bethuya governance gates and sanitized findings."""
    triggered_gates: set[str] = set()
    protected_files: set[str] = set()
    findings: list[dict[str, object]] = []
    classified_files: list[dict[str, object]] = []

    for fdiff in file_diffs:
        paths = [p for p in (fdiff.old_path, fdiff.new_path) if p]
        file_gates: set[str] = set()
        is_protected = False
        primary = fdiff.primary_path

        # 1. Governance protected paths
        if _matches_any(paths, _GOVERNANCE_EXACT_RE):
            file_gates.add(GATE_GOVERNANCE)
            is_protected = True
            if fdiff.status in ("D", "R"):
                _record_finding(
                    findings,
                    "protected_file_removed_or_renamed",
                    primary,
                    f"Protected governance/security file {('deleted' if fdiff.status == 'D' else 'renamed')}",
                )

        # 2. Architecture convention tests
        if _matches_any(paths, _ARCH_TEST_RE):
            file_gates.add(GATE_GOVERNANCE)
            is_protected = True

        # 3. Security tests (trigger both Governance and Security)
        if _matches_any(paths, _SECURITY_TEST_RE):
            file_gates.add(GATE_GOVERNANCE)
            file_gates.add(GATE_SECURITY)
            is_protected = True

        # 4. Renamed or deleted test files
        if fdiff.status in ("D", "R") and _matches_any(paths, _TEST_FILE_RE):
            file_gates.add(GATE_GOVERNANCE)
            is_protected = True
            _record_finding(
                findings,
                "test_file_deleted" if fdiff.status == "D" else "test_file_renamed",
                fdiff.old_path or primary,
                f"Test file {'deleted' if fdiff.status == 'D' else 'renamed'}",
            )

        # 5. Auth / Security production paths
        if _matches_any(paths, _SECURITY_PATH_RE):
            file_gates.add(GATE_SECURITY)
            is_protected = True

        # 6. Contract paths (API contracts, Refit interfaces, endpoints)
        if _matches_any(paths, _CONTRACT_PATH_RE):
            file_gates.add(GATE_CONTRACT)

        # 7. Data paths (distinguish high-risk Migrations/MigrationService vs Other)
        if _matches_any(paths, _DATA_MIGRATIONS_RE):
            file_gates.add(GATE_DATA_MIGRATIONS)
            is_protected = True
        elif _matches_any(paths, _DATA_OTHER_RE):
            file_gates.add(GATE_DATA_OTHER)

        # 8. Production / deployment / runtime infrastructure paths
        if any(_is_production_path(p) for p in paths):
            file_gates.add(GATE_PRODUCTION)
            is_protected = True

        # 9. Line-level protected construct detection (never stores raw line text)
        is_code_file = any(p.lower().endswith((".cs", ".razor")) for p in paths)
        is_arch_test = _matches_any(paths, _ARCH_TEST_RE)
        is_py_test = any(p.lower().endswith(".py") and "test_" in Path(p).name.lower() for p in paths)

        for change in fdiff.changes:
            text = change.content
            line_path = (fdiff.old_path if change.side == "old" else fdiff.new_path) or primary

            if is_code_file:
                attrs = _find_csharp_attributes(text)
                if change.side == "old" and "Authorize" in attrs:
                    file_gates.add(GATE_SECURITY)
                    is_protected = True
                    _record_finding(
                        findings,
                        "removed_authorize",
                        line_path,
                        "Removed [Authorize] attribute",
                        line=change.line_no,
                        side=change.side,
                    )
                if change.side == "old" and _REQUIRE_AUTH_CALL_RE.search(text):
                    file_gates.add(GATE_SECURITY)
                    is_protected = True
                    _record_finding(
                        findings,
                        "removed_require_authorization",
                        line_path,
                        "Removed .RequireAuthorization() call",
                        line=change.line_no,
                        side=change.side,
                    )
                if change.side == "old":
                    m_mw = _MIDDLEWARE_AUTH_CALL_RE.search(text)
                    if m_mw:
                        file_gates.add(GATE_SECURITY)
                        is_protected = True
                        _record_finding(
                            findings,
                            "removed_auth_middleware",
                            line_path,
                            f"Removed {m_mw.group(1)}() call",
                            line=change.line_no,
                            side=change.side,
                        )
                if change.side == "new" and "AllowAnonymous" in attrs:
                    file_gates.add(GATE_SECURITY)
                    is_protected = True
                    _record_finding(
                        findings,
                        "added_allow_anonymous",
                        line_path,
                        "Added [AllowAnonymous] attribute",
                        line=change.line_no,
                        side=change.side,
                    )
                elif change.side == "new" and _ALLOW_ANON_CALL_RE.search(text):
                    file_gates.add(GATE_SECURITY)
                    is_protected = True
                    _record_finding(
                        findings,
                        "added_allow_anonymous_call",
                        line_path,
                        "Added AllowAnonymous() call",
                        line=change.line_no,
                        side=change.side,
                    )
                if change.side == "new" and _DISABLE_ANTIFORGERY_RE.search(text):
                    file_gates.add(GATE_SECURITY)
                    is_protected = True
                    _record_finding(
                        findings,
                        "added_antiforgery_bypass",
                        line_path,
                        "Added antiforgery bypass construct",
                        line=change.line_no,
                        side=change.side,
                    )
                if _RENDERMODE_RE.search(text):
                    file_gates.add(GATE_SECURITY)
                    is_protected = True
                    _record_finding(
                        findings,
                        "rendermode_change",
                        line_path,
                        f"Modified @rendermode directive ({change.side} line)",
                        line=change.line_no,
                        side=change.side,
                    )
                if _REFIT_ATTR_RE.search(text) and line_path.lower().endswith(".cs") and line_path.lower().startswith("src/"):
                    file_gates.add(GATE_CONTRACT)
                    _record_finding(
                        findings,
                        "refit_attribute_change",
                        line_path,
                        f"Modified Refit route attribute ({change.side} line)",
                        line=change.line_no,
                        side=change.side,
                    )

            if is_arch_test:
                if change.side == "old" and _TEST_ATTR_RE.search(text):
                    _record_finding(
                        findings,
                        "architecture_test_weakening",
                        line_path,
                        "Removed test attribute from architecture convention tests",
                        line=change.line_no,
                        side=change.side,
                    )
                if change.side == "old" and _ASSERT_RE.search(text):
                    _record_finding(
                        findings,
                        "architecture_test_weakening",
                        line_path,
                        "Removed assertion from architecture convention tests",
                        line=change.line_no,
                        side=change.side,
                    )
                if change.side == "new" and _TEST_SKIP_RE.search(text):
                    _record_finding(
                        findings,
                        "architecture_test_weakening",
                        line_path,
                        "Added skip/ignore directive to architecture convention tests",
                        line=change.line_no,
                        side=change.side,
                    )
            elif is_py_test and change.side == "new" and _TEST_SKIP_RE.search(text):
                file_gates.add(GATE_GOVERNANCE)
                is_protected = True
                _record_finding(
                    findings,
                    "test_skip_added",
                    line_path,
                    "Added skip directive to Python test file",
                    line=change.line_no,
                    side=change.side,
                )

        if is_protected:
            protected_files.update(paths)
        triggered_gates.update(file_gates)

        classified_files.append(
            {
                "status": fdiff.status,
                "path": primary,
                "old_path": fdiff.old_path,
                "new_path": fdiff.new_path,
                "gates": sorted(file_gates),
            }
        )

    ordered_gates = [g for g in ALL_GATES if g in triggered_gates]

    label_warnings: list[str] = []
    if labels and ordered_gates:
        for lbl in labels:
            clean_lbl = sanitize_text(lbl, 60)
            if clean_lbl.lower() in LOW_RISK_LABELS:
                label_warnings.append(
                    f"Low-risk label '{clean_lbl}' conflicts with diff-triggered gates "
                    f"({', '.join(ordered_gates)}); diff-based classification takes precedence."
                )

    return {
        "schema_version": SCHEMA_VERSION,
        "base_sha": base_sha,
        "head_sha": head_sha,
        "merge_base_sha": merge_base_sha,
        "empty_diff": len(file_diffs) == 0,
        "files": classified_files,
        "gates": ordered_gates,
        "protected_files": sorted(protected_files),
        "findings": findings,
        "label_warnings": label_warnings,
        "classification_status": "OK",
    }


def _run_git(args: list[str]) -> str:
    result = subprocess.run(
        ["git", *args],
        capture_output=True,
        check=False,
    )
    stdout = (result.stdout or b"").decode("utf-8", "replace")
    stderr = (result.stderr or b"").decode("utf-8", "replace")
    if result.returncode != 0:
        detail = sanitize_text(stderr or stdout, 200)
        raise ClassificationError(f"git command failed ({args[0]}): {detail}")
    return stdout


def _resolve_commit(ref: str, label: str) -> str:
    if not ref or ref.startswith("-"):
        raise ClassificationError(f"Invalid {label} commit reference.")
    sha = _run_git(["rev-parse", "--verify", f"{ref}^{{commit}}"]).strip()
    if not re.match(r"^[0-9a-fA-F]{40}$", sha):
        raise ClassificationError(f"Could not resolve {label} commit SHA.")
    return sha


def load_git_diff(base_ref: str, head_ref: str) -> tuple[str, str, str, str]:
    """Compute merge base and deterministic base-to-head unified diff."""
    base_sha = _resolve_commit(base_ref, "base")
    head_sha = _resolve_commit(head_ref, "head")
    merge_base_sha = _run_git(["merge-base", base_sha, head_sha]).strip()
    if not re.match(r"^[0-9a-fA-F]{40}$", merge_base_sha):
        raise ClassificationError("Could not determine valid merge base commit.")
    raw_diff = _run_git(
        [
            "diff",
            "--no-color",
            "--no-ext-diff",
            "--text",
            "--no-textconv",
            "--find-renames",
            "--unified=0",
            merge_base_sha,
            head_sha,
        ]
    )
    return base_sha, head_sha, merge_base_sha, raw_diff


def _parse_labels_arg(labels_json: str | None) -> list[str]:
    if not labels_json:
        return []
    try:
        parsed = json.loads(labels_json)
    except json.JSONDecodeError as exc:
        raise ClassificationError(f"Malformed labels JSON: {exc}") from exc
    if not isinstance(parsed, list) or not all(isinstance(x, str) for x in parsed):
        raise ClassificationError("Labels JSON must be a list of strings.")
    return parsed


def main(argv: list[str] | None = None) -> None:
    parser = argparse.ArgumentParser(
        description="Deterministic, fail-closed governance diff classifier."
    )
    source = parser.add_mutually_exclusive_group(required=True)
    source.add_argument("--diff-file", help="Path to unified diff file.")
    source.add_argument(
        "--git-range",
        nargs=2,
        metavar=("BASE_SHA", "HEAD_SHA"),
        help="Git base and head commits to diff from merge-base.",
    )
    parser.add_argument(
        "--labels-json",
        default=None,
        help="Optional JSON array of PR label names (advisory warning only; never lowers risk).",
    )
    parser.add_argument(
        "--output-json",
        default=None,
        help="Optional path to write classification JSON output.",
    )
    args = parser.parse_args(argv)

    try:
        labels = _parse_labels_arg(args.labels_json)
        if args.diff_file is not None:
            diff_path = Path(args.diff_file)
            if not diff_path.is_file():
                raise ClassificationError(f"Diff file not found: {diff_path}")
            try:
                raw_diff = diff_path.read_text(encoding="utf-8")
            except (OSError, UnicodeDecodeError) as exc:
                raise ClassificationError(f"Failed to read diff file: {exc}") from exc
            base_sha = None
            head_sha = None
            merge_base_sha = None
        else:
            base_sha, head_sha, merge_base_sha, raw_diff = load_git_diff(
                args.git_range[0], args.git_range[1]
            )

        file_diffs = parse_unified_diff(raw_diff)
        result = classify_files(
            file_diffs,
            base_sha=base_sha,
            head_sha=head_sha,
            merge_base_sha=merge_base_sha,
            labels=labels,
        )
        serialized = json.dumps(result, indent=2) + "\n"
        if args.output_json:
            out_path = Path(args.output_json)
            out_path.parent.mkdir(parents=True, exist_ok=True)
            out_path.write_text(serialized, encoding="utf-8")
        else:
            sys.stdout.write(serialized)
    except ClassificationError as exc:
        fail(f"Governance diff classification failed closed: {exc}")
    except Exception as exc:  # pragma: no cover - defensive fail-closed guard
        fail(f"Governance diff classification unexpected error: {sanitize_text(str(exc))}")


if __name__ == "__main__":
    main()
