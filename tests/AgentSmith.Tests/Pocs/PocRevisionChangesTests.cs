using AgentSmith.Application.Services.Pocs;
using AgentSmith.Contracts.Pocs;
using AgentSmith.Infrastructure.Persistence.Entities;
using AgentSmith.Server.Services.Pocs.Detail;
using FluentAssertions;

namespace AgentSmith.Tests.Pocs;

/// <summary>2026-12-02-29a3b: what a revision changed for the Deployments table — added, removed and re-hashed files against
/// the next older revision with a manifest; the first manifest is the first import; no manifest names nothing. And who
/// imported it, by the name the PoC knows them by.</summary>
public sealed class PocRevisionChangesTests
{
    [Fact]
    public void Of_CountsAddedRemovedAndChangedFiles_AgainstTheNextOlderManifest()
    {
        var revisions = new[]
        {
            Revision(4, ("a.py", 'x'), ("c.py", 'c'), ("d.py", 'd')), // a changed, b removed, d added — against r2
            Revision(3, null), // refused: no manifest, skipped
            Revision(2, ("a.py", 'a'), ("b.py", 'b'), ("c.py", 'c')),
            Revision(1, ("a.py", 'a')),
        };

        var changes = PocRevisionChanges.Of(revisions);

        changes[1].Should().Be(new PocRevisionChanges.Change(null, true));
        changes[2].Should().Be(new PocRevisionChanges.Change(2, false));
        changes[3].Should().Be(new PocRevisionChanges.Change(null, false));
        changes[4].Should().Be(new PocRevisionChanges.Change(3, false));
    }

    [Fact]
    public void Of_NoManifestAnywhere_NamesNothing()
    {
        PocRevisionChanges.Of([Revision(1, null)])[1].Should().Be(new PocRevisionChanges.Change(null, false));
    }

    [Fact]
    public void ByOf_TheOwnerAndACoMaker_ByName_AnyoneElseAsStored()
    {
        var poc = PocRows.Poc("todo", "poc-ann");
        poc.Makers.Add(new PocMaker { Principal = "bob-sub", Name = "Bob" });

        PocDetailReader.ByOf(poc, poc.Owner).Should().Be("poc-ann");
        PocDetailReader.ByOf(poc, "bob-sub").Should().Be("Bob");
        PocDetailReader.ByOf(poc, "gone-sub").Should().Be("gone-sub");
    }

    private static PocRevision Revision(int number, params (string Path, char Hash)[]? files) => new()
    {
        Number = number, State = PocRevisionStates.Built, Actor = "ann-sub",
        ManifestJson = files is null ? null
            : new PocManifest(files.ToDictionary(f => f.Path, f => new PocManifestEntry(new string(f.Hash, 64), 1u, 1))).ToJson(),
    };
}
