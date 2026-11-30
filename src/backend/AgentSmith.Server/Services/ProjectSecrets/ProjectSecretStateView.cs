namespace AgentSmith.Server.Services.ProjectSecrets;

/// <summary>2026-11-30-9f35a: one stored project secret as the route shows it — its name, who set it and when. 2026-11-30-9f35c:
/// and whether the running master keys can open it.</summary>
internal sealed record ProjectSecretStateView(string Name, string SetBy, DateTimeOffset SetAt, bool Readable);
