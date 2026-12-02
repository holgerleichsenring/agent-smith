namespace AgentSmith.Contracts.Services;

/// <summary>
/// Repo-relative locations of agent-smith's project-meta artifacts (those that
/// live inside the consumer project's working tree under <c>.codeably/</c>).
/// Distinct from <see cref="IAgentSmithPaths"/>, which resolves host-side
/// cache locations outside any project. Centralising the path strings here
/// keeps the convention consistent across handlers, builders, and CLI verbs
/// — and made the 2026-11-30-de1eb rename a change of <see cref="Root"/>.
/// </summary>
public static class ProjectMetaPaths
{
    /// <summary>The top-level meta directory inside a project repo.</summary>
    public const string Root = ".codeably";

    /// <summary>2026-11-30-de1eb: the name <see cref="Root"/> carried before the rename. Nothing reads it as the
    /// methodology directory: the host listing reads it to refuse an unmoved repository with re-init as the remedy, an
    /// init run reads its contexts as prior art, and init's first step moves it to <see cref="Root"/>.</summary>
    public const string RetiredRoot = ".agentsmith";

    /// <summary>2026-11-30-de1eb: the contexts directory under <see cref="RetiredRoot"/> — read only as
    /// <see cref="RetiredRoot"/> says.</summary>
    public const string ContextsUnderRetiredRoot = RetiredRoot + "/contexts";

    public const string ContextYaml = Root + "/context.yaml";
    public const string Principles = Root + "/" + PrinciplesFile;
    public const string ConfigYaml = Root + "/" + Naming.ProductConfigFile.Name;
    public const string Runs = Root + "/runs";
    public const string Wiki = Root + "/wiki";
    public const string Security = Root + "/security";

    /// <summary>p0161a: per-context meta sub-tree under .codeably/contexts/.</summary>
    public const string Contexts = Root + "/contexts";

    /// <summary>2026-09-23-4711: where a context directory goes once a derivation no longer
    /// produces it. A SIBLING of <see cref="Contexts"/>, never a child: everything that reads
    /// the contexts a repository declares lists the children of that one directory, so a name
    /// parked here is out of every probe without anything having to learn it was retired.</summary>
    public const string RetiredContexts = Root + "/contexts-retired";

    /// <summary>p0380: experiential-memory store — one Markdown fact per file.</summary>
    public const string Memory = Root + "/memory";

    /// <summary>p0380: the memory INDEX (one line per memory, no bodies).</summary>
    public const string MemoryIndexFile = "MEMORY.md";
    public const string MemoryIndex = Memory + "/" + MemoryIndexFile;

    /// <summary>p0380: per-spec / per-run decision YAMLs (decision.schema.json).</summary>
    public const string Decisions = Root + "/decisions";

    public const string ContextYamlFile = "context.yaml";

    /// <summary>2026-11-26-462aa: a context's done index — one line per finished spec — beside its
    /// context.yaml: a line file, so that <c>merge=union</c> keeps both branches' lines.</summary>
    public const string ContextDoneFile = "done.md";

    /// <summary>2026-11-26-462aa: the repository root's git attributes, where the index files are
    /// declared <c>merge=union</c>.</summary>
    public const string GitAttributes = ".gitattributes";

    /// <summary>2026-10-01-283dg: a repository's design system — token frontmatter and prose —
    /// at the repository ROOT, outside <see cref="Root"/>, under exactly this name.</summary>
    public const string DesignSystem = "DESIGN.md";

    /// <summary>2026-09-01-eec0: the authored rules a repository carries. Named for what
    /// it holds — rules about the ENVIRONMENT belong in it as much as rules about code.</summary>
    public const string PrinciplesFile = "principles.md";

    /// <summary>2026-11-18-3863b: a deployment template's declaration, beside its context.yaml under
    /// <see cref="Contexts"/>/&lt;context&gt;/; the files it names are relative to its repository's root.</summary>
    public const string DeploymentFile = "deployment.yaml";

    /// <summary>2026-09-01-eec0: the name this file carried before the rename. Nothing
    /// READS it as principles — it exists so a repository that still carries only the old
    /// name is refused with re-init named as the remedy, instead of "file missing".</summary>
    public const string RetiredPrinciplesFile = "coding-principles.md";

    /// <summary>p0161a: absolute MetaDir inside the sandbox for one discovered
    /// context, under the sandbox's repository root <paramref name="root"/> (2026-11-25-9992c:
    /// ISandbox.WorkDirectory()). Result is &lt;root&gt;/.codeably/contexts/&lt;contextName&gt;.</summary>
    public static string MetaDirFor(string root, string contextName) =>
        $"{root.TrimEnd('/')}/{Contexts}/{contextName}";

    /// <summary>2026-09-23-4711: the absolute sandbox path <see cref="MetaDirFor"/>'s
    /// directory is MOVED to when it is retired — the same name, one directory across.</summary>
    public static string RetiredMetaDirFor(string root, string contextName) =>
        $"{root.TrimEnd('/')}/{RetiredContexts}/{contextName}";
}
