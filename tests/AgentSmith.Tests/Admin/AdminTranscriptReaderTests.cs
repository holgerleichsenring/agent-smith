using AgentSmith.Infrastructure.Persistence;
using AgentSmith.Infrastructure.Persistence.Contracts;
using AgentSmith.Infrastructure.Persistence.Models;
using AgentSmith.Infrastructure.Persistence.Repositories;
using AgentSmith.Server.Services.Admin.Read;
using AgentSmith.Tests.TestSupport;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Admin;

/// <summary>2026-11-29-c7c2d: an admin transcript read is recorded before it is answered, or not answered at all.</summary>
public sealed class AdminTranscriptReaderTests : IDisposable
{
    private readonly SqliteConnection _connection = MigratedStoreTemplate.OpenCopy();
    private readonly AgentSmithDbContext _db;

    public AdminTranscriptReaderTests() => _db = MigratedStoreTemplate.Context(_connection);

    [Fact]
    public async Task AdminTranscript_AFailedAuditWrite_RefusesTheRead()
    {
        await ProjectScopeRows.SessionAsync(_db, "s-fail", "d-fail", "alpha");
        var reads = new Mock<ISpecDialogTranscriptReads>();
        reads.Setup(r => r.ForSessionAsync("s-fail", It.IsAny<CancellationToken>())).ReturnsAsync([]);
        reads.Setup(r => r.RecordAsync("s-fail", It.IsAny<TranscriptRead>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("the store refused the write"));
        var reader = new AdminTranscriptReader(new SpecDialogSessionRepository(_db), reads.Object, TimeProvider.System,
            NullLogger<AdminTranscriptReader>.Instance);

        var read = () => reader.ReadAsync("s-fail", "ada-sub", "Ada", CancellationToken.None);

        await read.Should().ThrowAsync<InvalidOperationException>("no transcript leaves without its read recorded");
    }

    [Fact]
    public async Task AdminTranscript_ARead_IsWrittenToTheStore()
    {
        await ProjectScopeRows.SessionAsync(_db, "s-ok", "d-ok", "alpha");
        var reads = new SpecDialogTranscriptReadRepository(_db);
        var reader = new AdminTranscriptReader(new SpecDialogSessionRepository(_db), reads, TimeProvider.System,
            NullLogger<AdminTranscriptReader>.Instance);

        var view = await reader.ReadAsync("s-ok", "ada-sub", "Ada", CancellationToken.None);
        var unknown = await reader.ReadAsync("s-none", "ada-sub", null, CancellationToken.None);

        view!.EarlierReads.Should().BeEmpty();
        var recorded = (await reads.ForSessionAsync("s-ok", CancellationToken.None)).Should().ContainSingle().Which;
        recorded.Reader.Should().Be("ada-sub", "the audit names the stable principal");
        recorded.Name.Should().Be("Ada");
        unknown.Should().BeNull();
        (await reads.ForSessionAsync("s-none", CancellationToken.None)).Should().BeEmpty("an unknown conversation records nothing");
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }
}
