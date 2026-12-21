using System.Reflection;
using System.Text.RegularExpressions;
using BlazorBlueprint.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Hackmum.Bethuya.Tests.Architecture;

/// <summary>
/// Executable architecture and repository convention checks replacing duplicated prose rules
/// in AGENTS.md, CLAUDE.md, .github/copilot-instructions.md, and stale skills.
/// Uses Roslyn (<see cref="CSharpSyntaxTree"/>) for C# structural checks.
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
            if (HasRawHttpClientInstantiation(content))
            {
                violations.Add(RelativePath(file));
            }
        }

        await Assert.That(violations).IsEmpty();
    }

    [Test]
    [Arguments("using var c = new HttpClient();", true)]
    [Arguments("using var c = new System.Net.Http.HttpClient();", true)]
    [Arguments("HttpClient client = new();", true)]
    [Arguments("System.Net.Http.HttpClient client = new(handler);", true)]
    [Arguments("var client = factory.CreateClient();", false)]
    public async Task RawHttpClientHelper_DetectsDirectAndTargetTypedConstruction(string code, bool expectedViolation)
    {
        await Assert.That(HasRawHttpClientInstantiation(code)).IsEqualTo(expectedViolation);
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
            void M()
            {
                var strategy = db.Database.CreateExecutionStrategy();
                await strategy.ExecuteAsync(async () =>
                {
                    await db.SaveChangesAsync(ct);
                });
                await using var tx = await db.Database.BeginTransactionAsync(ct);
            }
            """;

        await Assert.That(FindUnwrappedBeginTransactions(sample).Count).IsEqualTo(1);
    }

    [Test]
    public async Task TransactionScopeHelper_IgnoresBraceAfterExpressionLambda()
    {
        const string sample = """
            void M()
            {
                var strategy = db.Database.CreateExecutionStrategy();
                await strategy.ExecuteAsync(async ct => await db.SaveChangesAsync(ct));
                if (useTx)
                {
                    await using var tx = await db.Database.BeginTransactionAsync(ct);
                }
            }
            """;

        await Assert.That(FindUnwrappedBeginTransactions(sample).Count).IsEqualTo(1);
    }

    [Test]
    public async Task TransactionScopeHelper_RequiresExecutionStrategyReceiver()
    {
        const string sample = """
            void M()
            {
                // strategy comment must not satisfy a non-strategy receiver
                await queue.ExecuteAsync(async () =>
                {
                    await using var tx = await db.Database.BeginTransactionAsync(ct);
                });
            }
            """;

        await Assert.That(FindUnwrappedBeginTransactions(sample).Count).IsEqualTo(1);
    }

    [Test]
    public async Task TransactionScopeHelper_SkipsCharLiteralAndRawStringDelimiters()
    {
        var sample =
            "void M()\n" +
            "{\n" +
            "    var strategy = db.Database.CreateExecutionStrategy();\n" +
            "    var marker = '}';\n" +
            "    _ = marker;\n" +
            "    await strategy.ExecuteAsync(async () =>\n" +
            "    {\n" +
            "        var text = \"\"\"say \")\" now\"\"\";\n" +
            "        _ = text;\n" +
            "        await using var tx = await db.Database.BeginTransactionAsync(ct);\n" +
            "    });\n" +
            "}\n";

        await Assert.That(FindUnwrappedBeginTransactions(sample)).IsEmpty();
    }

    [Test]
    public async Task TransactionScopeHelper_HandlesParenthesizedLambdaAndInnerBlockAssignment()
    {
        const string sample = """
            void M()
            {
                IExecutionStrategy strategy;
                {
                    strategy = db.Database.CreateExecutionStrategy();
                }
                if (strategy == null) throw new InvalidOperationException();
                await strategy.ExecuteAsync((async () => /* retry */
                {
                    await using var tx = await db.Database.BeginTransactionAsync(ct);
                }));
            }
            """;

        await Assert.That(FindUnwrappedBeginTransactions(sample)).IsEmpty();
    }

    [Test]
    public async Task TransactionScopeHelper_DistinguishesStateInitializerAndSiblingMethods()
    {
        const string sample = """
            void Good()
            {
                var strategy = db.Database.CreateExecutionStrategy();
                await strategy.ExecuteAsync(
                    new Ctx { Log = () => { } },
                    async (s, ct) =>
                    {
                        await using var tx = await db.Database.BeginTransactionAsync(ct);
                    });
            }
            void BadInitializer()
            {
                var strategy = db.Database.CreateExecutionStrategy();
                await strategy.ExecuteAsync(
                    new Ctx { Tx = db.Database.BeginTransactionAsync(ct) },
                    async (s, ct) => { await s.Work(ct); });
            }
            void BadSibling()
            {
                await strategy.ExecuteAsync(async () =>
                {
                    await using var tx = await db.Database.BeginTransactionAsync(ct);
                });
            }
            void BadWrapper()
            {
                var strategy = Wrap(db.Database.CreateExecutionStrategy());
                await strategy.ExecuteAsync(async () =>
                {
                    await using var tx = await db.Database.BeginTransactionAsync(ct);
                });
            }
            """;

        await Assert.That(FindUnwrappedBeginTransactions(sample).Count).IsEqualTo(3);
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
        var content = await File.ReadAllTextAsync(RepoPath("AppHost/AppHost/AppHost.cs"));
        var root = CSharpSyntaxTree.ParseText(content).GetRoot();

        // No raw boolean literals passed to WithEnvironment (breaks ACA Bicep ProcessValue).
        var boolEnvCalls = root.DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Where(inv => GetInvokedMethodName(inv) == "WithEnvironment"
                && inv.ArgumentList.Arguments.Any(arg =>
                    arg.Expression.IsKind(SyntaxKind.TrueLiteralExpression)
                    || arg.Expression.IsKind(SyntaxKind.FalseLiteralExpression)))
            .ToList();
        await Assert.That(boolEnvCalls).IsEmpty();

        var unguarded = FindUnguardedDevOnlyResources(content, ["AddKeycloak", "AddScalarApiReference"]);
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

        var unguarded = FindUnguardedDevOnlyResources(sample, ["AddKeycloak", "AddScalarApiReference"]);
        await Assert.That(unguarded.Count).IsEqualTo(1);
        await Assert.That(unguarded[0]).Contains("AddScalarApiReference");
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
            var root = CSharpSyntaxTree.ParseText(await File.ReadAllTextAsync(file)).GetRoot();
            var hasEnsureCreated = root.DescendantNodes()
                .OfType<InvocationExpressionSyntax>()
                .Any(inv => GetInvokedMethodName(inv) is "EnsureCreated" or "EnsureCreatedAsync");
            if (hasEnsureCreated)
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

    private static bool HasRawHttpClientInstantiation(string source)
    {
        var root = CSharpSyntaxTree.ParseText(source).GetRoot();

        var explicitNew = root.DescendantNodes()
            .OfType<ObjectCreationExpressionSyntax>()
            .Any(o => IsHttpClientType(o.Type));

        var targetTypedNew = root.DescendantNodes()
            .OfType<ImplicitObjectCreationExpressionSyntax>()
            .Any(o =>
            {
                var declarator = o.Ancestors().OfType<VariableDeclaratorSyntax>().FirstOrDefault();
                return declarator?.Parent is VariableDeclarationSyntax decl && IsHttpClientType(decl.Type);
            });

        return explicitNew || targetTypedNew;
    }

    private static bool IsHttpClientType(TypeSyntax type) =>
        type switch
        {
            IdentifierNameSyntax id => id.Identifier.Text == "HttpClient",
            QualifiedNameSyntax q => q.Right.Identifier.Text == "HttpClient",
            _ => false
        };

    private static List<int> FindUnwrappedBeginTransactions(string source)
    {
        var tree = CSharpSyntaxTree.ParseText(source);
        var root = tree.GetRoot();

        return root.DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Where(inv => GetInvokedMethodName(inv) == "BeginTransactionAsync")
            .Where(inv => !IsInsideStrategyExecuteAsync(inv))
            .Select(inv => inv.GetLocation().GetLineSpan().StartLinePosition.Line + 1)
            .ToList();
    }

    private static bool IsInsideStrategyExecuteAsync(InvocationExpressionSyntax beginTx)
    {
        // Walk up through enclosing lambdas; accept only if a lambda is the operation argument of a strategy ExecuteAsync call.
        foreach (var lambda in beginTx.Ancestors().OfType<LambdaExpressionSyntax>())
        {
            var arg = GetEnclosingArgument(lambda);
            if (arg?.Parent is not ArgumentListSyntax argList
                || argList.Parent is not InvocationExpressionSyntax executeCall
                || GetInvokedMethodName(executeCall) != "ExecuteAsync")
            {
                continue;
            }

            if (executeCall.Expression is MemberAccessExpressionSyntax access
                && IsExecutionStrategyExpression(access.Expression, executeCall))
            {
                return true;
            }
        }

        return false;
    }

    private static ArgumentSyntax? GetEnclosingArgument(ExpressionSyntax expression)
    {
        SyntaxNode current = expression;
        while (current.Parent is ParenthesizedExpressionSyntax or CastExpressionSyntax)
        {
            current = current.Parent;
        }

        return current.Parent as ArgumentSyntax;
    }

    private static bool IsExecutionStrategyExpression(ExpressionSyntax receiver, InvocationExpressionSyntax usageSite)
    {
        if (IsDirectCreateExecutionStrategyCall(receiver))
        {
            return true;
        }

        if (receiver is not IdentifierNameSyntax identifier)
        {
            return false;
        }

        var name = identifier.Identifier.Text;
        var container = usageSite.Ancestors()
            .FirstOrDefault(n => n is BaseMethodDeclarationSyntax or LocalFunctionStatementSyntax or CompilationUnitSyntax);
        if (container is null)
        {
            return false;
        }

        // Most recent initializer or assignment to `name` in the same method/local-function scope before `usageSite`.
        ExpressionSyntax? latestRhs = null;
        var latestPos = -1;

        foreach (var node in container.DescendantNodes())
        {
            if (node.SpanStart >= usageSite.SpanStart)
            {
                break;
            }

            if (node is VariableDeclaratorSyntax declarator
                && declarator.Identifier.Text == name
                && declarator.Initializer is not null)
            {
                latestRhs = declarator.Initializer.Value;
                latestPos = node.SpanStart;
            }
            else if (node is AssignmentExpressionSyntax assignment
                && assignment.Left is IdentifierNameSyntax leftId
                && leftId.Identifier.Text == name
                && node.SpanStart > latestPos)
            {
                latestRhs = assignment.Right;
                latestPos = node.SpanStart;
            }
        }

        return latestRhs is not null && IsDirectCreateExecutionStrategyCall(latestRhs);
    }

    private static bool IsDirectCreateExecutionStrategyCall(ExpressionSyntax expression)
    {
        while (expression is ParenthesizedExpressionSyntax paren)
        {
            expression = paren.Expression;
        }

        return expression is InvocationExpressionSyntax inv
            && GetInvokedMethodName(inv) == "CreateExecutionStrategy";
    }

    private static List<string> FindUnguardedDevOnlyResources(string source, string[] resourceMethodNames)
    {
        var tree = CSharpSyntaxTree.ParseText(source);
        var root = tree.GetRoot();
        var targets = resourceMethodNames.ToHashSet(StringComparer.Ordinal);

        return root.DescendantNodes()
            .OfType<InvocationExpressionSyntax>()
            .Where(inv => targets.Contains(GetInvokedMethodName(inv) ?? string.Empty))
            .Where(inv => !inv.Ancestors().OfType<IfStatementSyntax>().Any(ifStmt =>
                ifStmt.Statement.Span.Contains(inv.Span)
                && ifStmt.Condition is InvocationExpressionSyntax condInv
                && GetInvokedMethodName(condInv) == "IsLocalDevelopment"))
            .Select(inv => $"{GetInvokedMethodName(inv)} at line {inv.GetLocation().GetLineSpan().StartLinePosition.Line + 1}")
            .ToList();
    }

    private static string? GetInvokedMethodName(InvocationExpressionSyntax invocation) =>
        invocation.Expression switch
        {
            MemberAccessExpressionSyntax member => member.Name.Identifier.Text,
            IdentifierNameSyntax identifier => identifier.Identifier.Text,
            _ => null
        };

    private static bool HasForbiddenRenderMode(string content, bool isSensitive)
    {
        if (RoutesForbiddenRenderModeRegex().IsMatch(content))
        {
            return true;
        }

        return isSensitive && WasmOrAutoRenderModeRegex().IsMatch(content);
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

    [GeneratedRegex(@"<script\s+src=""(_content/Bethuya\.Hybrid\.Shared/js/[^""]+)""")]
    private static partial Regex SharedJsScriptRegex();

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
