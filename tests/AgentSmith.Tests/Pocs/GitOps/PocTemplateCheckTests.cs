using AgentSmith.Application.Services.Pocs;
using AgentSmith.Application.Services.Pocs.GitOps;
using AgentSmith.Application.Services.Pocs.Pipeline;
using AgentSmith.Contracts.Models.ConfigStudio;
using AgentSmith.Contracts.Models.Configuration;
using AgentSmith.Contracts.Services;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>2026-12-01-ebf3c: Check template fills the GitOps repo's template for an example PoC and checks it item by
/// item; it never refuses — what cannot be read or filled is one ⚠ item and no files.</summary>
public sealed class PocTemplateCheckTests
{
    private readonly FakeGitOpsBranch _branch = new();

    [Fact]
    public async Task Run_TheGatewayStarterWithoutArgo_FillsTheOneFile_AndPassesEveryItem()
    {
        Seed(PocRenderRig.StarterTemplate().Files);
        var target = Target();
        target.Argo = null;

        var report = await Sut().RunAsync(new PocTemplateCheckRequest(target), default);

        report.Files.Select(f => f.Name).Should().Equal("deploy/1-example.yaml", "deploy/1-example.yaml (without variables)");
        report.Items.Where(i => !i.Ok).Should().BeEmpty();
        report.Files[0].Text.Should().Contain("1-example.poc.example.internal").And.Contain("kind: HTTPRoute")
            .And.Contain("kind: ConfigMap").And.Contain("kind: SealedSecret");
    }

    // 2026-12-01-f674: with argo set the follow reads the Application poc-<name>, which the starter does not hold.
    [Fact]
    public async Task Run_TheGatewayStarterWithArgo_WarnsArgo()
    {
        Seed(PocRenderRig.StarterTemplate().Files);

        var report = await Sut().RunAsync(new PocTemplateCheckRequest(Target()), default);

        report.Items.Where(i => !i.Ok).Select(i => i.Key).Should().Equal("argo");
        report.Items.Single(i => i.Key == "argo").Sentence.Should().Contain("no Application poc-1-example");
    }

    // 2026-12-01-2e9e: deploy_root empty is the repo root, so the template folder lies in the root application's scope.
    [Fact]
    public async Task Run_ATemplateBelowTheRepoRootDeployRoot_WarnsSyncScope()
    {
        Seed(PocRenderRig.StarterTemplate().Files);
        var target = Target();
        (target.Argo, target.DeployRoot) = (null, "");

        var report = await Sut().RunAsync(new PocTemplateCheckRequest(target), default);

        report.Items.Where(i => !i.Ok).Select(i => i.Key).Should().Equal("sync_scope");
        report.Items.Single(i => i.Key == "sync_scope").Sentence.Should().Contain("directory.recurse: false")
            .And.Contain("exclude 'poc-template/**'");
    }

    [Fact]
    public async Task Run_AnApplicationWithoutTheChecksum_WarnsChecksumAndNamespace()
    {
        Seed([new("application.yaml", "apiVersion: argoproj.io/v1alpha1\nkind: Application\nmetadata:\n  name: poc-{app}\n"
            + "spec:\n  project: other\n  source:\n    helm:\n      values: |\n        image: \"{image}\"\n        host: \"{host}\"\n"
            + "        replicas: {replicas}\n")]);
        var report = await Sut().RunAsync(new PocTemplateCheckRequest(Target()), default);

        report.Items.Where(i => !i.Ok).Select(i => i.Key).Should().BeEquivalentTo(["variables", "checksum", "namespace", "argo"]);
        report.Items.Single(i => i.Key == "checksum").Sentence.Should().Contain("variable changes do not restart the pods");
    }

    // 2026-12-01-6f93: a chart that takes the variables as maps — the example ciphertext fills the map, no ConfigMap or
    // SealedSecret is composed, and a strict scope is a warning naming secrets.scope.
    [Fact]
    public async Task Run_TheChartTemplate_PlacesTheMaps_AndWarnsAStrictScope()
    {
        Seed(PocRenderRig.Chart().Files);
        var target = Target();

        var strict = await Sut().RunAsync(new PocTemplateCheckRequest(target), default);
        target.Secrets.Scope = AgentSmith.Contracts.Pocs.PocSecretScopes.NamespaceWide;
        var wide = await Sut().RunAsync(new PocTemplateCheckRequest(target), default);

        strict.Files[0].Text.Should().Contain("sealedSecret: {\"EXAMPLE_SECRET\": \"example-ciphertext\"}")
            .And.Contain("configMap: {\"EXAMPLE_PLAIN\": \"example\"}").And.NotContain("kind: SealedSecret").And.NotContain("kind: ConfigMap");
        strict.Files[1].Text.Should().NotContain("configMap").And.NotContain("sealedSecret").And.NotContain("kind: ConfigMap");
        strict.Items.Single(i => i.Key == "variables").Ok.Should().BeTrue();
        strict.Items.Single(i => i.Key == "secrets_scope").Should().Match<PocTemplateCheckItem>(i => !i.Ok && i.Sentence.Contains("secrets.scope"));
        wide.Items.Single(i => i.Key == "secrets_scope").Should().Match<PocTemplateCheckItem>(i => i.Ok && i.Sentence.Contains("namespace-wide"));
    }

    // 2026-12-02-ceb4: the example key starts with a digit like a real one, so names taken from {app} show; {namespace} does not.
    private static string NamedChart(string name) => "apiVersion: argoproj.io/v1alpha1\nkind: Application\nmetadata:\n  name: poc-{app}\n"
        + $"spec:\n  project: pocs\n  source:\n    helm:\n      releaseName: \"{name}\"\n      valuesObject:\n        app:\n          name: \"{name}\"\n"
        + $"        deployments:\n          - name: \"{name}\"\n            image: \"{{image}}\"\n            replicas: {{replicas}}\n"
        + "  destination:\n    namespace: \"{namespace}\"\n---\napiVersion: v1\nkind: Service\nmetadata:\n"
        + $"  name: \"{name}\"\n  namespace: \"{{namespace}}\"\n";

    [Fact]
    public async Task Run_NamesFromApp_WarnDnsNames_NamingEachField()
    {
        Seed([new("application.yaml", NamedChart("{app}"))]);

        var report = await Sut().RunAsync(new PocTemplateCheckRequest(Target()), default);

        report.Items.Single(i => i.Key == "dns_names").Should().Match<PocTemplateCheckItem>(i => !i.Ok
            && i.Sentence.Contains("the Service's metadata.name is \"1-example\"") && i.Sentence.Contains("helm releaseName is \"1-example\"")
            && i.Sentence.Contains("values app.name is \"1-example\"") && i.Sentence.Contains("values deployments[].name is \"1-example\"")
            && i.Sentence.Contains("{namespace}") && i.Sentence.Contains("DNS-1035"));
    }

    [Fact]
    public async Task Run_NamesFromNamespace_HaveNoDnsNamesItem()
    {
        Seed([new("application.yaml", NamedChart("{namespace}"))]);

        var report = await Sut().RunAsync(new PocTemplateCheckRequest(Target()), default);

        report.Items.Should().NotContain(i => i.Key == "dns_names");
    }

    [Fact]
    public async Task Run_TheGatewayStarter_HasNoDnsNamesItem()
    {
        Seed(PocRenderRig.StarterTemplate().Files);

        (await Sut().RunAsync(new PocTemplateCheckRequest(Target()), default)).Items.Should().NotContain(i => i.Key == "dns_names");
    }

    [Fact]
    public void DnsNames_AValuesStringThatIsNoYaml_IsSkipped_AValuesStringIsRead()
    {
        static YamlDotNet.RepresentationModel.YamlMappingNode App(string values)
        {
            var stream = new YamlDotNet.RepresentationModel.YamlStream();
            stream.Load(new StringReader("kind: Application\nspec:\n  source:\n    helm:\n      values: |\n"
                + string.Concat(values.Split('\n').Select(l => $"        {l}\n"))));
            return (YamlDotNet.RepresentationModel.YamlMappingNode)stream.Documents[0].RootNode;
        }

        PocTemplateDnsNames.DigitLeading([App("a: [")]).Should().BeEmpty();
        PocTemplateDnsNames.DigitLeading([App("fullnameOverride: 1-example")]).Should().Equal("values fullnameOverride is \"1-example\"");
    }

    [Fact]
    public async Task Run_TheGatewayStarter_HasNoScopeItem()
    {
        Seed(PocRenderRig.StarterTemplate().Files);

        (await Sut().RunAsync(new PocTemplateCheckRequest(Target()), default)).Items.Should().NotContain(i => i.Key == "secrets_scope");
    }

    [Fact]
    public async Task Run_AnEmptyFolder_AnswersOneWarningNamingInstall_AndNoFiles()
    {
        var report = await Sut().RunAsync(new PocTemplateCheckRequest(Target()), default);

        report.Files.Should().BeEmpty();
        report.Items.Should().ContainSingle().Which.Sentence.Should().Contain("run the target's Install");
    }

    [Theory]
    [InlineData("deployment.yaml", "kind: Deployment\nmetadata:\n  name: app\nspec:\n  template:\n    spec:\n      containers: []\n", "no container 'app'")]
    [InlineData("broken.yaml", "a: [\n", "not readable YAML")]
    [InlineData("own.yaml", "kind: ConfigMap\nmetadata:\n  name: poc-config\n", "which codeably generates into the PoC's file")]
    public async Task Run_ATemplateTheRenderRefuses_AnswersOneWarning_NeverRefuses(string name, string text, string sentence)
    {
        Seed([new(name, text)]);

        var report = await Sut().RunAsync(new PocTemplateCheckRequest(Target()), default);

        report.Files.Should().BeEmpty();
        report.Items.Should().ContainSingle().Which.Should().Match<PocTemplateCheckItem>(i => !i.Ok && i.Sentence.Contains(sentence));
    }

    // 2026-12-02-a44d: the second example has no variable at all, so nothing is sealed and nothing placed.
    [Fact]
    public void WithoutVariables_HasNoPlainOrSecretVariable()
    {
        var bare = new PocTemplateExample([]).WithoutVariables(Target());

        (bare.Name, bare.Plain.Count, bare.Seal.HasSecrets, bare.Seal.Files.Count).Should().Be((PocTemplateExample.Name, 0, false, 0));
    }

    private void Seed(IEnumerable<PocTemplateFile> files)
    {
        foreach (var file in files) _branch.Files[$"poc-template/app/{file.Name}"] = file.Text;
    }

    private static PocTargetConfig Target() => PocRenderRig.Target();

    private PocTemplateCheck Sut()
    {
        var config = new AgentSmithConfig
        {
            Pocs = PocsConfigTests.Sound(),
            Repos = new() { ["gh/poc-src"] = new RepoConnection { Name = "poc-src", Type = RepoType.GitHub, Url = "https://github.com/example/poc-src" } },
        };
        var source = new PocsConfigSource(Mock.Of<IConfigurationLoader>(l => l.LoadConfig(It.IsAny<string>()) == config), new ServerContext("c.yml"));
        return new PocTemplateCheck(source, new PocTargetRepos(Mock.Of<IConnectionRepoUrlBuilder>()), _branch, new PocTemplateRead(),
            PocRenderRig.Render(), new PocTemplateExample([]), new PocTemplateChecklist(new PocVariablesReach(), new PocSealedScope()), new PocDeployFile(),
            PocRenderRig.SealedDocuments(new PocDeployFile()), NullLogger<PocTemplateCheck>.Instance);
    }
}
