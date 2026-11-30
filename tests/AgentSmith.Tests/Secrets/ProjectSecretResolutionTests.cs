using AgentSmith.Contracts.Models;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using AgentSmith.Infrastructure.Core.Services.Configuration;
using FluentAssertions;
using Moq;

namespace AgentSmith.Tests.Secrets;

/// <summary>
/// 2026-11-30-9f35b: a project-owned site resolves the project's own value first, then the installation's; shared things
/// (an agent key, a tracker's auth) never see a project value; a registry token taken from a project value stays out of
/// All(), and each project's token resolves its own project's value.
/// </summary>
public sealed class ProjectSecretResolutionTests
{
    private static AgentSmithConfig Config() => new()
    {
        Secrets = new Dictionary<string, string> { ["DB_URL"] = "installation-db-1", ["OPENAI_API_KEY"] = "installation-key-1" },
        ProjectSecrets = new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["alpha"] = new Dictionary<string, string> { ["DB_URL"] = "alpha-db-value", ["OPENAI_API_KEY"] = "alpha-key-value", ["FEED"] = "alpha-feed-1" },
        },
        ProjectUnreadableSecrets = new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["alpha"] = new Dictionary<string, string> { ["BROKEN"] = "it did not open (key k1)" },
        },
        Projects = new()
        {
            ["alpha"] = new ResolvedProject { Name = "alpha", Registries = [new RegistryConfig("feed.example.test", "ci", "alpha-feed-1")] },
            ["beta"] = new ResolvedProject { Name = "beta", Registries = [new RegistryConfig("feed.example.test", "ci", "installation-feed-1")] },
        },
    };

    [Fact]
    public void SecretValues_ResolveIn_ProjectValueWinsOverInstallation()
    {
        var values = new LoadedSecretValues(Config());

        values.ResolveIn("ALPHA", "db_url").Should().Be("alpha-db-value", "a reference is upper-cased into the project's names");
        values.SourceIn("alpha", "DB_URL").Should().Be(new SecretSourceAnswer(SecretSource.Project, Shadows: true));
    }

    [Fact]
    public void SecretValues_ResolveIn_FallsBackToInstallationThenNothing()
    {
        var values = new LoadedSecretValues(Config());

        values.ResolveIn("beta", "DB_URL").Should().Be("installation-db-1");
        values.SourceIn("beta", "DB_URL").Should().Be(new SecretSourceAnswer(SecretSource.Installation, false));
        values.ResolveIn("alpha", "NOPE").Should().BeNull();
        values.SourceIn("alpha", "NOPE").Should().Be(SecretSourceAnswer.Missing);
        values.ResolveIn("alpha", "BROKEN").Should().BeNull("an unreadable project value never falls back");
        values.SourceIn("alpha", "BROKEN").Source.Should().Be(SecretSource.Unreadable);
    }

    [Fact]
    public void SecretValues_Resolve_IgnoresProjectValues_ForAnAgentKeyOfTheSameName()
    {
        var values = new LoadedSecretValues(Config());

        values.Resolve("OPENAI_API_KEY").Should().Be("installation-key-1");
        new CredentialResolver(values, _ => null).Named("OPENAI_API_KEY").Should().Be("installation-key-1");
    }

    [Fact]
    public void SecretValues_All_LeavesOutAProjectSourcedRegistryToken()
    {
        var all = new LoadedSecretValues(Config()).All();

        all.Should().Contain("installation-feed-1").And.NotContain("alpha-feed-1");
    }

    [Fact]
    public void ConfigSecretResolver_RegistryToken_ResolvesItsOwnProjectsValueNotAnothers()
    {
        var stored = new Mock<IStoredSecretValues>();
        stored.Setup(s => s.Load()).Returns(new StoredSecretLoad(new Dictionary<string, string>(), new Dictionary<string, string>())
        {
            ProjectValues = new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["alpha"] = new Dictionary<string, string> { ["FEED_TOKEN"] = "alpha-feed-token" },
            },
        });
        var raw = new RawAgentSmithConfig
        {
            Secrets = new Dictionary<string, string> { ["FEED_TOKEN"] = "installation-feed-token" },
            Projects = new()
            {
                ["Alpha"] = new RawProjectEntry { Registries = [new RawRegistryEntry { Host = "h", Token = "${feed_token}" }] },
                ["beta"] = new RawProjectEntry { Registries = [new RawRegistryEntry { Host = "h", Token = "${FEED_TOKEN}" }] },
            },
        };

        new ConfigSecretResolver(new ConfigSecretReferences(_ => null), stored.Object).Apply(raw);

        raw.Projects["Alpha"].Registries[0].Token.Should().Be("alpha-feed-token");
        raw.Projects["beta"].Registries[0].Token.Should().Be("installation-feed-token");
    }

    [Fact]
    public void ConfigSecretResolver_UnreadableProjectToken_ResolvesToNothingNotTheInstallations()
    {
        var stored = new Mock<IStoredSecretValues>();
        stored.Setup(s => s.Load()).Returns(new StoredSecretLoad(new Dictionary<string, string>(), new Dictionary<string, string>())
        {
            ProjectUnreadable = new Dictionary<string, IReadOnlyDictionary<string, string>>
            {
                ["alpha"] = new Dictionary<string, string> { ["FEED_TOKEN"] = "it did not open (key k1)" },
            },
        });
        var raw = new RawAgentSmithConfig
        {
            Secrets = new Dictionary<string, string> { ["FEED_TOKEN"] = "installation-feed-token" },
            Projects = new() { ["alpha"] = new RawProjectEntry { Registries = [new RawRegistryEntry { Host = "h", Token = "${FEED_TOKEN}" }] } },
        };

        new ConfigSecretResolver(new ConfigSecretReferences(_ => null), stored.Object).Apply(raw);

        raw.Projects["alpha"].Registries[0].Token.Should().BeEmpty();
    }

    [Fact]
    public void SecretValues_CurrentAndMaterializing_AnswerProjectFirstAndInstallationOnly()
    {
        var store = new Mock<IConfigStore>();
        store.Setup(s => s.Catalog).Returns(new AgentSmith.Contracts.Models.ConfigStudio.ConfigCatalog());
        var loader = Mock.Of<IConfigurationLoader>(l => l.LoadConfig(It.IsAny<string>()) == Config());
        var current = new AgentSmith.Server.Services.Config.CurrentSecretValues(
            new AgentSmith.Server.Services.Config.CurrentConfigSnapshot(store.Object, loader, new ServerContext("x")));
        var materializing = new MaterializingSecrets();

        current.ResolveIn("alpha", "DB_URL").Should().Be("alpha-db-value");
        current.SourceIn("alpha", "DB_URL").Source.Should().Be(SecretSource.Project);
        using (materializing.Begin(new Dictionary<string, string> { ["DB_URL"] = "installation-db-1" }))
            materializing.Current!.ResolveIn("alpha", "DB_URL").Should().Be("installation-db-1", "discovery reads no project-owned site");
    }

    [Fact]
    public void CredentialResolver_StampedMachine_UsesTheProjectsAuthValue()
    {
        var resolver = new CredentialResolver(new LoadedSecretValues(Config()), _ => null);
        var machine = new MachineIdentity("bot", "bot@example.com", "DB_URL");
        var repo = new RepoConnection { Name = "app", Type = RepoType.GitLab, Auth = "OPENAI_API_KEY" };

        resolver.For(repo with { Machine = machine with { Project = "alpha" } }).Should().Be("alpha-db-value");
        resolver.For(repo with { Machine = machine with { Project = "beta" } }).Should().Be("installation-db-1");
        resolver.For(repo with { Machine = machine }).Should().Be("installation-db-1", "an identity no project stamped is the installation's");
    }

    [Fact]
    public void CredentialResolver_TrackerConnection_NeverReadsAProjectValue()
    {
        var resolver = new CredentialResolver(new LoadedSecretValues(Config()), _ => null);

        resolver.For(new TrackerConnection { Name = "issues", Auth = "OPENAI_API_KEY" }).Should().Be("installation-key-1");
        resolver.For(new ResolvedConnection { Name = "gh", Auth = "DB_URL" }).Should().Be("installation-db-1");
    }
}
