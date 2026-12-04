namespace HerculesBuildManager.Services;

/// <summary>Contains all Git operations so repository mutations are easy to audit.</summary>
public sealed class GitService
{
    private readonly ProcessRunner _runner;
    public GitService(ProcessRunner runner) => _runner = runner;

    /// <summary>Finds Git on PATH first, then checks the normal Git for Windows location.
    /// Returning the full executable path keeps later Git calls independent of PATH changes.</summary>
    public async Task<string?> LocateAsync()
    {
        var probe = await _runner.RunAsync("where.exe", "git.exe");
        if (probe.Succeeded) return probe.StandardOutput.Split(['\r','\n'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        var known = @"C:\Program Files\Git\cmd\git.exe";
        return File.Exists(known) ? known : null;
    }

    public Task<ProcessResult> StatusAsync(string git, string repository) =>
        _runner.RunAsync(git, "status --porcelain=v1", repository);
    public Task<ProcessResult> CommitAsync(string git, string repository) =>
        _runner.RunAsync(git, "rev-parse HEAD", repository);
    public Task<ProcessResult> RestoreFileAsync(string git, string repository, string relativePath) =>
        _runner.RunAsync(git, $"checkout -- \"{relativePath}\"", repository);
    // Fast-forward-only is intentional. HBM must not create an automatic merge commit
    // when bringing the local Hyperion source up to date.
    public Task<ProcessResult> PullAsync(string git, string repository) =>
        _runner.RunAsync(git, "pull --ff-only", repository, live: true);
    public Task<ProcessResult> CloneAsync(string git, string sourceRoot) =>
        _runner.RunAsync(git, "clone https://github.com/SDL-Hercules-390/hyperion.git hyperion", sourceRoot, live: true);
}
