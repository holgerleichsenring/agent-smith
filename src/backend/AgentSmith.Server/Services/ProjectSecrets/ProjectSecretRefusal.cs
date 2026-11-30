namespace AgentSmith.Server.Services.ProjectSecrets;

/// <summary>2026-11-30-9f35a: why a project secret write was not run — a status and a reason naming no value.</summary>
internal sealed record ProjectSecretRefusal(int Status, string Reason)
{
    public static ProjectSecretRefusal NotFound { get; } = new(StatusCodes.Status404NotFound, string.Empty);

    public IResult Answer() => Reason.Length == 0
        ? Results.StatusCode(Status)
        : Results.Text(Reason, "text/plain", statusCode: Status);
}
