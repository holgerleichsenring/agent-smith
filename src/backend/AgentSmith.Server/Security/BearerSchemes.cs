using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;

namespace AgentSmith.Server.Security;

/// <summary>
/// 2026-11-29-6a82: the default scheme — a policy scheme that sends a request to the personal token handler when its
/// bearer starts with <see cref="PersonalTokenText.Prefix"/> and to JwtBearer otherwise. The fallback policy names it,
/// so the REST API, the hub and the MCP endpoints accept either through one pipeline. Every challenge is JwtBearer's,
/// so a 401 is the one challenge whichever token was refused.
/// </summary>
internal static class BearerSchemes
{
    internal const string Policy = "BearerOrPersonalToken";

    internal static void Select(PolicySchemeOptions options)
    {
        options.ForwardDefaultSelector = context =>
            PresentedCredential.Read(context)?.IsPersonal == true
                ? PersonalTokenClaims.Scheme
                : JwtBearerDefaults.AuthenticationScheme;
        options.ForwardChallenge = JwtBearerDefaults.AuthenticationScheme;
    }
}
