using System.Reflection;
using System.Text.RegularExpressions;
using BlazorBlueprint.Components;
using Microsoft.AspNetCore.Components;

namespace Hackmum.Bethuya.Tests.Architecture;

/// <summary>
/// Executable architecture and repository convention checks replacing duplicated prose rules
/// in AGENTS.md, CLAUDE.md, .github/copilot-instructions.md, and stale skills.
/// </summary>
public sealed partial class ArchitectureConventionsTests
{
    private static readonly Lazy<string> RepoRootLazy = new(FindRepoRoot);
    private static string RepoRoot => RepoRootLazy.Value;

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Bethuya.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not locate repository root (Bethuya.slnx).");
    }

    private static IEnumerable<string> EnumerateFiles(string relativeDir, string searchPattern)
    {
        var root = Path.Combine(RepoRoot, relativeDir);
        if (!Directory.Exists(root))
        {
            return [];
        }

        return Directory.EnumerateFiles(root, searchPattern, SearchOption.AllDirectories)
            .Where(path =>
            {
                var normalized = path.Replace('\\', '/');
                return !normalized.Contains("/bin/", StringComparison.OrdinalIgnoreCase)
                    && !normalized.Contains("/obj/", StringComparison.OrdinalIgnoreCase)
                    && !normalized.Contains("/.anvil-obj/", StringComparison.OrdinalIgnoreCase)
                    && !normalized.Contains("/Migrations/", StringComparison.OrdinalIgnoreCase);
            });
    }

    private static string RelativePath(string fullPath) =>
        Path.GetRelativePath(RepoRoot, fullPath).Replace('\\', '/');

    [Test]
    public async Task CsprojFiles_DoNotSpecifyInlinePackageReferenceVersions()
    {
        var violations = new List<string>();
        foreach (var file in EnumerateFiles(".", "*.csproj"))
        {
            var content = await File.ReadAllTextAsync(file);
            if (InlinePackageVersionRegex().IsMatch(content))
            {
                violations.Add(RelativePath(file));
            }
        }

        await Assert.That(violations).IsEmpty();
    }

    [Test]
    public async Task Repo_DoesNotReferenceXunitOrNUnit()
    {
        var violations = new List<string>();
        foreach (var file in EnumerateFiles("tests", "*.cs")
            .Concat(EnumerateFiles("tests", "*.csproj"))
            .Concat(EnumerateFiles(".", "Directory.Packages.props")))
        {
            var fileName = Path.GetFileName(file);
            if (fileName == nameof(ArchitectureConventionsTests) + ".cs")
            {
                continue;
            }

            var content = await File.ReadAllTextAsync(file);
            var isXml = file.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
                || file.EndsWith(".props", StringComparison.OrdinalIgnoreCase);

            var hasViolation = isXml
                ? ForbiddenXmlTestPackageRegex().IsMatch(content)
                : ForbiddenTestFrameworkRegex().IsMatch(content);

            if (hasViolation)
            {
                violations.Add(RelativePath(file));
            }
        }

        await Assert.That(violations).IsEmpty();
    }

    [Test]
    public async Task ProductionCode_DoesNotInstantiateRawHttpClient()
    {
        var violations = new List<string>();
        foreach (var file in EnumerateFiles("src", "*.cs"))
        {
            var content = await File.ReadAllTextAsync(file);
            if (RawHttpClientRegex().IsMatch(content))
            {
                violations.Add(RelativePath(file));
            }
        }

        await Assert.That(violations).IsEmpty();
    }

    [Test]
    public async Task ExplicitDatabaseTransactions_UseCreateExecutionStrategy()
    {
        var violations = new List<string>();
        foreach (var file in EnumerateFiles("src", "*.cs"))
        {
            var content = await File.ReadAllTextAsync(file);
            var txCount = BeginTransactionRegex().Count(content);
            if (txCount == 0)
            {
                continue;
            }

            var strategyCount = CreateExecutionStrategyRegex().Count(content);
            if (strategyCount < txCount)
            {
                violations.Add($"{RelativePath(file)} (BeginTransactionAsync={txCount}, CreateExecutionStrategy={strategyCount})");
            }
        }

        await Assert.That(violations).IsEmpty();
    }

    [Test]
    public async Task SharedRcl_DoesNotUseHostSpecificOrClientUnsafeApis()
    {
        var violations = new List<string>();
        foreach (var file in EnumerateFiles("src/Bethuya.Hybrid/Bethuya.Hybrid.Shared", "*.cs")
            .Concat(EnumerateFiles("src/Bethuya.Hybrid/Bethuya.Hybrid.Shared", "*.razor")))
        {
            var content = await File.ReadAllTextAsync(file);
            var match = SharedRclForbiddenRegex().Match(content);
            if (match.Success)
            {
                violations.Add($"{RelativePath(file)}: forbidden '{match.Value}'");
            }
        }

        await Assert.That(violations).IsEmpty();
    }

    [Test]
    public async Task AuthProtectedRazorPages_DoNotUseWasmOrAutoRenderMode()
    {
        var violations = new List<string>();
        foreach (var file in EnumerateFiles("src/Bethuya.Hybrid", "*.razor"))
        {
            var content = await File.ReadAllTextAsync(file);
            var isSensitive = content.Contains("[Authorize", StringComparison.Ordinal)
                || content.Contains("<AuthorizeView", StringComparison.Ordinal);

            if (isSensitive && WasmOrAutoRenderModeRegex().IsMatch(content))
            {
                violations.Add(RelativePath(file));
            }
        }

        await Assert.That(violations).IsEmpty();
    }

    [Test]
    public async Task BlazorBlueprintComponents_WithDataTestAttribute_SupportCaptureUnmatchedValues()
    {
        var bbAssembly = typeof(BbButton).Assembly;
        var componentLookup = new Dictionary<string, bool>(StringComparer.Ordinal);

        foreach (var type in bbAssembly.GetExportedTypes())
        {
            if (!type.Name.StartsWith("Bb", StringComparison.Ordinal))
            {
                continue;
            }

            // Strip generic arity suffix (e.g. BbFormFieldSelect`1 -> BbFormFieldSelect)
            var baseName = type.Name.Split('`')[0];
            var capturesUnmatched = HasCaptureUnmatchedValuesParameter(type);

            // If multiple overloads/generic arities exist, require ALL to accept unmatched attributes.
            if (componentLookup.TryGetValue(baseName, out var existing))
            {
                componentLookup[baseName] = existing && capturesUnmatched;
            }
            else
            {
                componentLookup[baseName] = capturesUnmatched;
            }
        }

        var violations = new List<string>();
        foreach (var file in EnumerateFiles("src", "*.razor"))
        {
            var content = await File.ReadAllTextAsync(file);
            foreach (Match match in BbOpenTagRegex().Matches(content))
            {
                var tagName = match.Groups[1].Value;
                var attrs = match.Groups[2].Value;
                if (!DataTestAttrRegex().IsMatch(attrs))
                {
                    continue;
                }

                if (componentLookup.TryGetValue(tagName, out var acceptsUnmatched) && !acceptsUnmatched)
                {
                    violations.Add($"{RelativePath(file)}: <{tagName} data-test=...> does not capture unmatched attributes; wrap in a native element.");
                }
            }
        }

        await Assert.That(violations).IsEmpty();
    }

    [Test]
    public async Task Hosts_CallUseSecurityDefaults()
    {
        var webProgram = await File.ReadAllTextAsync(Path.Combine(RepoRoot, "src/Bethuya.Hybrid/Bethuya.Hybrid.Web/Program.cs"));
        var backendProgram = await File.ReadAllTextAsync(Path.Combine(RepoRoot, "src/Hackmum.Bethuya.Backend/Program.cs"));

        var webSecIdx = webProgram.IndexOf("app.UseSecurityDefaults()", StringComparison.Ordinal);
        var webMapIdx = webProgram.IndexOf("app.MapRazorComponents", StringComparison.Ordinal);
        var backendSecIdx = backendProgram.IndexOf("app.UseSecurityDefaults()", StringComparison.Ordinal);

        await Assert.That(webSecIdx).IsGreaterThan(-1);
        await Assert.That(webSecIdx).IsLessThan(webMapIdx);
        await Assert.That(backendSecIdx).IsGreaterThan(-1);
    }

    [Test]
    public async Task AppHost_GuardsDevOnlyResourcesAndAvoidsBooleanEnvLiterals()
    {
        var appHostPath = Path.Combine(RepoRoot, "AppHost/AppHost/AppHost.cs");
        var lines = await File.ReadAllLinesAsync(appHostPath);
        var content = string.Join('\n', lines);

        // No raw boolean literals passed to WithEnvironment (breaks ACA Bicep ProcessValue).
        var boolEnvMatches = BoolEnvLiteralRegex().Matches(content);
        await Assert.That(boolEnvMatches.Count).IsEqualTo(0);

        // AddKeycloak and AddScalarApiReference must appear only inside IsLocalDevelopment() blocks.
        foreach (var forbiddenInProd in new[] { ".AddKeycloak(", ".AddScalarApiReference(" })
        {
            var idx = content.IndexOf(forbiddenInProd, StringComparison.Ordinal);
            if (idx < 0)
            {
                continue;
            }

            var prefix = content[..idx];
            var lastGuard = prefix.LastIndexOf("builder.IsLocalDevelopment()", StringComparison.Ordinal);
            await Assert.That(lastGuard).IsGreaterThan(-1);
        }
    }

    private static bool HasCaptureUnmatchedValuesParameter(Type type)
    {
        var current = type;
        while (current is not null && current != typeof(object))
        {
            foreach (var prop in current.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                var param = prop.GetCustomAttribute<ParameterAttribute>();
                if (param is { CaptureUnmatchedValues: true })
                {
                    return true;
                }
            }

            current = current.BaseType;
        }

        return false;
    }

    [GeneratedRegex(@"<PackageReference\b[^>]*\bVersion\s*=", RegexOptions.IgnoreCase)]
    private static partial Regex InlinePackageVersionRegex();

    [GeneratedRegex(@"<Package(?:Reference|Version)\b[^>]*\bInclude\s*=\s*""[^""]*(?:xunit|nunit)[^""]*""", RegexOptions.IgnoreCase)]
    private static partial Regex ForbiddenXmlTestPackageRegex();

    [GeneratedRegex(@"\b(?:Xunit|NUnit)\b|\[(Fact|Theory|TestFixture)\]")]
    private static partial Regex ForbiddenTestFrameworkRegex();

    [GeneratedRegex(@"\bnew\s+(?:System\.Net\.Http\.)?HttpClient\s*\(")]
    private static partial Regex RawHttpClientRegex();

    [GeneratedRegex(@"\.BeginTransactionAsync\s*\(")]
    private static partial Regex BeginTransactionRegex();

    [GeneratedRegex(@"\.CreateExecutionStrategy\s*\(")]
    private static partial Regex CreateExecutionStrategyRegex();

    [GeneratedRegex(@"\b(HttpContext|Microsoft\.EntityFrameworkCore\.Sqlite|indexedDB|InteractiveWebAssembly|InteractiveAuto)\b")]
    private static partial Regex SharedRclForbiddenRegex();

    [GeneratedRegex(@"@rendermode\s+(InteractiveWebAssembly|InteractiveAuto)\b")]
    private static partial Regex WasmOrAutoRenderModeRegex();

    // Matches Razor opening tags for <Bb...> allowing "=>" inside attribute lambdas.
    [GeneratedRegex(@"<(Bb[A-Z]\w*)\b((?:""[^""]*""|'[^']*'|=>|[^>])*)/?>")]
    private static partial Regex BbOpenTagRegex();

    [GeneratedRegex(@"\bdata-test\s*=")]
    private static partial Regex DataTestAttrRegex();

    [GeneratedRegex(@"\.WithEnvironment\([^)]*,\s*(?:true|false)\s*\)")]
    private static partial Regex BoolEnvLiteralRegex();
}
