namespace AgentSmith.Contracts.Models.Configuration;

/// <summary>
/// p0391a: how much of the installation a <see cref="StartupFinding"/> takes out.
/// Blocking = the unit the finding names does not run; Advisory = it runs, but the
/// operator should know. Neither severity ever stops the process.
/// 2026-11-30-a950: Info = it runs as configured and nothing is wrong; the finding names a choice the operator may
/// want to make (a project with no machine identity acts with each connection's own token). A reader shows it quietly.
/// </summary>
public enum StartupFindingSeverity
{
    Advisory,
    Blocking,
    Info,
}
