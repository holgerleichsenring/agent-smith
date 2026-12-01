using System.Text;
using AgentSmith.Application.Services.Pocs.Commit;
using AgentSmith.Contracts.Sandbox;
using Microsoft.Extensions.Logging;

namespace AgentSmith.Application.Services.Pocs.Transfer;

/// <summary>
/// 2026-12-01-bfd2a: reads a transferred folder back from its work tree, for the conversation's set. A folder with more
/// files than a set holds (<see cref="ReferenceSetLimits.MaxFiles"/>) is not read at all; a file holding a NUL byte —
/// git's own binary rule — or one the sandbox does not read is named as left out. Paths are relative to the folder and
/// listed NUL-separated, so no name is quoted. The code already landed when this runs, so a listing that fails is a note
/// (<see cref="PocTransferRead.NotRead"/>), never a failed transfer.
/// </summary>
public sealed class PocTransferFiles(PocGit git, ISandboxFileReaderFactory readers, ILogger<PocTransferFiles> logger)
{
    public async Task<PocTransferRead> ReadAsync(ISandbox sandbox, string folder, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        string listed;
        try
        {
            listed = await git.RunAsync(sandbox, $"Listing '{folder}'", ["ls-files", "-z", "--", folder], ct);
        }
        catch (InvalidOperationException ex)
        {
            logger.LogWarning(ex, "The transferred folder {Folder} could not be listed for the conversation", folder);
            return new([], [], $"the folder could not be listed: {ex.Message}");
        }
        var paths = listed.Split('\0', StringSplitOptions.RemoveEmptyEntries);
        if (paths.Length > ReferenceSetLimits.MaxFiles)
            return new([], [], $"the folder holds {paths.Length} files, more than a conversation's set takes ({ReferenceSetLimits.MaxFiles})");
        return await ReadEachAsync(readers.Create(sandbox), folder.TrimEnd('/').Length + 1, paths, ct);
    }

    private static async Task<PocTransferRead> ReadEachAsync(ISandboxFileReader reader, int prefix, string[] paths, CancellationToken ct)
    {
        var (files, leftOut) = (new List<ReferenceSetFile>(), new List<string>());
        foreach (var path in paths)
        {
            var text = await reader.TryReadAsync(path, ct);
            if (text is null || text.Contains('\0')) leftOut.Add(path[prefix..]);
            else files.Add(new ReferenceSetFile(path[prefix..], Encoding.UTF8.GetBytes(text)));
        }
        return new(files, leftOut, null);
    }
}
