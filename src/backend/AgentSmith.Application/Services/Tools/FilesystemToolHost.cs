using System.ComponentModel;
using System.Text;
using AgentSmith.Application.Models;
using AgentSmith.Contracts.Sandbox;
using AgentSmith.Contracts.Services;
using AgentSmith.Domain.Entities;
using AgentSmith.Domain.Models;
using AgentSmith.Sandbox.Wire;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Tools;

/// <summary>
/// Sandbox filesystem + shell tools. Schemas mirror MCP filesystem-server
/// where they exist (read/write/list/edit/tree) and Claude Code's grep + bash
/// shapes where MCP is silent. Every parameter list is flat + primitive-typed
/// so OpenAI strict mode and small Ollama tool calling both accept the
/// generated JSON schema.
///
/// Per-phase filter: Implementation gets the full surface; Bootstrap drops
/// run_command + http_request; Plan/Verify/Investigate get the read-only
/// subset (read_file, grep_in_*, find_files, list_directory, directory_tree,
/// run_command). The sandbox is the isolation boundary; run_command is
/// unrestricted shell inside that disposable checkout (p0376: the host-side
/// destructive-token blocklist was removed — it blocked legitimate,
/// git-reversible file ops like `git rm` and left placeholder cruft in PRs).
///
/// p0154 removed the deprecated grep / glob / list_files aliases in lockstep
/// with the agent-smith-skills 2.6.0 SKILL.md rename. Skills must use
/// grep_in_file / grep_in_tree / find_files / list_directory directly.
/// </summary>
public sealed class FilesystemToolHost : IToolHost
{
    // p0331: NOT readonly — a mid-run ensure_repo_sandbox escalation grows the
    // runner set via AddSandbox. Copy-on-write (the volatile reference is swapped
    // to a new dictionary under _sync) so the hot read paths (Route/Resolve, and
    // p0280's concurrent sub-agents) stay lock-free and never see a torn map.
    private volatile IReadOnlyDictionary<string, SandboxStepRunner> _runners;
    private readonly RunCommandTimeout _runCommandTimeout;
    private readonly string _defaultRepo;
    private readonly ToolGuardInvoker _guards;
    private readonly ILogger? _logger;
    // p0280: the master shares ONE FilesystemToolHost across concurrent sub-agents, so
    // the read-set + change list must be thread-safe. _sync guards both.
    private readonly object _sync = new();
    private readonly List<CodeChange> _changes = new();
    // p0279: every path the agent successfully read this run, raw as the agent
    // addressed it. Consumed by the scan findings-anchor (a finding claiming
    // analyzed_from_source on a file never in this set is downgraded to potential)
    // and by the coverage re-drive (too few distinct reads → re-prompt).
    private readonly HashSet<string> _readPaths = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>p0279: distinct paths successfully read this run (raw, agent-addressed).</summary>
    public IReadOnlyCollection<string> ReadPaths { get { lock (_sync) return _readPaths.ToArray(); } }

    // 2026-11-09-0620k: directories listed this run, so a shallow review is told which of them it never opened.
    private readonly HashSet<string> _listedPaths = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>2026-11-09-0620k: listed directories under which no file was read, outermost dropped when a child is named.</summary>
    public IReadOnlyList<string> UnreadAreas() => ListedAreas.Unread(_listedPaths, _readPaths, _sync);

    // Single-sandbox constructor — kept for back-compat with construction
    // sites that don't yet read the Sandboxes dict from PipelineContext.
    // Wraps the one sandbox in an empty-keyed dictionary so routing has a
    // sensible default ("" matches any unprefixed path).
    public FilesystemToolHost(
        ISandbox sandbox, string? repoPath = null,
        IPathReadGuard? readGuard = null, IPathWriteGuard? writeGuard = null,
        SkillExecutionPhase writePhase = SkillExecutionPhase.Implementation,
        string? contextName = null,
        ILogger? logger = null,
        int? runCommandTimeoutSeconds = null, int? stepTimeoutCapSeconds = null)
        : this(
            new Dictionary<string, ISandbox>(StringComparer.Ordinal) { [string.Empty] = sandbox },
            defaultRepo: string.Empty,
            repoPath, readGuard, writeGuard, writePhase, contextName, logger, runCommandTimeoutSeconds, stepTimeoutCapSeconds)
    { }

    // Multi-sandbox constructor (p0158e). Each tool call's first path segment
    // is checked against the dictionary keys; matches dispatch the bare
    // (prefix-stripped) path to that repo's sandbox. Unprefixed paths or
    // single-entry dicts dispatch to defaultRepo. run_command + http_request
    // also dispatch to defaultRepo unless overridden via the `repo` argument.
    public FilesystemToolHost(
        IReadOnlyDictionary<string, ISandbox> sandboxes,
        string defaultRepo,
        string? repoPath = null,
        IPathReadGuard? readGuard = null, IPathWriteGuard? writeGuard = null,
        SkillExecutionPhase writePhase = SkillExecutionPhase.Implementation,
        string? contextName = null,
        ILogger? logger = null,
        int? runCommandTimeoutSeconds = null, int? stepTimeoutCapSeconds = null,
        IReadOnlyDictionary<string, string>? keyToRepo = null)
    {
        var timeout = new RunCommandTimeout(runCommandTimeoutSeconds, stepTimeoutCapSeconds);
        var runners = sandboxes.ToDictionary(
            kv => kv.Key, kv => new SandboxStepRunner(kv.Value, timeout), StringComparer.Ordinal);
        // p0250: alias each REPO NAME to its representative sandbox via the
        // authoritative key→repo map (ContextKeys.SandboxRepos). The master now
        // addresses by repo name (the stable identifier the prompt lists), and it
        // resolves to the SAME sandbox CommitAndPR's repo-name lookup uses — one
        // denominator. Closes the key-vs-name split p0180's toolchain-group keying
        // (`<repo>-<langSlug>`) opened: the agent's write and the commit no longer
        // disagree about which sandbox is "this repo".
        if (keyToRepo is not null)
            foreach (var (key, repoName) in keyToRepo)
                if (runners.TryGetValue(key, out var runner) && !runners.ContainsKey(repoName))
                    runners[repoName] = runner;
        _runners = runners;
        _runCommandTimeout = timeout;
        _defaultRepo = defaultRepo;
        // 2026-11-25-9992c: the guards' root is the default sandbox's repository root unless a caller names one.
        _guards = new ToolGuardInvoker(readGuard, writeGuard,
            repoPath ?? (runners.TryGetValue(defaultRepo, out var primary) ? primary.Root : Repository.WorkspaceRoot),
            writePhase, contextName);
        _logger = logger;
    }

    // p0259b: a routing failure is a recoverable tool error (an error STRING the model retries with a prefix), never a
    // throw that kills the master. Runner is non-null exactly when Error is null.
    private (SandboxStepRunner? Runner, string BarePath, string? Error) Route(string? path)
    {
        // p0179h: accept the multi-repo prefix form even in single-sandbox mode; an unprefixed path falls through to
        // the only repo. 2026-11-25-9992c: /work/<repo>/... — the form the prompt names — routes as <repo>/...
        var runners = _runners;
        path = RepoPathRouter.Addressed(runners, path);
        var (key, matched) = RepoPathRouter.MatchLongestKey(runners, path);
        if (matched is not null)
        {
            var bare = key.Length >= (path?.Length ?? 0) ? "." : path![(key.Length + 1)..];
            return (matched, string.IsNullOrEmpty(bare) ? "." : bare, null);
        }
        if (runners.Count <= 1)
            return (runners[_defaultRepo], path ?? string.Empty, null);
        return (null, string.Empty,
            $"Error: path '{path}' must start with a repo name on a multi-repo project. " +
            $"Prefix it with one of the known repos, e.g. '{FirstRepoName()}/{path}'. " +
            $"Known repos: [{KnownRepoList()}].");
    }

    private (SandboxStepRunner? Runner, string? Error) Resolve(string? repo)
    {
        if (string.IsNullOrEmpty(repo))
            return (_runners[_defaultRepo], null);
        if (_runners.TryGetValue(repo, out var runner)) return (runner, null);
        return (null,
            $"Error: unknown repo '{repo}'. Known repos: [{KnownRepoList()}].");
    }

    private string KnownRepoList() => string.Join(", ", _runners.Keys.Where(k => k.Length > 0));
    private string FirstRepoName() => _runners.Keys.FirstOrDefault(k => k.Length > 0) ?? _defaultRepo;

    public IReadOnlyList<CodeChange> GetChanges() { lock (_sync) return _changes.ToList(); }

    public Specs.SpecRunCommandLog Commands { get; init; } = new(); // p0452/p0469: spec-scoped
    public bool ResolvesUnprefixedReads { get; init; } // 2026-11-10-85e2: a design turn's host only
    public Func<IReadOnlyList<SpecDialog.Writes.DraftFile>>? DraftReader { get; init; } // 2026-11-15-06fc: draft: paths

    /// <summary>2026-11-26-49d3b: awaited before run_command runs a command — the repo key, the command and the sandbox that runs
    /// it; the coding master stages its feeds again here (<see cref="Handlers.RegistryFeedRestage"/>).</summary>
    public Func<string, string, ISandbox, CancellationToken, Task>? BeforeCommand { get; init; }

    /// <summary>p0331: registers a mid-run sandbox (ensure_repo_sandbox escalation)
    /// under its composite key AND its repo-name alias, mirroring the constructor's
    /// keyToRepo aliasing, so the master addresses the new repo exactly like the
    /// initial ones. Idempotent; copy-on-write so concurrent tool calls (p0280
    /// sub-agents) keep reading a consistent map.</summary>
    public void AddSandbox(string sandboxKey, string repoName, ISandbox sandbox)
    {
        lock (_sync)
        {
            if (_runners.ContainsKey(sandboxKey) && _runners.ContainsKey(repoName)) return;
            var next = _runners.ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);
            var runner = next.TryGetValue(sandboxKey, out var existing)
                ? existing
                : new SandboxStepRunner(sandbox, _runCommandTimeout);
            next[sandboxKey] = runner;
            if (!next.ContainsKey(repoName)) next[repoName] = runner;
            _runners = next;
        }
    }

    // p0193: writes to .codeably/contexts/<name>/context.yaml are rejected
    // here and must go through write_context_yaml. The typed write path
    // emits YAML through the same serializer the parser uses, so the LLM
    // can never produce a context.yaml the framework cannot read back.
    private const string ContextYamlPathRejection =
        "Error: write_file / edit are not allowed for " +
        ProjectMetaPaths.Contexts + "/*/context.yaml. Use the write_context_yaml " +
        "tool — it takes a structured JSON document and emits valid YAML " +
        "via the framework's typed serializer, eliminating LLM-generated " +
        "YAML scanner failures.";

    private static bool IsContextYamlPath(string? path)
    {
        if (string.IsNullOrEmpty(path)) return false;
        var normalised = path.Replace('\\', '/');
        var idx = normalised.IndexOf(ProjectMetaPaths.Contexts + "/", StringComparison.OrdinalIgnoreCase);
        if (idx < 0) return false;
        return normalised.EndsWith("/context.yaml", StringComparison.OrdinalIgnoreCase);
    }

    // Dedup by path: the LLM frequently makes several edits to the same file in one run.
    // Downstream consumers (commit comment, run-result, log "N files changed") expect a per-file set.
    private void RecordChange(string path, string content)
    {
        var change = new CodeChange(new FilePath(path), content, "Modify");
        lock (_sync)
        {
            var idx = _changes.FindIndex(c => c.Path.Value == path);
            if (idx >= 0) _changes[idx] = change;
            else _changes.Add(change);
        }
    }

    public IEnumerable<AIFunction> GetTools(SkillExecutionPhase? phase, string? investigatorMode)
    {
        _ = investigatorMode;
        return phase switch
        {
            null => All(),
            SkillExecutionPhase.Implementation => All(),
            SkillExecutionPhase.Bootstrap => BootstrapSet(),
            SkillExecutionPhase.BootstrapDiscover => BootstrapDiscoverSet(),
            SkillExecutionPhase.Plan or SkillExecutionPhase.Verify or SkillExecutionPhase.Investigate => InvestigatorSet(),
            _ => ReadOnlySet()
        };
    }

    [Description("Reads a file. Optional start_line (1-based) and line_count select a slice; omit both to read the whole file. By default each line is prefixed with its number and a tab so you can cite file:line directly; pass with_line_numbers=false to get bare content.")]
    public async Task<string> ReadFile(
        [Description("Path of the file to read, from the repository root.")] string path,
        [Description("Optional 1-based starting line. Omit to read from the beginning.")] int? start_line = null,
        [Description("Optional count of lines to return from start_line. Omit to read to the end.")] int? line_count = null,
        [Description("When true (default), each output line is prefixed with its line number and a tab.")] bool with_line_numbers = true,
        CancellationToken ct = default)
    {
        _logger?.LogInformation("tool_call: ReadFile path={Path} start={Start} count={Count}", path, start_line, line_count);
        if (DraftReader is { } draft && SpecDialog.Writes.DraftPath.Names(path))
            return DraftFileReads.Read(draft(), path, start_line, line_count, with_line_numbers);
        if (_guards.CheckRead(path) is { } error) return error;
        var (runner, bare, routeErr) = Route(path);
        if (routeErr is not null && !ResolvesUnprefixedReads) return routeErr;
        var (resolved, result) = routeErr is not null // 85e2: a design turn only, over open sources, recorded like any read
            ? await UnprefixedRead.TryAsync(_runners, path, start_line, line_count, with_line_numbers, routeErr, ct)
            : (path, await runner!.ReadAsync(bare, start_line, line_count, with_line_numbers, ct));
        path = resolved ?? string.Empty;
        // p0279: record only successful reads (the runner returns an "Error…" string on failure).
        if (!string.IsNullOrEmpty(path) && !result.StartsWith("Error", StringComparison.Ordinal))
            lock (_sync) _readPaths.Add(path);
        return result;
    }

    [Description("Writes the given content to a file at the given path. Overwrites if it exists.")]
    public async Task<string> WriteFile(
        [Description("Path of the file to write, from the repository root.")] string path,
        [Description("Full content to write to the file.")] string content,
        CancellationToken ct = default)
    {
        _logger?.LogInformation("tool_call: WriteFile path={Path} bytes={Bytes}", path, content.Length);
        if (IsContextYamlPath(path))
            return "Error: write_file is not allowed for " + ProjectMetaPaths.Contexts + "/*/context.yaml. " +
                   "Use the write_context_yaml tool instead — it takes a structured JSON " +
                   "document and emits valid YAML via the framework's typed serializer.";
        if (_guards.CheckWrite(path) is { } error) return error;
        var (runner, bare, routeErr) = Route(path);
        if (routeErr is not null) return routeErr;
        var result = await runner!.WriteAsync(bare, content, ct);
        if (!result.StartsWith("Error", StringComparison.Ordinal))
            RecordChange(path, content);
        return result;
    }

    // 2026-11-18-9c1cd: not offered as a tool; directory_tree's flat form.
    [Description("Lists the contents of a directory. Pass depth>1 for recursive listing. with_sizes=true adds a size column; sort_by={name|size|mtime} controls ordering. Use this for ad-hoc inspection; use directory_tree for a nested overview, find_files when you already know a name pattern.")]
    public Task<string> ListDirectory(
        [Description("Directory to list, from the repository root; '.' is the root.")] string path = ".",
        [Description("Recursion depth (1 = direct children only). Omit for direct children only.")] int? depth = null,
        [Description("When true, include a size column. Default false.")] bool with_sizes = false,
        [Description("Sort order: 'name' (default), 'size' (descending), or 'mtime' (newest first).")] string sort_by = "name",
        CancellationToken ct = default)
    {
        _logger?.LogInformation("tool_call: ListDirectory path={Path} depth={Depth} sizes={Sizes} sort={Sort}", path, depth, with_sizes, sort_by);
        if (_guards.CheckRead(path) is { } error) return Task.FromResult(error);
        lock (_sync) _listedPaths.Add(path);
        var sort = ParseSortBy(sort_by);
        var (runner, bare, routeErr) = Route(path);
        if (routeErr is not null) return Task.FromResult(routeErr);
        return runner!.ListAsync(bare, depth, with_sizes, sort, ct);
    }

    private static DirectorySortBy ParseSortBy(string s) => s?.ToLowerInvariant() switch
    {
        "size" => DirectorySortBy.Size,
        "mtime" => DirectorySortBy.Mtime,
        _ => DirectorySortBy.Name
    };

    [Description("Lists a directory: a nested tree to max_depth (default 4; 1 lists the direct children only). with_sizes adds a size column and sort_by orders entries (name, size descending, mtime newest first) — either one gives a flat listing instead of the tree. Use find_files when you already know a name pattern.")]
    public Task<string> DirectoryTree(
        [Description("Directory to start from, from the repository root; '.' is the root.")] string root = ".",
        [Description("Maximum recursion depth (default 4; 1 = direct children only).")] int? max_depth = null,
        [Description("Optional list of basename globs to skip (e.g. ['*.min.js', 'bin']). The standard noisy dirs (.git, node_modules, bin, obj, etc.) are always skipped.")] IReadOnlyList<string>? exclude_globs = null,
        CancellationToken ct = default,
        [Description("When true, a flat listing with a size column. Default false.")] bool with_sizes = false,
        [Description("A flat listing ordered by 'name', 'size' (descending) or 'mtime' (newest first).")] string? sort_by = null)
    {
        _logger?.LogInformation("tool_call: DirectoryTree root={Root} depth={Depth}", root, max_depth);
        if (DraftReader is { } draft && SpecDialog.Writes.DraftPath.Names(root)) return Task.FromResult(DraftFileReads.Tree(draft(), root));
        if (with_sizes || sort_by is not null) return ListDirectory(root, max_depth, with_sizes, sort_by ?? "name", ct);
        if (_guards.CheckRead(root) is { } error) return Task.FromResult(error);
        lock (_sync) _listedPaths.Add(root); // 9c1cd: a listing counts toward UnreadAreas, as list_directory's did
        var (runner, bare, routeErr) = Route(root);
        if (routeErr is not null) return Task.FromResult(routeErr);
        return runner!.TreeAsync(bare, max_depth, exclude_globs, ct);
    }

    [Description("Finds files whose path (relative to root) matches a glob pattern. Pattern is path-relative — 'Controller.cs' matches any file with 'Controller.cs' in its path; '*.cs' matches every .cs file; 'src/**/*.cs' matches every .cs under src/. Truncates at head_limit and appends a marker line.")]
    public async Task<string> FindFiles(
        [Description("Glob pattern matched against the path relative to root. Substring match if no glob chars are present.")] string pattern,
        [Description("Directory to search under, from the repository root (default '.'); in a design turn 'draft:' searches the draft.")] string root = ".",
        [Description("Maximum number of matches to return (default 1000).")] int? head_limit = null,
        CancellationToken ct = default)
    {
        _logger?.LogInformation("tool_call: FindFiles pattern={Pattern} root={Root}", pattern, root);
        if (DraftReader is { } drafted && SpecDialog.Writes.DraftPath.Names(root)) return DraftFileReads.Find(drafted(), root, pattern);
        if (_guards.CheckRead(root) is { } error) return error;
        var limit = head_limit ?? SizeLimits.GrepDefaultHeadLimit;
        var (runner, bareRoot, routeErr) = Route(root);
        if (routeErr is not null) return routeErr;
        // 2026-09-22-46ef: the operands are the server's — see FileSearchStep for why a
        // model-written root may not reach find as it was written.
        if (!Specs.ContainedPath.TryRelative(bareRoot, out var relativeRoot))
            return $"Error: {Specs.ContainedPath.Refusal}";
        var run = await runner!.RunProgramAsync(
            FileSearchStep.Program, FileSearchStep.Arguments(runner.Root, relativeRoot, pattern),
            timeoutSeconds: null, ct);
        return FileSearchStep.Format(run, limit, runner.Root);
    }

    [Description("Replaces EXACT text in one file. Either one replacement — old_string must appear EXACTLY ONCE (give enough surrounding context to make it unique) unless replace_all is true — or several at once: pass edits, applied in order, all or none. dry_run with edits reports what would change and writes nothing.")]
    public async Task<string> Edit(
        [Description("Path of the file to edit, from the repository root.")] string path,
        [Description("Exact text to find, for one replacement. Include enough surrounding context for uniqueness unless replace_all is true.")] string? old_string = null,
        [Description("Replacement text, for one replacement.")] string? new_string = null,
        [Description("When true, replace every occurrence and report the count. Default false.")] bool replace_all = false,
        CancellationToken ct = default,
        [Description("Several replacements in one file, applied in order, all or none: each {old_string, new_string, replace_all}. Leave old_string/new_string empty when you pass these.")] IReadOnlyList<MultiEditOp>? edits = null,
        [Description("With edits: report what would change and write nothing.")] bool dry_run = false)
    {
        if (edits is { Count: > 0 })
            return string.IsNullOrEmpty(old_string)
                ? await MultiEdit(path, edits, dry_run, ct)
                : "Error: pass either old_string/new_string or edits, not both.";
        _logger?.LogInformation("tool_call: Edit path={Path} old_len={Old} new_len={New} replace_all={All}",
            path, old_string?.Length ?? 0, new_string?.Length ?? 0, replace_all);
        if (IsContextYamlPath(path))
            return ContextYamlPathRejection;
        if (_guards.CheckRead(path) is { } readErr) return readErr;
        if (_guards.CheckWrite(path) is { } writeErr) return writeErr;
        if (string.IsNullOrEmpty(old_string)) return "Error: old_string must not be empty.";

        var (runner, bare, routeErr) = Route(path);
        if (routeErr is not null) return routeErr;
        var content = await runner!.ReadAsync(bare, startLine: null, lineCount: null, withLineNumbers: false, ct);
        if (content.StartsWith("Error", StringComparison.Ordinal)) return content;

        // A null new_string is a deletion of old_string — treat it as empty.
        var (newContent, count, error) = ExactTextEdit.Apply(content, old_string, new_string ?? string.Empty, replace_all, path);
        if (error is not null) return $"Error: {error}";
        var result = await runner.WriteAsync(bare, newContent, ct);
        if (!result.StartsWith("Error", StringComparison.Ordinal))
            RecordChange(path, newContent);
        return replace_all
            ? $"{result}\nReplaced {count} occurrence(s)."
            : result;
    }

    [Description("Atomically applies multiple text edits to a single file. All edits succeed or none apply. Useful for a refactor or rename across one file in one round-trip. With dry_run=true, returns a per-edit summary and writes nothing.")]
    public async Task<string> MultiEdit(
        [Description("Path of the file to edit, from the repository root.")] string path,
        [Description("Ordered list of edits to apply. Each edit is {old_string, new_string, replace_all (optional, default false)}.")] IReadOnlyList<MultiEditOp> edits,
        [Description("When true, simulate the edits and return a summary without writing.")] bool dry_run = false,
        CancellationToken ct = default)
    {
        _logger?.LogInformation("tool_call: MultiEdit path={Path} edits={Count} dry_run={Dry}", path, edits?.Count ?? 0, dry_run);
        if (edits is null || edits.Count == 0) return "Error: edits must contain at least one entry.";
        if (IsContextYamlPath(path))
            return ContextYamlPathRejection;
        if (_guards.CheckRead(path) is { } readErr) return readErr;
        if (_guards.CheckWrite(path) is { } writeErr) return writeErr;

        var (runner, bare, routeErr) = Route(path);
        if (routeErr is not null) return routeErr;
        var content = await runner!.ReadAsync(bare, startLine: null, lineCount: null, withLineNumbers: false, ct);
        if (content.StartsWith("Error", StringComparison.Ordinal)) return content;

        var summary = new StringBuilder();
        for (var i = 0; i < edits.Count; i++)
        {
            var op = edits[i];
            if (string.IsNullOrEmpty(op.old_string)) return $"Error: edit #{i + 1} old_string must not be empty.";
            var (next, count, err) = ExactTextEdit.Apply(content, op.old_string, op.new_string ?? string.Empty, op.replace_all, path);
            if (err is not null) return $"Error in edit #{i + 1}: {err}";
            summary.AppendLine($"edit #{i + 1}: {count} replacement(s)");
            content = next;
        }

        if (dry_run) return $"dry_run: would apply {edits.Count} edit(s) to {path}\n{summary}";

        var result = await runner.WriteAsync(bare, content, ct);
        if (!result.StartsWith("Error", StringComparison.Ordinal))
            RecordChange(path, content);
        return $"{result}\nApplied {edits.Count} edit(s).\n{summary}";
    }

    /// <summary>Per-edit operation for <see cref="MultiEdit"/>. Flat record so the
    /// generated JSON schema is OpenAI-strict-mode safe and Ollama-friendly.</summary>
    public sealed record MultiEditOp(
        [property: Description("Exact string to find.")] string old_string,
        [property: Description("Replacement string.")] string new_string,
        [property: Description("When true, replace every occurrence in this step. Default false.")] bool replace_all = false);

    [Description("Sends an HTTP request from inside the sandbox and returns response status, headers, and body. Use for live API probing (anonymous endpoint behaviour, malformed-payload response codes, header inspection). For reading documentation pages, p0154 ships web_fetch.")]
    public async Task<string> HttpRequest(
        [Description("HTTP method: GET, POST, PUT, PATCH, DELETE, HEAD, OPTIONS.")] string method,
        [Description("Absolute http:// or https:// URL.")] string url,
        [Description("Optional request body for POST/PUT/PATCH.")] string? body = null,
        [Description("Optional request headers, one per line: 'Authorization: Bearer xyz\\nContent-Type: application/json'.")] string? headers = null,
        [Description("Optional connection timeout in seconds (default 15, max 60).")] int? timeout_seconds = null,
        CancellationToken ct = default)
    {
        _logger?.LogInformation("tool_call: HttpRequest {Method} {Url} body_len={BodyLen}", method, url, body?.Length ?? 0);
        var clampedTimeout = Math.Clamp(timeout_seconds ?? 15, 1, 60);
        // 2026-09-22-46ef: the argument list and the reasons it may not be built live in
        // HttpRequestStep; it is sent as a program with its arguments, never as a shell string.
        var (refusal, parts) = HttpRequestStep.Build(method, url, body, headers, clampedTimeout);
        if (refusal is not null) return refusal;
        // HttpRequest is sandbox-agnostic in semantics; dispatch via default repo
        // (repo=null never errors, so the runner is always present).
        var (httpRunner, _) = Resolve(repo: null);
        var run = await httpRunner!.RunProgramAsync(
            HttpRequestStep.Program, parts, clampedTimeout + 5, ct);
        return run.Rendered;
    }

    [Description("Searches a single file for lines matching a regular expression. Use when you already know the file path. context_before / context_after / context (shorthand) include adjacent lines. output_mode: 'content' (default, with line numbers), 'files_with_matches' (just the path), 'count' (matches per file).")]
    public Task<string> GrepInFile(
        [Description("Path of one file, from the repository root.")] string path,
        [Description("Regular expression pattern to search for.")] string pattern,
        [Description("Maximum number of matches to return (default 1000).")] int? head_limit = null,
        [Description("Lines of context before each match (-B). Overridden by 'context' if set.")] int? context_before = null,
        [Description("Lines of context after each match (-A). Overridden by 'context' if set.")] int? context_after = null,
        [Description("Shorthand for context_before + context_after.")] int? context = null,
        [Description("'content' (default), 'files_with_matches', or 'count'.")] string output_mode = "content",
        CancellationToken ct = default)
    {
        _logger?.LogInformation("tool_call: GrepInFile path={Path} pattern={Pattern}", path, pattern);
        if (_guards.CheckRead(path) is { } error) return Task.FromResult(error);
        var (before, after) = ResolveContext(context_before, context_after, context);
        var mode = ParseOutputMode(output_mode);
        var (runner, bare, routeErr) = Route(path);
        if (routeErr is not null) return Task.FromResult(routeErr);
        return runner!.GrepAsync(pattern, bare, glob: null, head_limit, before, after, mode, ct);
    }

    [Description("Searches all files under a directory tree for lines matching a regular expression. Use a glob filter (e.g. '*.cs') to narrow file types. context_before / context_after / context include adjacent lines. output_mode: 'content' (default), 'files_with_matches', or 'count'. NOT exhaustive: it skips " + GrepScope.Summary + ", and it honours the repository's own ignore rules, so no result here proves a string is absent from the checkout.")]
    public Task<string> GrepInTree(
        [Description("Regular expression pattern to search for.")] string pattern,
        [Description("Directory to search under, or one file to search, from the repository root (default '.'); in a design turn 'draft:' searches the draft.")] string root = ".",
        [Description("Optional glob filter for file names (e.g. '*.cs', '**/*.json').")] string? glob = null,
        [Description("Maximum number of matches to return (default 1000).")] int? head_limit = null,
        [Description("Lines of context before each match (-B). Overridden by 'context' if set.")] int? context_before = null,
        [Description("Lines of context after each match (-A). Overridden by 'context' if set.")] int? context_after = null,
        [Description("Shorthand for context_before + context_after.")] int? context = null,
        [Description("'content' (default), 'files_with_matches', or 'count'.")] string output_mode = "content",
        CancellationToken ct = default)
    {
        _logger?.LogInformation("tool_call: GrepInTree pattern={Pattern} root={Root} glob={Glob}", pattern, root, glob);
        if (DraftReader is { } drafted && SpecDialog.Writes.DraftPath.Names(root))
            return Task.FromResult(DraftFileReads.Grep(drafted(), root, pattern, glob, ParseOutputMode(output_mode)));
        if (_guards.CheckRead(root) is { } error) return Task.FromResult(error);
        var (before, after) = ResolveContext(context_before, context_after, context);
        var mode = ParseOutputMode(output_mode);
        var (runner, bareRoot, routeErr) = Route(root);
        if (routeErr is not null) return Task.FromResult(routeErr);
        return runner!.GrepAsync(pattern, bareRoot, glob, head_limit, before, after, mode, ct);
    }

    private static (int? Before, int? After) ResolveContext(int? before, int? after, int? context)
    {
        if (context is { } c && c > 0) return (c, c);
        return (before, after);
    }

    private static GrepOutputMode ParseOutputMode(string mode) => mode?.ToLowerInvariant() switch
    {
        "files_with_matches" => GrepOutputMode.FilesWithMatches,
        "count" => GrepOutputMode.Count,
        _ => GrepOutputMode.Content
    };

    [Description("Runs a shell command (passed to /bin/sh -c) in the named repo's ephemeral sandbox. On multi-repo projects, the `repo` argument is REQUIRED — pick the repo whose toolchain matches what the command needs (e.g. repo='server' for `dotnet test`, repo='client' for `npm test`). On single-repo projects, `repo` is optional and defaults to the one repo. Returns labeled sections: header lines (exit_code, elapsed_ms, truncated) followed by 'stdout:' and 'stderr:' blocks. The sandbox is an isolated, disposable checkout and all work lands as a reviewable branch/PR — run whatever the task needs: build, test, sed, git (incl. git rm), rm/mkdir, curl, scripts.")]
    public Task<string> RunCommand(
        [Description("Shell command to execute (passed to /bin/sh -c).")] string command,
        [Description("Repo whose sandbox runs the command. Required on multi-repo projects; optional on single-repo (defaults to the one repo).")] string? repo = null,
        [Description("Optional timeout in seconds (default 60, max 600). Use for builds and test runs that may exceed the default.")] int? timeout_seconds = null,
        CancellationToken ct = default)
    {
        _logger?.LogInformation("tool_call: RunCommand cmd={Command} repo={Repo} timeout={Timeout}",
            command, repo, timeout_seconds);
        if (_runners.Count > 1 && string.IsNullOrEmpty(repo))
            return Task.FromResult(
                $"Error: `repo` is required on multi-repo projects. " +
                $"Known repos: [{KnownRepoList()}].");
        var (cmdRunner, resolveErr) = Resolve(repo);
        if (resolveErr is not null) return Task.FromResult(resolveErr);
        var key = repo ?? FirstRepoName();
        return Commands.RecordAsync(key, command, async () =>
        {
            if (BeforeCommand is { } before) await before(key, command, cmdRunner!.Sandbox, ct); // 2026-11-26-49d3b
            return await cmdRunner!.RunAsync(command, timeout_seconds, ct);
        });
    }

    private static AIFunction Tool(Delegate impl, string name) =>
        AIFunctionFactory.Create(impl, name: name);

    // 2026-11-18-9c1cd: one tool per job — grep_in_file is grep_in_tree over one file, list_directory is
    // directory_tree's flat form, multi_edit is edit's edits, and http_request leaves the read/write set: run_command
    // reaches the network there. The methods stay for their callers.
    // p0154: deprecated grep / glob / list_files aliases removed alongside the
    // agent-smith-skills 2.6.0 rename. The new tool surface is the only surface.
    // p0353: http_request exposed on its own so surfaces that otherwise get the read-only
    // Discover set (scan / api-security, spec-dialog) can probe a target API with any HTTP
    // method. This is HTTP only — run_command / write stay out of those surfaces.
    public AIFunction HttpRequestTool() => Tool(HttpRequest, "http_request");

    private IEnumerable<AIFunction> ReadOnlySet() =>
    [
        Tool(ReadFile, "read_file"),
        Tool(GrepInTree, "grep_in_tree"),
        Tool(FindFiles, "find_files"),
        Tool(DirectoryTree, "directory_tree"),
        Tool(RunCommand, "run_command"),
        Tool(HttpRequest, "http_request"),
    ];

    private IEnumerable<AIFunction> InvestigatorSet() => ReadOnlySet();

    private IEnumerable<AIFunction> BootstrapSet() =>
    [
        Tool(ReadFile, "read_file"),
        Tool(WriteFile, "write_file"),
        Tool(Edit, "edit"),
        Tool(GrepInTree, "grep_in_tree"),
        Tool(FindFiles, "find_files"),
        Tool(DirectoryTree, "directory_tree"),
        Tool(RunCommand, "run_command"),
    ];

    // p0161d: BootstrapDiscover gets read-only filesystem only. No write_file,
    // no edit / multi_edit, no run_command, no http_request — Discover is a
    // read pass that produces the component list; writes happen in the
    // subsequent BootstrapRound rounds. ask_human is composed at the
    // AgenticToolSurface layer (HumanToolHost), not here.
    private IEnumerable<AIFunction> BootstrapDiscoverSet() =>
    [
        Tool(ReadFile, "read_file"),
        Tool(GrepInTree, "grep_in_tree"),
        Tool(FindFiles, "find_files"),
        Tool(DirectoryTree, "directory_tree"),
    ];

    private IEnumerable<AIFunction> All() => BootstrapSet();
}
