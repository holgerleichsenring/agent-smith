namespace AgentSmith.Server.Models.Admin;

/// <summary>2026-11-29-c7c2d: the capacity queue head first, the model places held and the runs waiting for one.</summary>
public sealed record AdminQueueView(
    IReadOnlyList<AdminQueueEntryView> Entries, IReadOnlyList<AdminModelPlaceView> ModelPlaces,
    IReadOnlyList<AdminModelWaitView> ModelWaits);
