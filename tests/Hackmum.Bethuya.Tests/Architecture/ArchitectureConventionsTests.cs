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

    private static string RepoPath(string relativePath)
    {
        if (Path.IsPathRooted(relativePath))
        {
            throw new ArgumentException($"Expected a repository-relative path, got '{relativePath}'.", nameof(relativePath));
        }

        return Path.Combine(RepoRoot, relativePath);
    }

    private static IEnumerable<string> EnumerateFiles(string relativeDir, string searchPattern)
    {
        var root = RepoPath(relativeDir);
        if (!Directory.Exists(root))
        {
            throw new DirectoryNotFoundException($"Architecture scan root does not exist: '{relativeDir}' ({root}).");
        }

        return Directory.EnumerateFiles(root, searchPattern, SearchOption.AllDirectories)
            .Where(path =>
            {
                // Filter against repo-relative path so ancestor checkout folders named bin/obj/Migrations never skip scans.
                var normalized = "/" + RelativePath(path);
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
    public async Task Repo_EnforcesTUnitOnlyOutsidePlaywrightE2E()
    {
        // Playwright E2E (tests/Hackmum.Bethuya.E2E) uses MSTest.Sdk intentionally; all other test projects must use TUnit only.
        const string e2ePrefix = "tests/Hackmum.Bethuya.E2E/";
        var violations = new List<string>();

        foreach (var file in EnumerateFiles("tests", "*.cs")
            .Concat(EnumerateFiles("tests", "*.csproj"))
            .Concat(EnumerateFiles(".", "Directory.Packages.props")))
        {
            var rel = RelativePath(file);
            if (Path.GetFileName(file) == nameof(ArchitectureConventionsTests) + ".cs")
            {
                continue;
            }

            var content = await File.ReadAllTextAsync(file);
            var isE2E = rel.StartsWith(e2ePrefix, StringComparison.OrdinalIgnoreCase);
            var isXml = file.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
                || file.EndsWith(".props", StringComparison.OrdinalIgnoreCase);
            var isCentralProps = string.Equals(rel, "Directory.Packages.props", StringComparison.OrdinalIgnoreCase);

            var hasXunitOrNUnit = isXml
                ? ForbiddenXmlXunitNUnitRegex().IsMatch(content)
                : ForbiddenXunitNUnitRegex().IsMatch(content);

            // Allow MSTest packages in Directory.Packages.props (consumed by Hackmum.Bethuya.E2E) and inside E2E itself.
            var hasForbiddenMsTest = !isE2E && !isCentralProps && (isXml
                ? ForbiddenXmlMsTestRegex().IsMatch(content)
                : ForbiddenMsTestRegex().IsMatch(content));

            if (hasXunitOrNUnit || hasForbiddenMsTest)
            {
                violations.Add(rel);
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
            var unwrapped = FindUnwrappedBeginTransactions(content);
            if (unwrapped.Count > 0)
            {
                violations.Add($"{RelativePath(file)} (unwrapped BeginTransactionAsync at lines {string.Join(", ", unwrapped)})");
            }
        }

        await Assert.That(violations).IsEmpty();
    }

    [Test]
    public async Task TransactionScopeHelper_FlagsUnwrappedTransactionEvenWhenStrategyExists()
    {
        const string sample = """
            var strategy = db.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await db.SaveChangesAsync(ct);
            });
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            """;

        var unwrapped = FindUnwrappedBeginTransactions(sample);
        await Assert.That(unwrapped.Count).IsEqualTo(1);
    }

    [Test]
    public async Task TransactionScopeHelper_IgnoresBraceAfterExpressionLambda()
    {
        const string sample = """
            var strategy = db.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async ct => await db.SaveChangesAsync(ct));
            if (useTx)
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);
            }
            """;

        var unwrapped = FindUnwrappedBeginTransactions(sample);
        await Assert.That(unwrapped.Count).IsEqualTo(1);
    }

    [Test]
    public async Task TransactionScopeHelper_RequiresExecutionStrategyReceiver()
    {
        const string sample = """
            // strategy comment must not satisfy a non-strategy receiver
            await queue.ExecuteAsync(async () =>
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);
            });
            """;

        var unwrapped = FindUnwrappedBeginTransactions(sample);
        await Assert.That(unwrapped.Count).IsEqualTo(1);
    }

    [Test]
    public async Task TransactionScopeHelper_SkipsCharLiteralBraces()
    {
        const string sample = """
            var strategy = db.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                var marker = '}';
                _ = marker;
                await using var tx = await db.Database.BeginTransactionAsync(ct);
            });
            """;

        var unwrapped = FindUnwrappedBeginTransactions(sample);
        await Assert.That(unwrapped).IsEmpty();
    }

    [Test]
    public async Task TransactionScopeHelper_ScopesStrategyAssignmentToCurrentReceiver()
    {
        const string sample = """
            void Good()
            {
                var strategy = db.Database.CreateExecutionStrategy();
                strategy.ExecuteAsync(async () => { await db.SaveChangesAsync(ct); });
            }
            void Bad()
            {
                var strategy = queue;
                strategy.ExecuteAsync(async () =>
                {
                    await using var tx = await db.Database.BeginTransactionAsync(ct);
                });
            }
            """;

        var unwrapped = FindUnwrappedBeginTransactions(sample);
        await Assert.That(unwrapped.Count).IsEqualTo(1);
    }

    [Test]
    public async Task TransactionScopeHelper_SkipsRawStringLiteralDelimiters()
    {
        var sample =
            "var strategy = db.Database.CreateExecutionStrategy();\n" +
            "await strategy.ExecuteAsync(async () =>\n" +
            "{\n" +
            "    var text = \"\"\"say \")\" now\"\"\";\n" +
            "    _ = text;\n" +
            "    await using var tx = await db.Database.BeginTransactionAsync(ct);\n" +
            "});\n";

        var unwrapped = FindUnwrappedBeginTransactions(sample);
        await Assert.That(unwrapped).IsEmpty();
    }

    [Test]
    public async Task TransactionScopeHelper_SelectsLambdaBodyNotStateInitializer()
    {
        const string sample = """
            var strategy = db.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(
                new Ctx { Tx = db.Database.BeginTransactionAsync(ct) },
                async (s, ct) =>
                {
                    await s.Work(ct);
                });
            """;

        var unwrapped = FindUnwrappedBeginTransactions(sample);
        await Assert.That(unwrapped.Count).IsEqualTo(1);
    }

    [Test]
    public async Task TransactionScopeHelper_AllowsWhitespaceInDirectCreateExecutionStrategy()
    {
        const string sample = """
            await db.Database.CreateExecutionStrategy( ).ExecuteAsync(async () =>
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);
            });
            """;

        var unwrapped = FindUnwrappedBeginTransactions(sample);
        await Assert.That(unwrapped).IsEmpty();
    }

    [Test]
    public async Task TransactionScopeHelper_DoesNotInheritAssignmentFromClosedSiblingMethod()
    {
        const string sample = """
            void Good()
            {
                var strategy = db.Database.CreateExecutionStrategy();
                strategy.ExecuteAsync(async () => { await db.SaveChangesAsync(ct); });
            }
            void Bad()
            {
                strategy.ExecuteAsync(async () =>
                {
                    await using var tx = await db.Database.BeginTransactionAsync(ct);
                });
            }
            """;

        var unwrapped = FindUnwrappedBeginTransactions(sample);
        await Assert.That(unwrapped.Count).IsEqualTo(1);
    }

    [Test]
    public async Task TransactionScopeHelper_SkipsLambdaInsideStateArgument()
    {
        const string sample = """
            var strategy = db.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(
                new Ctx { Log = () => { } },
                async (s, ct) =>
                {
                    await using var tx = await db.Database.BeginTransactionAsync(ct);
                });
            """;

        var unwrapped = FindUnwrappedBeginTransactions(sample);
        await Assert.That(unwrapped).IsEmpty();
    }

    [Test]
    public async Task TransactionScopeHelper_SkipsCommentsBetweenArrowAndBody()
    {
        const string sample = """
            var strategy = db.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () => /* retry */ {
                await using var tx = await db.Database.BeginTransactionAsync(ct);
            });
            """;

        var unwrapped = FindUnwrappedBeginTransactions(sample);
        await Assert.That(unwrapped).IsEmpty();
    }

    [Test]
    public async Task TransactionScopeHelper_IgnoresEqualityChecksAfterAssignment()
    {
        const string sample = """
            var strategy = db.Database.CreateExecutionStrategy();
            if (strategy == null) throw new InvalidOperationException();
            await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);
            });
            """;

        var unwrapped = FindUnwrappedBeginTransactions(sample);
        await Assert.That(unwrapped).IsEmpty();
    }

    [Test]
    [Arguments("using var c = new HttpClient();", true)]
    [Arguments("using var c = new System.Net.Http.HttpClient();", true)]
    [Arguments("HttpClient client = new();", true)]
    [Arguments("System.Net.Http.HttpClient client = new(handler);", true)]
    [Arguments("var client = factory.CreateClient();", false)]
    public async Task RawHttpClientRegex_DetectsTargetTypedConstruction(string code, bool expectedViolation)
    {
        await Assert.That(RawHttpClientRegex().IsMatch(code)).IsEqualTo(expectedViolation);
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

            if (HasForbiddenRenderMode(content, isSensitive))
            {
                violations.Add(RelativePath(file));
            }
        }

        await Assert.That(violations).IsEmpty();
    }

    [Test]
    [Arguments("""<Routes @rendermode="InteractiveAuto" />""", false, true)]
    [Arguments("""<Routes @rendermode='InteractiveAuto' />""", false, true)]
    [Arguments("""<Routes @rendermode="new InteractiveAutoRenderMode(prerender: flags['p'])" />""", false, true)]
    [Arguments("""<Routes @rendermode="RenderMode.InteractiveWebAssembly" />""", false, true)]
    [Arguments("""<Routes @rendermode='RenderMode.InteractiveWebAssembly' />""", false, true)]
    [Arguments("""<Routes @rendermode="InteractiveServer" />""", false, false)]
    [Arguments("""@attribute [Authorize]\n@rendermode RenderMode.InteractiveAuto""", true, true)]
    [Arguments("""@attribute [Authorize]\n@rendermode InteractiveWebAssemblyRenderMode""", true, true)]
    [Arguments("""@attribute [Authorize]\n@rendermode InteractiveServer""", true, false)]
    public async Task RenderModeHelper_CatchesRouterAndQualifiedForms(string markup, bool isSensitive, bool expectedViolation)
    {
        await Assert.That(HasForbiddenRenderMode(markup, isSensitive)).IsEqualTo(expectedViolation);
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
            componentLookup[baseName] = componentLookup.TryGetValue(baseName, out var existing)
                ? existing && capturesUnmatched
                : capturesUnmatched;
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
        var webProgram = await File.ReadAllTextAsync(RepoPath("src/Bethuya.Hybrid/Bethuya.Hybrid.Web/Program.cs"));
        var backendProgram = await File.ReadAllTextAsync(RepoPath("src/Hackmum.Bethuya.Backend/Program.cs"));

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
        var appHostPath = RepoPath("AppHost/AppHost/AppHost.cs");
        var content = await File.ReadAllTextAsync(appHostPath);

        // No raw boolean literals passed to WithEnvironment (breaks ACA Bicep ProcessValue).
        var boolEnvMatches = BoolEnvLiteralRegex().Matches(content);
        await Assert.That(boolEnvMatches.Count).IsEqualTo(0);

        var unguarded = FindUnguardedDevOnlyResources(content, [".AddKeycloak(", ".AddScalarApiReference("]);
        await Assert.That(unguarded).IsEmpty();
    }

    [Test]
    public async Task AppHostGuardHelper_FlagsUnguardedCallsAfterClosedBlock()
    {
        const string sample = """
            if (builder.IsLocalDevelopment())
            {
                var x = builder.AddKeycloak("keycloak", 8081);
            }
            builder.AddScalarApiReference().WithApiReference(backend);
            """;

        var unguarded = FindUnguardedDevOnlyResources(sample, [".AddKeycloak(", ".AddScalarApiReference("]);
        await Assert.That(unguarded.Count).IsEqualTo(1);
        await Assert.That(unguarded[0]).Contains(".AddScalarApiReference(");
    }

    [Test]
    public async Task MauiShell_PreloadsSameSharedJsScriptsAsWebAppShell()
    {
        var webAppRazor = await File.ReadAllTextAsync(RepoPath("src/Bethuya.Hybrid/Bethuya.Hybrid.Web/Components/App.razor"));
        var mauiIndex = await File.ReadAllTextAsync(RepoPath("src/Bethuya.Hybrid/Bethuya.Hybrid/wwwroot/index.html"));

        var webScripts = SharedJsScriptRegex().Matches(webAppRazor)
            .Select(m => m.Groups[1].Value)
            .Order(StringComparer.Ordinal)
            .ToList();
        var mauiScripts = SharedJsScriptRegex().Matches(mauiIndex)
            .Select(m => m.Groups[1].Value)
            .Order(StringComparer.Ordinal)
            .ToList();

        await Assert.That(webScripts).IsNotEmpty();
        await Assert.That(mauiScripts).IsEquivalentTo(webScripts);
    }

    [Test]
    public async Task ProductionCode_DoesNotCallEnsureCreated()
    {
        var violations = new List<string>();
        foreach (var file in EnumerateFiles("src", "*.cs"))
        {
            var content = await File.ReadAllTextAsync(file);
            if (EnsureCreatedRegex().IsMatch(content))
            {
                violations.Add(RelativePath(file));
            }
        }

        await Assert.That(violations).IsEmpty();
    }

    [Test]
    public async Task AppHost_ResourceNamesDoNotContainConsecutiveHyphens()
    {
        var violations = new List<string>();
        foreach (var file in EnumerateFiles("AppHost", "*.cs"))
        {
            var content = await File.ReadAllTextAsync(file);
            foreach (Match match in AspireResourceNameRegex().Matches(content))
            {
                var method = match.Groups[1].Value;
                var name = match.Groups[2].Value;
                if (name.Contains("--", StringComparison.Ordinal))
                {
                    violations.Add($"{RelativePath(file)}: {method}(\"{name}\")");
                }
            }
        }

        await Assert.That(violations).IsEmpty();
    }

    [Test]
    public async Task SharedRefitRoutes_MatchBackendEndpoints()
    {
        var backendRoutes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var unknownReceivers = new List<string>();

        foreach (var file in EnumerateFiles("src/Hackmum.Bethuya.Backend/Endpoints", "*.cs"))
        {
            var content = await File.ReadAllTextAsync(file);
            var events = MapGroupAssignmentRegex().Matches(content)
                .Select(m => (Index: m.Index, VarName: m.Groups[1].Value, Prefix: m.Groups[2].Value.TrimEnd('/')))
                .ToList();

            foreach (Match match in MapHttpVerbRegex().Matches(content))
            {
                var receiver = match.Groups[1].Value;
                var verb = match.Groups[2].Value.ToUpperInvariant();
                var route = match.Groups[3].Value;

                if (route.StartsWith("/api/", StringComparison.OrdinalIgnoreCase) || string.Equals(receiver, "app", StringComparison.Ordinal))
                {
                    backendRoutes.Add($"{verb} {NormalizeRouteTemplate(route)}");
                    continue;
                }

                // Resolve to the most recent MapGroup assignment for this specific receiver variable.
                var matchingGroup = events
                    .Where(g => g.Index < match.Index && string.Equals(g.VarName, receiver, StringComparison.Ordinal))
                    .LastOrDefault();

                if (matchingGroup.Prefix is null)
                {
                    unknownReceivers.Add($"{RelativePath(file)}: {receiver}.Map{verb}(\"{route}\") has no preceding MapGroup assignment");
                    continue;
                }

                var combined = route == "/" ? matchingGroup.Prefix : $"{matchingGroup.Prefix}{route}";
                backendRoutes.Add($"{verb} {NormalizeRouteTemplate(combined)}");
            }
        }

        await Assert.That(unknownReceivers).IsEmpty();

        var missing = new List<string>();
        foreach (var file in EnumerateFiles("src/Bethuya.Hybrid/Bethuya.Hybrid.Shared", "*.cs"))
        {
            var content = await File.ReadAllTextAsync(file);
            missing.AddRange(
                RefitRouteRegex().Matches(content)
                    .Select(m => $"{m.Groups[1].Value.ToUpperInvariant()} {NormalizeRouteTemplate(m.Groups[2].Value)}")
                    .Where(key => !backendRoutes.Contains(key))
                    .Select(key => $"{RelativePath(file)}: {key}"));
        }

        await Assert.That(missing).IsEmpty();
    }

    private static bool HasForbiddenRenderMode(string content, bool isSensitive)
    {
        if (RoutesForbiddenRenderModeRegex().IsMatch(content))
        {
            return true;
        }

        return isSensitive && WasmOrAutoRenderModeRegex().IsMatch(content);
    }

    private static List<int> FindUnwrappedBeginTransactions(string content)
    {
        var executeSpans = FindCallbackSpans(content, "ExecuteAsync(");

        return BeginTransactionRegex().Matches(content)
            .Select(match => match.Index)
            .Where(idx => !executeSpans.Any(span =>
                idx >= span.OpenBrace && idx <= span.CloseBrace && span.HasStrategyContext))
            .Select(idx => content[..idx].Count(c => c == '\n') + 1)
            .ToList();
    }

    private static List<(int OpenBrace, int CloseBrace, bool HasStrategyContext)> FindCallbackSpans(string content, string token)
    {
        var spans = new List<(int, int, bool)>();
        var assignments = VariableAssignmentRegex().Matches(content)
            .Select(m => (Index: m.Index, VarName: m.Groups[1].Value, Rhs: m.Groups[2].Value))
            .ToList();
        var searchFrom = 0;

        while (true)
        {
            var idx = content.IndexOf(token, searchFrom, StringComparison.Ordinal);
            if (idx < 0)
            {
                break;
            }

            var openParen = idx + token.Length - 1;
            searchFrom = idx + token.Length;
            var closeParen = FindMatchingDelimiter(content, openParen, '(', ')');
            if (closeParen < 0)
            {
                continue;
            }

            // Pick the lambda body brace (preceded by '=>'), not a state object initializer brace in ExecuteAsync(state, ...).
            var openBrace = FindLambdaBodyOpenBrace(content, openParen + 1, closeParen);
            if (openBrace < 0)
            {
                continue;
            }

            var closeBrace = FindMatchingCloseBrace(content, openBrace);
            if (closeBrace < 0 || closeBrace > closeParen)
            {
                continue;
            }

            // Require the receiver immediately before .ExecuteAsync( to be CreateExecutionStrategy() or most recently assigned from it.
            var hasStrategy = HasExecutionStrategyReceiver(content, idx, assignments);
            spans.Add((openBrace, closeBrace, hasStrategy));
        }

        return spans;
    }

    private static int FindLambdaBodyOpenBrace(string content, int startIndex, int endExclusive)
    {
        // Split at top-level commas so nested lambdas inside state initializers (e.g. new Ctx { Log = () => { } })
        // cannot shadow the operation callback argument.
        var argStart = startIndex;
        var parenDepth = 0;
        var braceDepth = 0;
        var bracketDepth = 0;
        var inString = false;
        var inVerbatimString = false;
        var rawQuoteCount = 0;
        var inChar = false;
        var inLineComment = false;
        var inBlockComment = false;

        for (var i = startIndex; i <= endExclusive; i++)
        {
            var atEnd = i == endExclusive;
            var ch = atEnd ? ',' : content[i];
            var next = !atEnd && i + 1 < endExclusive ? content[i + 1] : '\0';

            if (!atEnd)
            {
                if (inLineComment)
                {
                    if (ch == '\n')
                    {
                        inLineComment = false;
                    }

                    continue;
                }

                if (inBlockComment)
                {
                    if (ch == '*' && next == '/')
                    {
                        inBlockComment = false;
                        i++;
                    }

                    continue;
                }

                if (rawQuoteCount > 0)
                {
                    if (ch == '"')
                    {
                        var run = CountConsecutiveQuotes(content, i);
                        if (run >= rawQuoteCount)
                        {
                            i += rawQuoteCount - 1;
                            rawQuoteCount = 0;
                        }
                        else
                        {
                            i += run - 1;
                        }
                    }

                    continue;
                }

                if (inVerbatimString)
                {
                    if (ch == '"')
                    {
                        if (next == '"')
                        {
                            i++;
                        }
                        else
                        {
                            inVerbatimString = false;
                        }
                    }

                    continue;
                }

                if (inString)
                {
                    if (ch == '\\')
                    {
                        i++;
                    }
                    else if (ch == '"')
                    {
                        inString = false;
                    }

                    continue;
                }

                if (inChar)
                {
                    if (ch == '\\')
                    {
                        i++;
                    }
                    else if (ch == '\'')
                    {
                        inChar = false;
                    }

                    continue;
                }

                if (ch == '/' && next == '/')
                {
                    inLineComment = true;
                    i++;
                    continue;
                }

                if (ch == '/' && next == '*')
                {
                    inBlockComment = true;
                    i++;
                    continue;
                }

                if (ch == '@' && next == '"')
                {
                    inVerbatimString = true;
                    i++;
                    continue;
                }

                if (ch == '"')
                {
                    var run = CountConsecutiveQuotes(content, i);
                    if (run >= 3)
                    {
                        rawQuoteCount = run;
                        i += run - 1;
                    }
                    else
                    {
                        inString = true;
                    }

                    continue;
                }

                if (ch == '\'')
                {
                    inChar = true;
                    continue;
                }

                if (ch == '(') { parenDepth++; continue; }
                if (ch == ')') { parenDepth--; continue; }
                if (ch == '{') { braceDepth++; continue; }
                if (ch == '}') { braceDepth--; continue; }
                if (ch == '[') { bracketDepth++; continue; }
                if (ch == ']') { bracketDepth--; continue; }
            }

            if (ch == ',' && parenDepth == 0 && braceDepth == 0 && bracketDepth == 0)
            {
                var brace = FindTopLevelLambdaBraceInArgument(content, argStart, i);
                if (brace >= 0)
                {
                    return brace;
                }

                argStart = i + 1;
            }
        }

        return -1;
    }

    private static int FindTopLevelLambdaBraceInArgument(string content, int startIndex, int endExclusive)
    {
        var parenDepth = 0;
        var braceDepth = 0;
        var bracketDepth = 0;

        for (var i = startIndex; i < endExclusive - 1; i++)
        {
            var ch = content[i];
            var next = content[i + 1];

            if (ch == '/' && next == '/')
            {
                var nl = content.IndexOf('\n', i + 2);
                if (nl < 0 || nl >= endExclusive) { return -1; }
                i = nl;
                continue;
            }

            if (ch == '/' && next == '*')
            {
                var close = content.IndexOf("*/", i + 2, StringComparison.Ordinal);
                if (close < 0 || close >= endExclusive) { return -1; }
                i = close + 1;
                continue;
            }

            if (ch == '(') { parenDepth++; continue; }
            if (ch == ')') { parenDepth--; continue; }
            if (ch == '{') { braceDepth++; continue; }
            if (ch == '}') { braceDepth--; continue; }
            if (ch == '[') { bracketDepth++; continue; }
            if (ch == ']') { bracketDepth--; continue; }

            if (ch == '=' && next == '>' && parenDepth == 0 && braceDepth == 0 && bracketDepth == 0)
            {
                var braceIdx = SkipWhitespaceAndComments(content, i + 2, endExclusive);
                return braceIdx < endExclusive && content[braceIdx] == '{' ? braceIdx : -1;
            }
        }

        return -1;
    }

    private static int SkipWhitespaceAndComments(string content, int index, int endExclusive)
    {
        var i = index;
        while (i < endExclusive)
        {
            if (char.IsWhiteSpace(content[i]))
            {
                i++;
                continue;
            }

            if (i + 1 < endExclusive && content[i] == '/' && content[i + 1] == '/')
            {
                var nl = content.IndexOf('\n', i + 2);
                i = nl < 0 ? endExclusive : nl + 1;
                continue;
            }

            if (i + 1 < endExclusive && content[i] == '/' && content[i + 1] == '*')
            {
                var close = content.IndexOf("*/", i + 2, StringComparison.Ordinal);
                i = close < 0 ? endExclusive : close + 2;
                continue;
            }

            break;
        }

        return i;
    }

    private static bool IsInScopeOf(string content, int declarationIndex, int usageIndex)
    {
        if (declarationIndex >= usageIndex)
        {
            return false;
        }

        // Every '{' opened after declarationIndex must not drop depth below 0 before usageIndex,
        // otherwise declarationIndex lived in a sibling block that already closed.
        var depth = 0;
        for (var i = declarationIndex; i < usageIndex; i++)
        {
            if (content[i] == '{')
            {
                depth++;
            }
            else if (content[i] == '}')
            {
                depth--;
                if (depth < 0)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool HasExecutionStrategyReceiver(
        string content,
        int executeAsyncIndex,
        List<(int Index, string VarName, string Rhs)> assignments)
    {
        var dotIdx = executeAsyncIndex - 1;
        while (dotIdx >= 0 && char.IsWhiteSpace(content[dotIdx]))
        {
            dotIdx--;
        }

        if (dotIdx < 0 || content[dotIdx] != '.')
        {
            return false;
        }

        var end = dotIdx;
        while (end > 0 && char.IsWhiteSpace(content[end - 1]))
        {
            end--;
        }

        if (DirectCreateExecutionStrategySuffixRegex().IsMatch(content[..end]))
        {
            return true;
        }

        var start = end;
        while (start > 0 && (char.IsLetterOrDigit(content[start - 1]) || content[start - 1] == '_'))
        {
            start--;
        }

        var receiverName = content[start..end];
        if (string.IsNullOrEmpty(receiverName))
        {
            return false;
        }

        // Check only the most recent in-scope assignment to this receiver variable before ExecuteAsync(.
        var latestAssignment = assignments
            .Where(a => a.Index < executeAsyncIndex
                && string.Equals(a.VarName, receiverName, StringComparison.Ordinal)
                && IsInScopeOf(content, a.Index, executeAsyncIndex))
            .LastOrDefault();

        return latestAssignment.Rhs is not null
            && CreateExecutionStrategyCallRegex().IsMatch(latestAssignment.Rhs);
    }

    private static List<string> FindUnguardedDevOnlyResources(string content, string[] resourceTokens)
    {
        var guardSpans = new List<(int OpenBrace, int CloseBrace)>();
        foreach (Match match in LocalDevGuardRegex().Matches(content))
        {
            var openBrace = content.IndexOf('{', match.Index + match.Length - 1);
            if (openBrace < 0)
            {
                continue;
            }

            var closeBrace = FindMatchingCloseBrace(content, openBrace);
            if (closeBrace >= 0)
            {
                guardSpans.Add((openBrace, closeBrace));
            }
        }

        var unguarded = new List<string>();
        foreach (var token in resourceTokens)
        {
            var searchFrom = 0;
            while (true)
            {
                var idx = content.IndexOf(token, searchFrom, StringComparison.Ordinal);
                if (idx < 0)
                {
                    break;
                }

                searchFrom = idx + token.Length;
                // Ignore occurrences inside single-line comments.
                var lineStart = content.LastIndexOf('\n', idx) + 1;
                if (content[lineStart..idx].Contains("//", StringComparison.Ordinal))
                {
                    continue;
                }

                var isGuarded = guardSpans.Any(span => idx > span.OpenBrace && idx < span.CloseBrace);
                if (!isGuarded)
                {
                    var line = content[..idx].Count(c => c == '\n') + 1;
                    unguarded.Add($"{token} at line {line}");
                }
            }
        }

        return unguarded;
    }

    private static int FindMatchingCloseBrace(string content, int openBraceIndex) =>
        FindMatchingDelimiter(content, openBraceIndex, '{', '}');

    private static int FindMatchingDelimiter(string content, int openIndex, char openDelimiter, char closeDelimiter)
    {
        var depth = 0;
        var inString = false;
        var inVerbatimString = false;
        var rawStringQuoteCount = 0;
        var inChar = false;
        var inLineComment = false;
        var inBlockComment = false;

        for (var i = openIndex; i < content.Length; i++)
        {
            var ch = content[i];
            var next = i + 1 < content.Length ? content[i + 1] : '\0';

            if (inLineComment)
            {
                if (ch == '\n')
                {
                    inLineComment = false;
                }

                continue;
            }

            if (inBlockComment)
            {
                if (ch == '*' && next == '/')
                {
                    inBlockComment = false;
                    i++;
                }

                continue;
            }

            if (rawStringQuoteCount > 0)
            {
                if (ch == '"')
                {
                    var run = CountConsecutiveQuotes(content, i);
                    if (run >= rawStringQuoteCount)
                    {
                        i += rawStringQuoteCount - 1;
                        rawStringQuoteCount = 0;
                    }
                    else
                    {
                        i += run - 1;
                    }
                }

                continue;
            }

            if (inVerbatimString)
            {
                if (ch == '"')
                {
                    if (next == '"')
                    {
                        i++;
                    }
                    else
                    {
                        inVerbatimString = false;
                    }
                }

                continue;
            }

            if (inString)
            {
                if (ch == '\\')
                {
                    i++;
                }
                else if (ch == '"')
                {
                    inString = false;
                }

                continue;
            }

            if (inChar)
            {
                if (ch == '\\')
                {
                    i++;
                }
                else if (ch == '\'')
                {
                    inChar = false;
                }

                continue;
            }

            if (ch == '/' && next == '/')
            {
                inLineComment = true;
                i++;
            }
            else if (ch == '/' && next == '*')
            {
                inBlockComment = true;
                i++;
            }
            else if (ch == '@' && next == '"')
            {
                inVerbatimString = true;
                i++;
            }
            else if (ch == '"')
            {
                var run = CountConsecutiveQuotes(content, i);
                if (run >= 3)
                {
                    rawStringQuoteCount = run;
                    i += run - 1;
                }
                else
                {
                    inString = true;
                }
            }
            else if (ch == '\'')
            {
                inChar = true;
            }
            else if (ch == openDelimiter)
            {
                depth++;
            }
            else if (ch == closeDelimiter)
            {
                depth--;
                if (depth == 0)
                {
                    return i;
                }
            }
        }

        return -1;
    }

    private static int CountConsecutiveQuotes(string content, int startIndex)
    {
        var count = 0;
        while (startIndex + count < content.Length && content[startIndex + count] == '"')
        {
            count++;
        }

        return count;
    }

    private static string NormalizeRouteTemplate(string route)
    {
        // Strip route constraints (e.g. {eventId:guid} -> {}) and normalize parameter names to {}.
        var trimmed = route.TrimEnd('/');
        if (string.IsNullOrEmpty(trimmed))
        {
            return "/";
        }

        return RouteParamRegex().Replace(trimmed, "{}");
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

    [GeneratedRegex(@"<(?:Project|PackageReference|PackageVersion)\b[^>]*\b(?:Include|Sdk)\s*=\s*""[^""]*(?:xunit|nunit)[^""]*""", RegexOptions.IgnoreCase)]
    private static partial Regex ForbiddenXmlXunitNUnitRegex();

    [GeneratedRegex(@"\b(?:Xunit|NUnit)\b|\[(Fact|Theory|TestFixture)\]")]
    private static partial Regex ForbiddenXunitNUnitRegex();

    [GeneratedRegex(@"<(?:Project|PackageReference|PackageVersion)\b[^>]*\b(?:Include|Sdk)\s*=\s*""[^""]*MSTest[^""]*""", RegexOptions.IgnoreCase)]
    private static partial Regex ForbiddenXmlMsTestRegex();

    [GeneratedRegex(@"\bMSTest\b|\[(?:TestClass|TestMethod)\]")]
    private static partial Regex ForbiddenMsTestRegex();

    [GeneratedRegex(@"\bnew\s+(?:System\.Net\.Http\.)?HttpClient\s*\(|\b(?:System\.Net\.Http\.)?HttpClient\s+\w+\s*=\s*new\s*\(")]
    private static partial Regex RawHttpClientRegex();

    // Exclude equality/relational operators ('==', '!=', '<=', '>=') and lambda arrows ('=>').
    [GeneratedRegex(@"\b(?:var|IExecutionStrategy|\w+\s+)?(\w+)\s*(?<![=!<>])=(?![=>])\s*([^;]+);")]
    private static partial Regex VariableAssignmentRegex();

    [GeneratedRegex(@"\bCreateExecutionStrategy\s*\(\s*\)\s*$")]
    private static partial Regex DirectCreateExecutionStrategySuffixRegex();

    [GeneratedRegex(@"\bCreateExecutionStrategy\s*\(\s*\)")]
    private static partial Regex CreateExecutionStrategyCallRegex();

    [GeneratedRegex(@"\.BeginTransactionAsync\s*\(")]
    private static partial Regex BeginTransactionRegex();

    [GeneratedRegex(@"\bif\s*\(\s*builder\.IsLocalDevelopment\s*\(\s*\)\s*\)\s*\{")]
    private static partial Regex LocalDevGuardRegex();

    [GeneratedRegex(@"\b(HttpContext|Microsoft\.EntityFrameworkCore\.Sqlite|indexedDB|InteractiveWebAssembly|InteractiveAuto)\b")]
    private static partial Regex SharedRclForbiddenRegex();

    [GeneratedRegex(@"<Routes\b[^>]*@rendermode\s*=\s*(?:""[^""]*(?:InteractiveWebAssembly|InteractiveAuto)[^""]*""|'[^']*(?:InteractiveWebAssembly|InteractiveAuto)[^']*')", RegexOptions.IgnoreCase)]
    private static partial Regex RoutesForbiddenRenderModeRegex();

    [GeneratedRegex(@"@rendermode\s+(?:RenderMode\.)?(?:InteractiveWebAssembly|InteractiveAuto)(?:RenderMode)?\b")]
    private static partial Regex WasmOrAutoRenderModeRegex();

    // Matches Razor opening tags for <Bb...> allowing "=>" inside attribute lambdas.
    [GeneratedRegex(@"<(Bb[A-Z]\w*)\b((?:""[^""]*""|'[^']*'|=>|[^>])*)/?>")]
    private static partial Regex BbOpenTagRegex();

    [GeneratedRegex(@"\bdata-test\s*=")]
    private static partial Regex DataTestAttrRegex();

    [GeneratedRegex(@"\.WithEnvironment\([^)]*,\s*(?:true|false)\s*\)")]
    private static partial Regex BoolEnvLiteralRegex();

    [GeneratedRegex(@"<script\s+src=""(_content/Bethuya\.Hybrid\.Shared/js/[^""]+)""")]
    private static partial Regex SharedJsScriptRegex();

    [GeneratedRegex(@"\.EnsureCreated(?:Async)?\s*\(")]
    private static partial Regex EnsureCreatedRegex();

    // Excludes AddBridgedSecret intentionally: Key Vault secret names use '--' separators.
    [GeneratedRegex(@"\.(AddDotnetProject|AddPostgres|AddDatabase|AddKeycloak|AddFoundry|AddAzureContainerAppEnvironment|AddAzureKeyVault|AddParameter)\s*\(\s*""([^""]+)""")]
    private static partial Regex AspireResourceNameRegex();

    [GeneratedRegex(@"\bvar\s+(\w+)\s*=\s*[^;]*\.MapGroup\(""([^""]+)""")]
    private static partial Regex MapGroupAssignmentRegex();

    [GeneratedRegex(@"\b(app|group|\w+)\.Map(Get|Post|Put|Delete|Patch)\(""([^""]+)""")]
    private static partial Regex MapHttpVerbRegex();

    [GeneratedRegex(@"\[(Get|Post|Put|Delete|Patch)\(""([^""]+)""\)\]")]
    private static partial Regex RefitRouteRegex();

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex RouteParamRegex();
}
