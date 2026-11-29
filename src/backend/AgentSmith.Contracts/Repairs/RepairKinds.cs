namespace AgentSmith.Contracts.Repairs;

/// <summary>2026-11-29-c7c2f: the interventions an admin repair run makes, one route segment each.</summary>
public static class RepairKinds
{
    public const string QueueDrop = "queue-drop";
    public const string QueueRequeue = "queue-requeue";
    public const string SeriesStop = "series-stop";
    public const string SeriesDelete = "series-delete";
    public const string TranscriptClean = "transcript-clean";

    public static IReadOnlyList<string> All { get; } = [QueueDrop, QueueRequeue, SeriesStop, SeriesDelete, TranscriptClean];
}
