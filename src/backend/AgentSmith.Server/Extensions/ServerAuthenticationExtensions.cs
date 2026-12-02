using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Server.Contracts;
using AgentSmith.Server.Security;
using AgentSmith.Server.Services.Hosting;
using AgentSmith.Server.Services.Startup;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace AgentSmith.Server.Extensions;

/// <summary>
/// p0503b: the whole authentication pipeline, and the only place it is decided.
/// <para>
/// Registration hangs off the AUTHORITY: with none configured nothing here runs and the
/// server behaves exactly as it did before this spec. Refusal hangs off the ENFORCE
/// switch instead, through the fallback policy — with an authority configured and the
/// switch off, a presented token is still validated but no route is refused, which is
/// what keeps an installation reachable while its operator prepares an authority.
/// </para>
/// <para>
/// A fallback policy rather than a per-route convention, because there is nowhere to hang
/// a convention: this server maps its routes through fifteen independent extensions and
/// uses no route groups. The fallback reaches every one of them, and the twelve routes
/// p0503a declared anonymous are exempt because the authorization middleware skips any
/// endpoint carrying <c>IAllowAnonymous</c>.
/// </para>
/// </summary>
internal static class ServerAuthenticationExtensions
{
    internal static IServiceCollection AddServerAuthentication(
        this IServiceCollection services, TokenAuthorityConfig? auth)
    {
        if (auth is not { IsUsable: true }) return services;

        // 2026-11-29-6a82: the default is a policy scheme forwarding by the presented token's prefix — a personal
        // access token to its handler, anything else to JwtBearer exactly as before — and every challenge to JwtBearer.
        services.AddAuthentication(BearerSchemes.Policy)
            .AddPolicyScheme(BearerSchemes.Policy, null, BearerSchemes.Select)
            .AddJwtBearer(new JwtBearerSetup(auth).Apply)
            .AddScheme<AuthenticationSchemeOptions, PersonalTokenHandler>(PersonalTokenClaims.Scheme, null);
        services.AddSingleton<PersonalTokenPrincipal>();
        services.AddAuthorization(o =>
        {
            if (auth.Enforce) o.FallbackPolicy = EveryPermissionPolicy();
        });
        services.AddSingleton<IAuthorizationHandler, PermissionRequirementHandler>();
        services.AddSingleton<IAuthorizationMiddlewareResultHandler, PermissionAuthorizationResultHandler>();
        return services.AddAuthorityProbe(auth);
    }

    // p0503e: THIS auth block reaches the probe rather than a resolved one, because the registered
    // TokenAuthorityConfig is read lazily from the environment — a probe built later can measure a
    // different authority than the handler validates against.
    // 2026-09-23-e7f0: through a key, so nothing is matched to a parameter by its runtime type; it is the
    // same INSTANCE the JwtBearer setup holds. The usability guard above left no null to coalesce.
    // 2026-12-02-b4ac: the token handler's backchannel tells the probe when the authority answered it.
    private static IServiceCollection AddAuthorityProbe(this IServiceCollection services, TokenAuthorityConfig auth)
    {
        services.AddKeyedSingleton<TokenAuthorityConfig>(
            AuthorityReachabilityProbe.ComposedAuthorityKey, auth);
        services.AddSingleton<IAuthorityReachability, AuthorityReachabilityProbe>();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IAuthorityReachability>((options, reachability) => options.BackchannelHttpHandler =
                new AuthorityAnswerObserver(reachability, auth.Authority!) { InnerHandler = new HttpClientHandler() });
        services.AddSingleton<AuthorityAwareChallenge>();
        services.AddWorker<AuthorityProbeHostedService>();
        return services;
    }

    /// <summary>
    /// Called explicitly and AFTER the map calls, because the automatic placement is wrong
    /// here: WebApplication inserts both straight after its own UseRouting, ahead of every
    /// user-registered middleware — and UseCors is registered from inside MapDashboardApi.
    /// A cross-origin preflight to a permissioned route would then be refused with 401 and
    /// no CORS headers, which is exactly how the dashboard reaches the server.
    /// </summary>
    internal static WebApplication UseServerAuthentication(
        this WebApplication app, TokenAuthorityConfig? auth)
    {
        if (auth is not { IsUsable: true }) return app;
        app.UseAuthentication();
        app.UseAuthorization();
        // 2026-10-15-4a4db: after authorization, where the endpoint is known; never on a non-enforcing one.
        if (auth.Enforce) app.UseMiddleware<ProjectScopeMiddleware>();
        return app;
    }

    // One requirement per catalogued permission, so a refusal can name the ones that were
    // missing rather than the policy that failed.
    private static AuthorizationPolicy EveryPermissionPolicy() =>
        Permissions.All
            .Aggregate(
                new AuthorizationPolicyBuilder(BearerSchemes.Policy)
                    .RequireAuthenticatedUser(),
                (builder, permission) => builder.AddRequirements(new PermissionRequirement(permission)))
            .Build();
}
