using System.Security.Claims;
using AgentSmith.Server.Security;

namespace AgentSmith.Server.Services.Pocs.Transfer;

/// <summary>
/// 2026-12-01-bfd2a: who may hand a PoC over and where — pocs.admin (global-only, <see cref="PocActAccess.IsAdmin"/>),
/// and in the target project dialog.write, the permission a conversation there is started with. Everyone when nothing is
/// enforced. Whether the conversation's turns may start runs is <see cref="DialogMessageScope.MayStartRuns"/>, as for a
/// message the admin typed.
/// </summary>
internal sealed class PocTransferAccess(ProjectAccess access, PocActAccess pocs, DialogMessageScope dialogs)
{
    private static readonly string[] DialogWrite = [Permissions.DialogWrite];

    /// <summary>What a caller without pocs.admin is told.</summary>
    public const string NotAdmin = "Only a PoC admin (pocs.admin) hands a PoC over to a project.";

    public bool IsAdmin(ClaimsPrincipal user) => pocs.IsAdmin(user);

    public bool MayStartIn(ClaimsPrincipal user, string project) => !access.Enforcing || access.HoldsIn(user, DialogWrite, project);

    public bool MayStartRuns(ClaimsPrincipal user, string project) => dialogs.MayStartRuns(user, [project]);
}
