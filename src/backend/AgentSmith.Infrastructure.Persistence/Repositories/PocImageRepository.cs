using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Infrastructure.Persistence.Extensions;
using AgentSmith.Infrastructure.Persistence.Models;
using Microsoft.EntityFrameworkCore;

namespace AgentSmith.Infrastructure.Persistence.Repositories;

/// <summary>
/// 2026-12-01-b518c: a PoC's picture — one ReferenceFile of kind 'image' (a conversation image's kind) under the session
/// key 'poc-image:&lt;pocId&gt;', named by Poc.ImageSetId. A replace adds the new file, points the PoC at it, then deletes
/// the session's other files, so a crash leaves an orphan the next replace sweeps, never a PoC naming a missing picture.
/// </summary>
public sealed class PocImageRepository(IUnitOfWork unitOfWork, ReferenceFileRepository files)
{
    public const string SessionPrefix = "poc-image:";

    public static string SessionOf(long pocId) => SessionPrefix + pocId.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Stores <paramref name="content"/> as the PoC's picture and answers its set id.</summary>
    public async Task<string> ReplaceAsync(long pocId, string mediaType, byte[] content, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(content);
        var session = SessionOf(pocId);
        var setId = Guid.NewGuid().ToString("N");
        await files.AddAsync(new ReferenceFile
        {
            SessionId = session, SetId = setId, Kind = ReferenceFileKind.Image, MediaType = mediaType, Content = content,
            Length = content.LongLength, ContentSha256 = content.Sha256Hex(),
        }, ct);
        await PointAsync(pocId, setId, ct);
        await SweepAsync(session, setId, ct);
        return setId;
    }

    /// <summary>Takes the PoC's picture away; the built-in icon shows again.</summary>
    public async Task RemoveAsync(long pocId, CancellationToken ct)
    {
        await PointAsync(pocId, null, ct);
        await SweepAsync(SessionOf(pocId), null, ct);
    }

    /// <summary>The picture's media type and bytes, or null when the PoC has none.</summary>
    public async Task<AgentSmith.Contracts.Sandbox.ReferenceImageFile?> ReadAsync(long pocId, string? setId, CancellationToken ct) =>
        setId is null ? null : await files.ImageBySetAsync(SessionOf(pocId), setId, ct);

    private Task<int> PointAsync(long pocId, string? setId, CancellationToken ct) =>
        unitOfWork.Set<Poc>().Where(p => p.Id == pocId).ExecuteUpdateAsync(set => set.SetProperty(p => p.ImageSetId, setId), ct);

    private Task<int> SweepAsync(string session, string? keep, CancellationToken ct)
    {
        var rows = unitOfWork.Set<ReferenceFile>().Where(f => f.SessionId == session);
        return (keep is null ? rows : rows.Where(f => f.SetId != keep)).ExecuteDeleteAsync(ct);
    }
}
