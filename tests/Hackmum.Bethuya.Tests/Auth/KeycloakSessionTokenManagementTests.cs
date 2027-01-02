using System.Net;
using System.Security.Claims;
using Bethuya.Hybrid.Web.Auth;
using Bunit;
using Duende.AccessTokenManagement;
using Duende.AccessTokenManagement.OpenIdConnect;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using NSubstitute;
using Polly.CircuitBreaker;
using Polly.Timeout;
using Refit;

namespace Hackmum.Bethuya.Tests.Auth;

/// <summary>
/// Deterministic tests for Web-only Duende 4.3.0 Keycloak session management:
/// pooled <see cref="IHttpClientFactory"/> handler-to-circuit resolution, multi-user and
/// multi-session isolation, cookie hygiene, fail-closed invalidation, non-Development startup
/// guard, and Duende built-in concurrent refresh synchronization.
/// </summary>
public sealed class KeycloakSessionTokenManagementTests
{
    [Test]
    public async Task PooledHandler_IsolatesDifferentUsersAndSameUserSessions_WithoutHttpContextAccessor()
    {
        var timeProvider = TimeProvider.System;
        var store = new KeycloakServerSideTokenStore(timeProvider);
        var circuitAccessor = new BethuyaCircuitServicesAccessor();

        // Any read of IHttpContextAccessor inside an established circuit must fail the test.
        var throwingHttpContextAccessor = Substitute.For<IHttpContextAccessor>();
        throwingHttpContextAccessor.HttpContext.Returns(_ =>
            throw new InvalidOperationException("IHttpContextAccessor must not be accessed inside an established circuit."));

        var tokenManager = Substitute.For<IUserTokenManager>();
        tokenManager.GetAccessTokenAsync(
                Arg.Any<ClaimsPrincipal>(),
                Arg.Any<UserTokenRequestParameters?>(),
                Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var principal = callInfo.ArgAt<ClaimsPrincipal>(0);
                var sid = KeycloakSessionConstants.GetSessionId(principal)!;
                return Task.FromResult(TokenResult.Success(new UserToken
                {
                    AccessToken = AccessToken.Parse($"tok-{sid}"),
                    AccessTokenType = AccessTokenType.Parse("Bearer"),
                    Expiration = timeProvider.GetUtcNow().AddMinutes(5),
                    ClientId = ClientId.Parse("bethuya-web"),
                    Scope = Scope.ParseOrDefault("openid profile email")
                }));
            });

        var capturedAuth = new System.Collections.Concurrent.ConcurrentDictionary<string, string?>();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(store);
        services.AddSingleton(circuitAccessor);
        services.AddSingleton(throwingHttpContextAccessor);
        services.AddSingleton(tokenManager);
        services.AddTransient<KeycloakBackendAccessTokenHandler>();

        services.AddHttpClient("pooled-backend", c => c.BaseAddress = new Uri("https://backend.local"))
            .AddHttpMessageHandler<KeycloakBackendAccessTokenHandler>()
            .ConfigurePrimaryHttpMessageHandler(() => new StubHandler(req =>
            {
                capturedAuth[req.RequestUri!.AbsolutePath] = req.Headers.Authorization?.Parameter;
                return new HttpResponseMessage(HttpStatusCode.OK);
            }));

        await using var sp = services.BuildServiceProvider();
        var httpClientFactory = sp.GetRequiredService<IHttpClientFactory>();

        // 2 distinct users + 2 concurrent sessions of the SAME user (same sub, distinct bethuya:sid).
        var sessions = new[]
        {
            (Path: "/u1-s1", Sub: "user-1", Sid: "sid-u1-a"),
            (Path: "/u1-s2", Sub: "user-1", Sid: "sid-u1-b"),
            (Path: "/u2-s1", Sub: "user-2", Sid: "sid-u2-a")
        };

        foreach (var s in sessions)
        {
            store.TryStoreInitialSession(s.Sid, CreateUserToken($"tok-{s.Sid}", $"rt-{s.Sid}", timeProvider.GetUtcNow().AddMinutes(5)));
        }

        // Run all 3 circuits concurrently through the SAME pooled IHttpClientFactory client pipeline.
        var tasks = sessions.Select(s => Task.Run(async () =>
        {
            var principal = CreatePrincipal(s.Sub, s.Sid);
            var circuitServices = new ServiceCollection()
                .AddSingleton<AuthenticationStateProvider>(new StaticAuthStateProvider(principal))
                .AddSingleton<CircuitSessionNotifier>()
                .BuildServiceProvider();

            await using (circuitServices)
            {
                circuitAccessor.Services = circuitServices;
                try
                {
                    var client = httpClientFactory.CreateClient("pooled-backend");
                    using var response = await client.GetAsync(s.Path);
                    await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
                }
                finally
                {
                    circuitAccessor.Services = null;
                }
            }
        }));

        await Task.WhenAll(tasks);

        await Assert.That(capturedAuth["/u1-s1"]).IsEqualTo("tok-sid-u1-a");
        await Assert.That(capturedAuth["/u1-s2"]).IsEqualTo("tok-sid-u1-b");
        await Assert.That(capturedAuth["/u2-s1"]).IsEqualTo("tok-sid-u2-a");
    }

    [Test]
    public async Task Handler_PrerenderWithoutCircuit_ReadsHttpContextUser()
    {
        var timeProvider = TimeProvider.System;
        var store = new KeycloakServerSideTokenStore(timeProvider);
        store.TryStoreInitialSession("sid-prerender", CreateUserToken("tok-prerender", "rt-prerender", timeProvider.GetUtcNow().AddMinutes(5)));

        var httpContext = new DefaultHttpContext
        {
            User = CreatePrincipal("user-prerender", "sid-prerender")
        };
        var httpContextAccessor = new HttpContextAccessor { HttpContext = httpContext };
        var circuitAccessor = new BethuyaCircuitServicesAccessor(); // null -> prerender

        var tokenManager = Substitute.For<IUserTokenManager>();
        tokenManager.GetAccessTokenAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<UserTokenRequestParameters?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(TokenResult.Success(
                CreateUserToken("tok-prerender", "rt-prerender", timeProvider.GetUtcNow().AddMinutes(5)))));

        string? capturedToken = null;
        var handler = new KeycloakBackendAccessTokenHandler(tokenManager, store, circuitAccessor, httpContextAccessor, NullLogger<KeycloakBackendAccessTokenHandler>.Instance)
        {
            InnerHandler = new StubHandler(req =>
            {
                capturedToken = req.Headers.Authorization?.Parameter;
                return new HttpResponseMessage(HttpStatusCode.OK);
            })
        };

        using var invoker = new HttpMessageInvoker(handler);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://backend.local/api/test");
        using var response = await invoker.SendAsync(request, CancellationToken.None);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(capturedToken).IsEqualTo("tok-prerender");
    }

    [Test]
    public async Task TokenStore_IsolatesSameUserSessions_FailsClosedOnMissingSidAndPreventsResurrection()
    {
        var timeProvider = TimeProvider.System;
        var store = new KeycloakServerSideTokenStore(timeProvider);

        var sessionA = CreatePrincipal("same-sub", "sid-a");
        var sessionB = CreatePrincipal("same-sub", "sid-b");
        var missingSid = CreatePrincipal("same-sub", null);

        store.TryStoreInitialSession("sid-a", CreateUserToken("at-a", "rt-a", timeProvider.GetUtcNow().AddMinutes(5)));
        store.TryStoreInitialSession("sid-b", CreateUserToken("at-b", "rt-b", timeProvider.GetUtcNow().AddMinutes(5)));

        // Missing bethuya:sid must never fall back to sub.
        var missingToken = await store.GetTokenAsync(missingSid);
        await Assert.That(missingToken.Succeeded).IsFalse();

        // Invalidating session A leaves session B completely intact.
        store.InvalidateSession("sid-a");
        await Assert.That(store.IsSessionActive("sid-a")).IsFalse();
        await Assert.That(store.IsSessionActive("sid-b")).IsTrue();

        var tokenB = await store.GetTokenAsync(sessionB);
        await Assert.That(tokenB.Succeeded).IsTrue();
        await Assert.That(tokenB.Token!.TokenForSpecifiedParameters?.AccessToken.ToString()).IsEqualTo("at-b");

        // Racing StoreTokenAsync must not resurrect invalidated session A.
        await store.StoreTokenAsync(sessionA, CreateUserToken("at-a-resurrected", "rt-a-2", timeProvider.GetUtcNow().AddMinutes(5)));
        await Assert.That(store.IsSessionActive("sid-a")).IsFalse();
        await Assert.That((await store.GetTokenAsync(sessionA)).Succeeded).IsFalse();
    }

    [Test]
    public async Task Handler_RefreshFailure_FailsClosedInvalidatesSessionAndNotifiesCircuit()
    {
        var timeProvider = TimeProvider.System;
        var store = new KeycloakServerSideTokenStore(timeProvider);
        store.TryStoreInitialSession("sid-fail", CreateUserToken("at-expired", "rt-revoked", timeProvider.GetUtcNow().AddSeconds(-10)));

        var circuitAccessor = new BethuyaCircuitServicesAccessor();
        var notifier = new CircuitSessionNotifier();
        var notified = 0;
        notifier.SessionInvalidated += () =>
        {
            Interlocked.Increment(ref notified);
            return Task.CompletedTask;
        };

        var principal = CreatePrincipal("user-fail", "sid-fail");
        await using var circuitServices = new ServiceCollection()
            .AddSingleton<AuthenticationStateProvider>(new StaticAuthStateProvider(principal))
            .AddSingleton(notifier)
            .BuildServiceProvider();

        var tokenManager = Substitute.For<IUserTokenManager>();
        tokenManager.GetAccessTokenAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<UserTokenRequestParameters?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<TokenResult<UserToken>>(TokenResult.Failure("invalid_grant", "Refresh token revoked")));

        var innerCalled = 0;
        var handler = new KeycloakBackendAccessTokenHandler(tokenManager, store, circuitAccessor, Substitute.For<IHttpContextAccessor>(), NullLogger<KeycloakBackendAccessTokenHandler>.Instance)
        {
            InnerHandler = new StubHandler(_ =>
            {
                Interlocked.Increment(ref innerCalled);
                return new HttpResponseMessage(HttpStatusCode.OK);
            })
        };

        using var invoker = new HttpMessageInvoker(handler);
        circuitAccessor.Services = circuitServices;
        try
        {
            using var firstReq = new HttpRequestMessage(HttpMethod.Get, "https://backend.local/api/test");
            using var first = await invoker.SendAsync(firstReq, CancellationToken.None);
            await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
            await Assert.That(ReferenceEquals(first.RequestMessage, firstReq)).IsTrue();
            await Assert.That(innerCalled).IsEqualTo(0);
            await Assert.That(store.IsSessionActive("sid-fail")).IsFalse();
            await Assert.That(notified).IsEqualTo(1);

            // Subsequent call cannot reuse expired identity and does not even invoke tokenManager again.
            tokenManager.ClearReceivedCalls();
            using var secondReq = new HttpRequestMessage(HttpMethod.Get, "https://backend.local/api/test");
            using var second = await invoker.SendAsync(secondReq, CancellationToken.None);
            await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
            await Assert.That(innerCalled).IsEqualTo(0);
            await tokenManager.DidNotReceive().GetAccessTokenAsync(
                Arg.Any<ClaimsPrincipal>(),
                Arg.Any<UserTokenRequestParameters?>(),
                Arg.Any<CancellationToken>());
        }
        finally
        {
            circuitAccessor.Services = null;
        }
    }

    [Test]
    [Arguments("Production")]
    [Arguments("Staging")]
    public async Task AddBethuyaKeycloakWebTokenManagement_OutsideDevelopment_FailsClosed(string environment)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = environment
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:Provider"] = "Keycloak",
            ["Authentication:Keycloak:Authority"] = "https://keycloak.example.com/realms/bethuya",
            ["Authentication:Keycloak:ClientId"] = "bethuya-web",
            ["Authentication:Keycloak:Audience"] = "bethuya-api",
            ["Authentication:Keycloak:ClientSecret"] = "DummySecret"
        });

        await Assert.That(() => builder.AddBethuyaKeycloakWebTokenManagement())
            .Throws<InvalidOperationException>();
    }

    [Test]
    public async Task WebKeycloakConfig_DisablesSaveTokens_AndChainsExistingOnTokenValidated()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Development
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:Provider"] = "Keycloak",
            ["Authentication:Keycloak:Authority"] = "http://localhost:8081/realms/bethuya",
            ["Authentication:Keycloak:ClientId"] = "bethuya-web",
            ["Authentication:Keycloak:Audience"] = "bethuya-api",
            ["Authentication:Keycloak:ClientSecret"] = "DummySecret"
        });

        builder.AddBethuyaWebAuthentication();
        builder.AddBethuyaKeycloakWebTokenManagement();

        // Register a sentinel callback BEFORE building so we prove event chaining preserves prior handlers.
        var previousCallbackRan = false;
        builder.Services.Configure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, oidc =>
        {
            var prior = oidc.Events.OnTokenValidated;
            oidc.Events.OnTokenValidated = async ctx =>
            {
                if (prior is not null)
                {
                    await prior(ctx);
                }

                previousCallbackRan = true;
            };
        });

        await using var app = builder.Build();
        var oidcOptions = app.Services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
            .Get(OpenIdConnectDefaults.AuthenticationScheme);

        await Assert.That(oidcOptions.SaveTokens).IsFalse();
        await Assert.That(oidcOptions.Events.OnTokenValidated).IsNotNull();

        // Store is Singleton across scopes so cookie validation and circuits share exact state.
        var storeDirect = app.Services.GetRequiredService<KeycloakServerSideTokenStore>();
        var storeInterface = app.Services.GetRequiredService<IUserTokenStore>();
        await Assert.That(ReferenceEquals(storeDirect, storeInterface)).IsTrue();

        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "user-chain")], "Cookies", "name", "roles"));
        var properties = new AuthenticationProperties();
        var httpContext = new DefaultHttpContext { RequestServices = app.Services };
        var validatedContext = new TokenValidatedContext(
            httpContext,
            new AuthenticationScheme(OpenIdConnectDefaults.AuthenticationScheme, null, typeof(OpenIdConnectHandler)),
            oidcOptions,
            principal,
            properties)
        {
            TokenEndpointResponse = new OpenIdConnectMessage
            {
                AccessToken = "access-tok-chain",
                RefreshToken = "refresh-tok-chain",
                IdToken = "id-tok-chain",
                ExpiresIn = "300",
                Scope = "openid profile email"
            }
        };

        await oidcOptions.Events.OnTokenValidated(validatedContext);

        await Assert.That(previousCallbackRan).IsTrue();
        var sid = KeycloakSessionConstants.GetSessionId(principal);
        await Assert.That(sid).IsNotNull().And.IsNotEmpty();
        await Assert.That(storeDirect.IsSessionActive(sid)).IsTrue();

        var storedTokens = properties.GetTokens().ToArray();
        await Assert.That(storedTokens.Length).IsEqualTo(1);
        await Assert.That(storedTokens[0].Name).IsEqualTo("id_token");
        await Assert.That(storedTokens[0].Value).IsEqualTo("id-tok-chain");
    }

    [Test]
    public async Task Handler_AnonymousRequest_StripsSpoofedAuthorizationAndForwardsAnonymously()
    {
        var store = new KeycloakServerSideTokenStore(TimeProvider.System);
        var circuitAccessor = new BethuyaCircuitServicesAccessor();
        var tokenManager = Substitute.For<IUserTokenManager>();

        var forwarded = false;
        System.Net.Http.Headers.AuthenticationHeaderValue? forwardedAuth = null;
        var handler = new KeycloakBackendAccessTokenHandler(
            tokenManager,
            store,
            circuitAccessor,
            new HttpContextAccessor { HttpContext = new DefaultHttpContext() },
            NullLogger<KeycloakBackendAccessTokenHandler>.Instance)
        {
            InnerHandler = new StubHandler(req =>
            {
                forwarded = true;
                forwardedAuth = req.Headers.Authorization;
                return new HttpResponseMessage(HttpStatusCode.OK);
            })
        };

        using var invoker = new HttpMessageInvoker(handler);
        using var req = new HttpRequestMessage(HttpMethod.Get, "https://backend.local/api/events");
        req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "spoofed-anon-token");

        using var resp = await invoker.SendAsync(req, CancellationToken.None);

        await Assert.That(resp.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(forwarded).IsTrue();
        await Assert.That(forwardedAuth).IsNull();
        await tokenManager.DidNotReceive().GetAccessTokenAsync(
            Arg.Any<ClaimsPrincipal>(),
            Arg.Any<UserTokenRequestParameters?>(),
            Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Handler_SessionInvalidatedDuringTokenRetrieval_RejectsReturnedTokenWithoutForwarding()
    {
        var timeProvider = TimeProvider.System;
        var store = new KeycloakServerSideTokenStore(timeProvider);
        store.TryStoreInitialSession("sid-race", CreateUserToken("at-old", "rt-old", timeProvider.GetUtcNow().AddSeconds(10)));

        var notifier = new CircuitSessionNotifier();
        var notified = 0;
        notifier.SessionInvalidated += () =>
        {
            Interlocked.Increment(ref notified);
            return Task.CompletedTask;
        };

        var tokenManager = Substitute.For<IUserTokenManager>();
        tokenManager.GetAccessTokenAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<UserTokenRequestParameters?>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                // Simulate concurrent sign-out invalidating the session while refresh is in flight.
                store.InvalidateSession("sid-race");
                return Task.FromResult(TokenResult.Success(
                    CreateUserToken("at-raced", "rt-raced", timeProvider.GetUtcNow().AddMinutes(5))));
            });

        var circuitAccessor = new BethuyaCircuitServicesAccessor();
        await using var circuitServices = new ServiceCollection()
            .AddSingleton<AuthenticationStateProvider>(new StaticAuthStateProvider(CreatePrincipal("u-race", "sid-race")))
            .AddSingleton(notifier)
            .BuildServiceProvider();

        var forwarded = false;
        var handler = new KeycloakBackendAccessTokenHandler(tokenManager, store, circuitAccessor, Substitute.For<IHttpContextAccessor>(), NullLogger<KeycloakBackendAccessTokenHandler>.Instance)
        {
            InnerHandler = new StubHandler(_ =>
            {
                forwarded = true;
                return new HttpResponseMessage(HttpStatusCode.OK);
            })
        };

        using var invoker = new HttpMessageInvoker(handler);
        circuitAccessor.Services = circuitServices;
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "https://backend.local/api/test");
            using var resp = await invoker.SendAsync(req, CancellationToken.None);

            await Assert.That(resp.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
            await Assert.That(forwarded).IsFalse();
            await Assert.That(notified).IsEqualTo(1);
        }
        finally
        {
            circuitAccessor.Services = null;
        }
    }

    [Test]
    public async Task Handler_TransientRefreshFailure_PreservesSessionAndReturnsFailedDependency()
    {
        var timeProvider = TimeProvider.System;
        var store = new KeycloakServerSideTokenStore(timeProvider);
        store.TryStoreInitialSession("sid-transient", CreateUserToken("at-old", "rt-valid", timeProvider.GetUtcNow().AddSeconds(10)));

        var notifier = new CircuitSessionNotifier();
        var notified = 0;
        notifier.SessionInvalidated += () =>
        {
            Interlocked.Increment(ref notified);
            return Task.CompletedTask;
        };

        var tokenManager = Substitute.For<IUserTokenManager>();
        tokenManager.GetAccessTokenAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<UserTokenRequestParameters?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<TokenResult<UserToken>>(TokenResult.Failure("server_error", "HTTP 503")));

        var circuitAccessor = new BethuyaCircuitServicesAccessor();
        await using var circuitServices = new ServiceCollection()
            .AddSingleton<AuthenticationStateProvider>(new StaticAuthStateProvider(CreatePrincipal("u-t", "sid-transient")))
            .AddSingleton(notifier)
            .BuildServiceProvider();

        var innerCalled = 0;
        var handler = new KeycloakBackendAccessTokenHandler(tokenManager, store, circuitAccessor, Substitute.For<IHttpContextAccessor>(), NullLogger<KeycloakBackendAccessTokenHandler>.Instance)
        {
            InnerHandler = new StubHandler(_ =>
            {
                Interlocked.Increment(ref innerCalled);
                return new HttpResponseMessage(HttpStatusCode.OK);
            })
        };

        using var invoker = new HttpMessageInvoker(handler);
        circuitAccessor.Services = circuitServices;
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "https://backend.local/api/test");
            using var resp = await invoker.SendAsync(req, CancellationToken.None);

            await Assert.That(resp.StatusCode).IsEqualTo(HttpStatusCode.FailedDependency);
            await Assert.That(ReferenceEquals(resp.RequestMessage, req)).IsTrue();
            await Assert.That(innerCalled).IsEqualTo(0);
            await Assert.That(store.IsSessionActive("sid-transient")).IsTrue();
            await Assert.That(notified).IsEqualTo(0);
        }
        finally
        {
            circuitAccessor.Services = null;
        }
    }

    [Test]
    public async Task DuendeBuiltInConcurrencyControl_RotatesOnceUnderConcurrentExpiredCalls_AndSupportsSecondRotation()
    {
        var timeProvider = TimeProvider.System;
        var store = new KeycloakServerSideTokenStore(timeProvider);
        var principal = CreatePrincipal("user-rot", "sid-rot");
        store.TryStoreInitialSession("sid-rot", CreateUserToken("at-0", "rt-0", timeProvider.GetUtcNow().AddSeconds(-5)));

        var currentValidRefresh = "rt-0";
        var refreshCallCount = 0;

        var fakeEndpoint = Substitute.For<IOpenIdConnectUserTokenEndpoint>();
        fakeEndpoint.RefreshAccessTokenAsync(
                Arg.Any<UserRefreshToken>(),
                Arg.Any<UserTokenRequestParameters>(),
                Arg.Any<CancellationToken>())
            .Returns(async callInfo =>
            {
                var supplied = callInfo.ArgAt<UserRefreshToken>(0).RefreshToken.ToString();
                await Task.Delay(75);
                var count = Interlocked.Increment(ref refreshCallCount);

                // Simulate Keycloak revokeRefreshToken=true, refreshTokenMaxReuse=0.
                if (!string.Equals(supplied, Volatile.Read(ref currentValidRefresh), StringComparison.Ordinal))
                {
                    return TokenResult.Failure("invalid_grant", "Refresh token reused");
                }

                var nextRt = $"rt-{count}";
                Volatile.Write(ref currentValidRefresh, nextRt);
                return TokenResult.Success(CreateUserToken($"at-{count}", nextRt, timeProvider.GetUtcNow().AddMinutes(5)));
            });

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(timeProvider);
        services.AddSingleton(store);
        services.AddOpenIdConnectAccessTokenManagement(opts =>
        {
            opts.ChallengeScheme = Scheme.Parse(OpenIdConnectDefaults.AuthenticationScheme);
            opts.RefreshBeforeExpiration = TimeSpan.FromSeconds(10);
        });
        services.Replace(ServiceDescriptor.Singleton<IUserTokenStore>(store));
        services.Replace(ServiceDescriptor.Singleton(fakeEndpoint));

        await using var sp = services.BuildServiceProvider();
        var manager = sp.GetRequiredService<IUserTokenManager>();

        // Rotation 1: 5 concurrent calls across expiry must trigger exactly 1 refresh.
        var results1 = await Task.WhenAll(Enumerable.Range(0, 5)
            .Select(_ => manager.GetAccessTokenAsync(principal)));

        await Assert.That(results1.All(r => r.Succeeded)).IsTrue();
        await Assert.That(results1.Select(r => r.Token!.AccessToken.ToString()).Distinct().Single()).IsEqualTo("at-1");
        await Assert.That(refreshCallCount).IsEqualTo(1);
        await Assert.That(store.GetMetadata("sid-rot")!.RotationCount).IsEqualTo(1);

        // Expire token 1 and perform Rotation 2.
        await store.StoreTokenAsync(principal, CreateUserToken("at-1", "rt-1", timeProvider.GetUtcNow().AddSeconds(-5)));
        var results2 = await Task.WhenAll(Enumerable.Range(0, 3)
            .Select(_ => manager.GetAccessTokenAsync(principal)));

        await Assert.That(results2.All(r => r.Succeeded)).IsTrue();
        await Assert.That(results2.Select(r => r.Token!.AccessToken.ToString()).Distinct().Single()).IsEqualTo("at-2");
        await Assert.That(refreshCallCount).IsEqualTo(2);
    }

    [Test]
    public async Task ServiceDefaults_HasZeroDuendeDependency()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Bethuya.slnx")))
        {
            dir = dir.Parent;
        }

        var csprojPath = Path.Combine(dir!.FullName, "ServiceDefaults", "ServiceDefaults.csproj");
        var content = await File.ReadAllTextAsync(csprojPath);
        await Assert.That(content.Contains("Duende", StringComparison.OrdinalIgnoreCase)).IsFalse();
    }

    [Test]
    [Arguments("https://evil.example/cb", false)]
    [Arguments("http://evil.example/cb", false)]
    [Arguments("//evil.example/cb", false)]
    [Arguments("/\\evil.example/cb", false)]
    [Arguments("/passport\\next", false)]
    [Arguments("/passport\r\nSet-Cookie: x=1", false)]
    [Arguments("/pass\0port", false)]
    [Arguments("/pass\tport", false)]
    [Arguments("/authentication", false)]
    [Arguments("/authentication/", false)]
    [Arguments("/authentication/login", false)]
    [Arguments("/AUTHENTICATION/logout", false)]
    [Arguments("/authentication/session-expired?returnUrl=/", false)]
    [Arguments("", false)]
    [Arguments("   ", false)]
    [Arguments("passport", false)]
    [Arguments("/", true)]
    [Arguments("/passport", true)]
    [Arguments("/community/passports?search=dev", true)]
    [Arguments("/events/authentication-guide", true)]
    public async Task IsSafeLocalUrl_RejectsUnsafeAndAuthenticationPaths_AndAcceptsValidLocalUrls(
        string url,
        bool expected)
    {
        await Assert.That(KeycloakWebAuthExtensions.IsSafeLocalUrl(url)).IsEqualTo(expected);
    }

    [Test]
    public async Task SessionExpiredEndpoint_HealthySession_RedirectsWithoutSignOutOrRevocation()
    {
        var timeProvider = TimeProvider.System;
        var store = new KeycloakServerSideTokenStore(timeProvider);
        store.TryStoreInitialSession("sid-healthy", CreateUserToken("at-h", "rt-h", timeProvider.GetUtcNow().AddMinutes(5)));

        var authService = Substitute.For<IAuthenticationService>();
        var tokenManager = Substitute.For<IUserTokenManager>();

        var context = CreateEndpointHttpContext(store, authService, tokenManager, CreatePrincipal("user-h", "sid-healthy"));

        await KeycloakWebAuthExtensions.HandleSessionExpiredAsync(context, "/passport");

        await Assert.That(context.Response.StatusCode).IsEqualTo(StatusCodes.Status302Found);
        await Assert.That(context.Response.Headers.Location.ToString()).IsEqualTo("/passport");
        await Assert.That(store.IsSessionActive("sid-healthy")).IsTrue();
        await authService.DidNotReceive().SignOutAsync(Arg.Any<HttpContext>(), Arg.Any<string?>(), Arg.Any<AuthenticationProperties?>());
        await authService.DidNotReceive().ChallengeAsync(Arg.Any<HttpContext>(), Arg.Any<string?>(), Arg.Any<AuthenticationProperties?>());
        await tokenManager.DidNotReceive().RevokeRefreshTokenAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<UserTokenRequestParameters?>(), Arg.Any<CancellationToken>());
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task SessionExpiredEndpoint_InvalidatedOrAbsentSession_SignsOutCookieAndChallenges(bool hasInvalidatedPrincipal)
    {
        var store = new KeycloakServerSideTokenStore(TimeProvider.System);
        var authService = Substitute.For<IAuthenticationService>();
        var tokenManager = Substitute.For<IUserTokenManager>();

        ClaimsPrincipal user;
        if (hasInvalidatedPrincipal)
        {
            store.InvalidateSession("sid-dead");
            user = CreatePrincipal("user-d", "sid-dead");
        }
        else
        {
            user = new ClaimsPrincipal(new ClaimsIdentity());
        }

        var context = CreateEndpointHttpContext(store, authService, tokenManager, user);

        await KeycloakWebAuthExtensions.HandleSessionExpiredAsync(context, "/authentication/logout");

        await authService.Received(1).SignOutAsync(context, CookieAuthenticationDefaults.AuthenticationScheme, null);
        await authService.Received(1).ChallengeAsync(
            context,
            OpenIdConnectDefaults.AuthenticationScheme,
            Arg.Is<AuthenticationProperties>(p => p.RedirectUri == "/"));
    }

    [Test]
    public async Task Handler_StripsCallerSuppliedAuthorizationHeader_AndReplacesOrRejects()
    {
        var timeProvider = TimeProvider.System;
        var store = new KeycloakServerSideTokenStore(timeProvider);
        store.TryStoreInitialSession("sid-auth", CreateUserToken("managed-tok", "rt-auth", timeProvider.GetUtcNow().AddMinutes(5)));

        var circuitAccessor = new BethuyaCircuitServicesAccessor();
        var tokenManager = Substitute.For<IUserTokenManager>();
        tokenManager.GetAccessTokenAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<UserTokenRequestParameters?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(TokenResult.Success(CreateUserToken("managed-tok", "rt-auth", timeProvider.GetUtcNow().AddMinutes(5)))));

        string? forwardedToken = null;
        var forwardedCount = 0;
        var handler = new KeycloakBackendAccessTokenHandler(tokenManager, store, circuitAccessor, Substitute.For<IHttpContextAccessor>(), NullLogger<KeycloakBackendAccessTokenHandler>.Instance)
        {
            InnerHandler = new StubHandler(req =>
            {
                Interlocked.Increment(ref forwardedCount);
                forwardedToken = req.Headers.Authorization?.Parameter;
                return new HttpResponseMessage(HttpStatusCode.OK);
            })
        };

        using var invoker = new HttpMessageInvoker(handler);

        // Active session: spoofed header MUST be replaced with managed token.
        await using (var validCircuit = new ServiceCollection()
            .AddSingleton<AuthenticationStateProvider>(new StaticAuthStateProvider(CreatePrincipal("u1", "sid-auth")))
            .BuildServiceProvider())
        {
            circuitAccessor.Services = validCircuit;
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, "https://backend.local/api/test");
                req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "spoofed-token");
                using var resp = await invoker.SendAsync(req, CancellationToken.None);
                await Assert.That(resp.StatusCode).IsEqualTo(HttpStatusCode.OK);
                await Assert.That(forwardedToken).IsEqualTo("managed-tok");
                await Assert.That(forwardedCount).IsEqualTo(1);
            }
            finally
            {
                circuitAccessor.Services = null;
            }
        }

        // Invalid session: spoofed header MUST be stripped and request rejected with 401 without forwarding.
        store.InvalidateSession("sid-auth");
        await using (var invalidCircuit = new ServiceCollection()
            .AddSingleton<AuthenticationStateProvider>(new StaticAuthStateProvider(CreatePrincipal("u1", "sid-auth")))
            .BuildServiceProvider())
        {
            circuitAccessor.Services = invalidCircuit;
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, "https://backend.local/api/test");
                req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "spoofed-token");
                using var resp = await invoker.SendAsync(req, CancellationToken.None);
                await Assert.That(resp.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
                await Assert.That(forwardedCount).IsEqualTo(1);
            }
            finally
            {
                circuitAccessor.Services = null;
            }
        }
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Handler_CancellationDuringTokenRetrieval_PropagatesWithoutInvalidatingSession(bool throwsCanceled)
    {
        var timeProvider = TimeProvider.System;
        var store = new KeycloakServerSideTokenStore(timeProvider);
        store.TryStoreInitialSession("sid-cancel", CreateUserToken("at-c", "rt-c", timeProvider.GetUtcNow().AddSeconds(-5)));

        using var cts = new CancellationTokenSource();

        var notifier = new CircuitSessionNotifier();
        var notified = 0;
        notifier.SessionInvalidated += () =>
        {
            Interlocked.Increment(ref notified);
            return Task.CompletedTask;
        };

        var tokenManager = Substitute.For<IUserTokenManager>();
        tokenManager.GetAccessTokenAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<UserTokenRequestParameters?>(), Arg.Any<CancellationToken>())
            .Returns(async _ =>
            {
                await cts.CancelAsync();
                if (throwsCanceled)
                {
                    throw new OperationCanceledException(cts.Token);
                }

                return (TokenResult<UserToken>)TokenResult.Failure("canceled", "Request canceled");
            });

        var circuitAccessor = new BethuyaCircuitServicesAccessor();
        await using var circuitServices = new ServiceCollection()
            .AddSingleton<AuthenticationStateProvider>(new StaticAuthStateProvider(CreatePrincipal("u-c", "sid-cancel")))
            .AddSingleton(notifier)
            .BuildServiceProvider();

        var handler = new KeycloakBackendAccessTokenHandler(tokenManager, store, circuitAccessor, Substitute.For<IHttpContextAccessor>(), NullLogger<KeycloakBackendAccessTokenHandler>.Instance)
        {
            InnerHandler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK))
        };

        using var invoker = new HttpMessageInvoker(handler);
        circuitAccessor.Services = circuitServices;
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "https://backend.local/api/test");
            await Assert.That(async () =>
                    await invoker.SendAsync(req, cts.Token))
                .Throws<OperationCanceledException>();

            await Assert.That(store.IsSessionActive("sid-cancel")).IsTrue();
            await Assert.That(notified).IsEqualTo(0);
        }
        finally
        {
            circuitAccessor.Services = null;
        }
    }

    [Test]
    [Arguments("HttpRequestException")]
    [Arguments("TimeoutRejectedException")]
    [Arguments("BrokenCircuitException")]
    [Arguments("OperationCanceledException")]
    public async Task Handler_TransientTokenEndpointException_Returns424KeepsSessionAndLogsTypeOnly(string exceptionKind)
    {
        var timeProvider = TimeProvider.System;
        var store = new KeycloakServerSideTokenStore(timeProvider);
        store.TryStoreInitialSession("sid-outage", CreateUserToken("at-old", "rt-valid", timeProvider.GetUtcNow().AddSeconds(-5)));

        var notifier = new CircuitSessionNotifier();
        var notified = 0;
        notifier.SessionInvalidated += () =>
        {
            Interlocked.Increment(ref notified);
            return Task.CompletedTask;
        };

        const string secretDetail = "secret-endpoint-detail-do-not-log";
        Exception toThrow = exceptionKind switch
        {
            "HttpRequestException" => new HttpRequestException(secretDetail),
            "TimeoutRejectedException" => new TimeoutRejectedException(secretDetail),
            "BrokenCircuitException" => new BrokenCircuitException(secretDetail),
            "OperationCanceledException" => new OperationCanceledException(secretDetail),
            _ => throw new ArgumentOutOfRangeException(nameof(exceptionKind))
        };

        var tokenManager = Substitute.For<IUserTokenManager>();
        tokenManager.GetAccessTokenAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<UserTokenRequestParameters?>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<TokenResult<UserToken>>(toThrow));

        var loggerProvider = new CapturingLoggerProvider();
        using var loggerFactory = LoggerFactory.Create(b => b.AddProvider(loggerProvider));
        var logger = loggerFactory.CreateLogger<KeycloakBackendAccessTokenHandler>();

        var circuitAccessor = new BethuyaCircuitServicesAccessor();
        await using var circuitServices = new ServiceCollection()
            .AddSingleton<AuthenticationStateProvider>(new StaticAuthStateProvider(CreatePrincipal("user-outage", "sid-outage")))
            .AddSingleton(notifier)
            .BuildServiceProvider();

        var innerCalled = 0;
        var handler = new KeycloakBackendAccessTokenHandler(
            tokenManager,
            store,
            circuitAccessor,
            Substitute.For<IHttpContextAccessor>(),
            logger)
        {
            InnerHandler = new StubHandler(_ =>
            {
                Interlocked.Increment(ref innerCalled);
                return new HttpResponseMessage(HttpStatusCode.OK);
            })
        };

        using var invoker = new HttpMessageInvoker(handler);
        circuitAccessor.Services = circuitServices;
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, "https://backend.local/api/test");
            using var resp = await invoker.SendAsync(req, CancellationToken.None);

            await Assert.That(resp.StatusCode).IsEqualTo(HttpStatusCode.FailedDependency);
            await Assert.That(ReferenceEquals(resp.RequestMessage, req)).IsTrue();
            await Assert.That(innerCalled).IsEqualTo(0);
            await Assert.That(store.IsSessionActive("sid-outage")).IsTrue();
            await Assert.That(notified).IsEqualTo(0);
            await Assert.That(loggerProvider.Entries.Count).IsEqualTo(1);
            await Assert.That(loggerProvider.Entries[0].Level).IsEqualTo(LogLevel.Warning);
            await Assert.That(loggerProvider.Entries[0].Message).Contains(exceptionKind);
            await Assert.That(loggerProvider.Entries[0].Message).DoesNotContain(secretDetail);
            await Assert.That(loggerProvider.Entries[0].Message).DoesNotContain("user-outage");
            await Assert.That(loggerProvider.Entries[0].Message).DoesNotContain("sid-outage");
        }
        finally
        {
            circuitAccessor.Services = null;
        }
    }

    public interface ITestProbeApi
    {
        [Get("/api/probe")]
        Task<string> ProbeAsync(CancellationToken ct = default);
    }

    [Test]
    public async Task RefitWithStandardResilience_HangingTokenManager_ReturnsSingleApiException424WellUnder30s()
    {
        var timeProvider = TimeProvider.System;
        var store = new KeycloakServerSideTokenStore(timeProvider);
        store.TryStoreInitialSession("sid-hang", CreateUserToken("at-old", "rt-valid", timeProvider.GetUtcNow().AddSeconds(-5)));

        var calls = 0;
        var tokenManager = Substitute.For<IUserTokenManager>();
        tokenManager.GetAccessTokenAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<UserTokenRequestParameters?>(), Arg.Any<CancellationToken>())
            .Returns(async callInfo =>
            {
                Interlocked.Increment(ref calls);
                await Task.Delay(TimeSpan.FromSeconds(40), callInfo.ArgAt<CancellationToken>(2));
                return TokenResult.Success(CreateUserToken("at-never", "rt-never", timeProvider.GetUtcNow().AddMinutes(5)));
            });

        var circuitAccessor = new BethuyaCircuitServicesAccessor();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(store);
        services.AddSingleton(circuitAccessor);
        services.AddSingleton(Substitute.For<IHttpContextAccessor>());
        services.AddSingleton(tokenManager);
        services.AddTransient<KeycloakBackendAccessTokenHandler>();

        var refitBuilder = services.AddRefitClient<ITestProbeApi>()
            .ConfigureHttpClient(c => c.BaseAddress = new Uri("https://backend.local"));
        // Match ServiceDefaults order: StandardResilienceHandler sits OUTER to KeycloakBackendAccessTokenHandler.
        refitBuilder.AddStandardResilienceHandler();
        refitBuilder
            .AddHttpMessageHandler<KeycloakBackendAccessTokenHandler>()
            .ConfigurePrimaryHttpMessageHandler(() => new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)));

        await using var sp = services.BuildServiceProvider();
        await using var circuitServices = new ServiceCollection()
            .AddSingleton<AuthenticationStateProvider>(new StaticAuthStateProvider(CreatePrincipal("user-hang", "sid-hang")))
            .AddSingleton<CircuitSessionNotifier>()
            .BuildServiceProvider();

        var api = sp.GetRequiredService<ITestProbeApi>();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        circuitAccessor.Services = circuitServices;
        ApiException? caught = null;
        try
        {
            try
            {
                await api.ProbeAsync();
            }
            catch (ApiException ex)
            {
                caught = ex;
            }
        }
        finally
        {
            circuitAccessor.Services = null;
        }

        sw.Stop();
        await Assert.That(caught).IsNotNull();
        await Assert.That(caught!.StatusCode).IsEqualTo(HttpStatusCode.FailedDependency);
        await Assert.That(calls).IsEqualTo(1);
        await Assert.That(sw.Elapsed).IsLessThan(TimeSpan.FromSeconds(15));
        await Assert.That(store.IsSessionActive("sid-hang")).IsTrue();
    }

    [Test]
    public async Task RefitWithStandardResilience_TerminalRefreshFailure_ReturnsApiException401()
    {
        var timeProvider = TimeProvider.System;
        var store = new KeycloakServerSideTokenStore(timeProvider);
        store.TryStoreInitialSession("sid-term", CreateUserToken("at-old", "rt-revoked", timeProvider.GetUtcNow().AddSeconds(-5)));

        var calls = 0;
        var tokenManager = Substitute.For<IUserTokenManager>();
        tokenManager.GetAccessTokenAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<UserTokenRequestParameters?>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                Interlocked.Increment(ref calls);
                return Task.FromResult<TokenResult<UserToken>>(TokenResult.Failure("invalid_grant", "Session not active"));
            });

        var circuitAccessor = new BethuyaCircuitServicesAccessor();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(store);
        services.AddSingleton(circuitAccessor);
        services.AddSingleton(Substitute.For<IHttpContextAccessor>());
        services.AddSingleton(tokenManager);
        services.AddTransient<KeycloakBackendAccessTokenHandler>();

        var refitBuilder = services.AddRefitClient<ITestProbeApi>()
            .ConfigureHttpClient(c => c.BaseAddress = new Uri("https://backend.local"));
        // Match ServiceDefaults order: StandardResilienceHandler sits OUTER to KeycloakBackendAccessTokenHandler.
        refitBuilder.AddStandardResilienceHandler();
        refitBuilder
            .AddHttpMessageHandler<KeycloakBackendAccessTokenHandler>()
            .ConfigurePrimaryHttpMessageHandler(() => new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)));

        await using var sp = services.BuildServiceProvider();
        await using var circuitServices = new ServiceCollection()
            .AddSingleton<AuthenticationStateProvider>(new StaticAuthStateProvider(CreatePrincipal("user-term", "sid-term")))
            .AddSingleton<CircuitSessionNotifier>()
            .BuildServiceProvider();

        var api = sp.GetRequiredService<ITestProbeApi>();
        circuitAccessor.Services = circuitServices;
        ApiException? caught = null;
        try
        {
            try
            {
                await api.ProbeAsync();
            }
            catch (ApiException ex)
            {
                caught = ex;
            }
        }
        finally
        {
            circuitAccessor.Services = null;
        }

        await Assert.That(caught).IsNotNull();
        await Assert.That(caught!.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(calls).IsEqualTo(1);
        await Assert.That(store.IsSessionActive("sid-term")).IsFalse();
    }

    [Test]
    public async Task KeycloakSessionMonitor_HandlesDisposalDuringInvalidationWithoutThrowing()
    {
        var notifier = new CircuitSessionNotifier();
        await using var ctx = new BunitContext();
        ctx.Services.AddSingleton(notifier);

        var cut = ctx.Render<KeycloakSessionMonitor>();
        cut.Instance.Dispose();

        // Must not throw after disposal.
        await notifier.NotifySessionInvalidatedAsync();
        await cut.Instance.HandleSessionInvalidatedAsync();
    }

    [Test]
    public async Task RevokeAndClearCurrentSession_LogsPrivacySafeWarningOnFailure_AndStillInvalidatesLocally()
    {
        var timeProvider = TimeProvider.System;
        var store = new KeycloakServerSideTokenStore(timeProvider);
        store.TryStoreInitialSession("sid-revoke-fail", CreateUserToken("secret-access-tok", "secret-refresh-tok", timeProvider.GetUtcNow().AddMinutes(5)));

        var tokenManager = Substitute.For<IUserTokenManager>();
        tokenManager.RevokeRefreshTokenAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<UserTokenRequestParameters?>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException(new HttpRequestException("https://kc.local?token=super-secret-value", null, HttpStatusCode.BadGateway)));

        var loggerProvider = new CapturingLoggerProvider();
        using var loggerFactory = LoggerFactory.Create(b => b.AddProvider(loggerProvider));

        var sp = new ServiceCollection()
            .AddSingleton(store)
            .AddSingleton(tokenManager)
            .AddSingleton<ILoggerFactory>(loggerFactory)
            .BuildServiceProvider();

        await using (sp)
        {
            var httpContext = new DefaultHttpContext
            {
                RequestServices = sp,
                User = CreatePrincipal("sub-sensitive-123", "sid-revoke-fail")
            };

            // Invoke through the Cookie OnSigningOut hook registered by AddBethuyaKeycloakWebTokenManagement.
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = Environments.Development });
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:Provider"] = "Keycloak",
                ["Authentication:Keycloak:Authority"] = "http://localhost:8081/realms/bethuya",
                ["Authentication:Keycloak:ClientId"] = "bethuya-web",
                ["Authentication:Keycloak:Audience"] = "bethuya-api",
                ["Authentication:Keycloak:ClientSecret"] = "DummySecret"
            });
            builder.AddBethuyaWebAuthentication();
            builder.AddBethuyaKeycloakWebTokenManagement();
            await using var app = builder.Build();
            var cookieOpts = app.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
                .Get(CookieAuthenticationDefaults.AuthenticationScheme);

            var signingOutContext = new CookieSigningOutContext(
                httpContext,
                new AuthenticationScheme(CookieAuthenticationDefaults.AuthenticationScheme, null, typeof(CookieAuthenticationHandler)),
                cookieOpts,
                new AuthenticationProperties(),
                new CookieOptions());

            await cookieOpts.Events.OnSigningOut(signingOutContext);

            await Assert.That(store.IsSessionActive("sid-revoke-fail")).IsFalse();
            await Assert.That(loggerProvider.Entries.Count).IsEqualTo(1);
            var message = loggerProvider.Entries[0].Message;
            await Assert.That(message).Contains("HttpRequestException:502");
            await Assert.That(message).DoesNotContain("super-secret-value");
            await Assert.That(message).DoesNotContain("secret-access-tok");
            await Assert.That(message).DoesNotContain("secret-refresh-tok");
            await Assert.That(message).DoesNotContain("sub-sensitive-123");
            await Assert.That(message).DoesNotContain("sid-revoke-fail");
        }
    }

    private static DefaultHttpContext CreateEndpointHttpContext(
        KeycloakServerSideTokenStore store,
        IAuthenticationService authService,
        IUserTokenManager tokenManager,
        ClaimsPrincipal user)
    {
        var sp = new ServiceCollection()
            .AddLogging()
            .AddSingleton(store)
            .AddSingleton(authService)
            .AddSingleton(tokenManager)
            .BuildServiceProvider();

        return new DefaultHttpContext
        {
            RequestServices = sp,
            User = user
        };
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(Entries);

        public void Dispose() { }

        private sealed class CapturingLogger(List<(LogLevel, string)> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
                => entries.Add((logLevel, formatter(state, exception)));
        }
    }

    private static ClaimsPrincipal CreatePrincipal(string sub, string? sessionId)
    {
        var claims = new List<Claim> { new("sub", sub) };
        if (sessionId is not null)
        {
            claims.Add(new Claim(KeycloakSessionConstants.SessionIdClaimType, sessionId));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Cookies", "name", "roles"));
    }

    private static UserToken CreateUserToken(string accessToken, string refreshToken, DateTimeOffset expiration)
        => new()
        {
            AccessToken = AccessToken.Parse(accessToken),
            AccessTokenType = AccessTokenType.Parse("Bearer"),
            RefreshToken = RefreshToken.Parse(refreshToken),
            Expiration = expiration,
            ClientId = ClientId.Parse("bethuya-web"),
            Scope = Scope.ParseOrDefault("openid profile email")
        };

    private sealed class StaticAuthStateProvider(ClaimsPrincipal user) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync()
            => Task.FromResult(new AuthenticationState(user));
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }
}
