using AgentSmith.Contracts.Models.Configuration;

namespace AgentSmith.Contracts.Services;

/// <summary>
/// p0391a: the live list of what is wrong with this installation. Startup dependencies
/// and configuration rules record into it instead of throwing; the findings endpoint and
/// the dashboard read it. <see cref="Clear"/> lets a subsystem re-probe and publish a
/// current picture, so a fault that heals stops being reported.
/// </summary>
public interface IStartupFindings
{
    void Record(StartupFinding finding);

    void Clear(string subsystem);

    IReadOnlyList<StartupFinding> All { get; }

    /// <summary>
    /// 2026-12-02-b4ac: raised after a record or a clear changed what <see cref="All"/> answers — a new or
    /// reworded finding, or a clear that removed one. A finding recorded again unchanged raises nothing.
    /// A handler can run under the recorder's own lock, so it returns at once and records nothing itself.
    /// </summary>
    event Action? Changed;
}
