namespace AgentSmith.Application.Services.Pocs.Pipeline;

/// <summary>
/// 2026-11-23-933dd: the build pipeline as Azure DevOps YAML, '&lt;root&gt;/azure-pipelines.poc-build.yml' (2026-12-01-ebf3a:
/// in the source repo's code folder, since the template folder is the GitOps repo's) — no
/// trigger, the inputs as template parameters mapped into each step's env; build checks out nothing and fetches the sha
/// of the folder alone with System.AccessToken in that step only. 2026-12-01-ebf3b: the push step alone maps the secret
/// definition variables POC_REGISTRY_USER and POC_REGISTRY_PASSWORD (Install writes them into the pipeline) and signs in
/// with docker login; a variable Azure DevOps left as '$(…)' text (not set) stops the job naming it.
/// </summary>
public sealed class AzurePocPipeline(PocPipelineResources resources, PocPipelineScripts scripts, PocYamlFill fill)
{
    public const string FileName = "azure-pipelines.poc-build.yml";

    public PocPipelineFile Render(PocPipelineValues values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var shape = new PocHostShape(
            Context: "src/$POC_FOLDER", ImageIn: "poc-image-tar/image.tar.gz", ScanOut: "report", PushOut: "out",
            TrivyRun: PocTrivyRun.Container(values.TrivyImage), Login: Login(values.RegistryHost), RepoUrl: string.Empty,
            AuthOn: "git config http.extraheader \"AUTHORIZATION: bearer $SYSTEM_ACCESSTOKEN\"",
            AuthOff: "git config --unset-all http.extraheader");
        var blocks = new Dictionary<string, string>(scripts.For(values, shape)) {
            ["ENV"] = resources.Text("azure.env.yml"),
            ["POOL"] = PocAgentPool.Azure(values.AgentPool), // 2026-12-01-86a1
        };
        var path = PocPipelineTemplate.PathOf(Contracts.Models.Configuration.RepoType.AzureDevOps, values.Root)!;
        return new PocPipelineFile(path, fill.Fill(resources.Text("azure.yml"), PocTemplateScalars.Of(values), blocks));
    }

    // Azure DevOps leaves an undefined variable's macro as text, which docker login would take for the password.
    private static string Login(string host) =>
        "for v in POC_REGISTRY_USER POC_REGISTRY_PASSWORD; do\n"
        + "  case \"$(printenv \"$v\")\" in '$('*|'') echo \"$v is not set on the pipeline: run the target's Install again\" >&2; exit 1;; esac\n"
        + "done\n"
        + $"printf '%s' \"$POC_REGISTRY_PASSWORD\" | docker login \"{host}\" -u \"$POC_REGISTRY_USER\" --password-stdin";
}
