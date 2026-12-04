using System.Runtime.InteropServices;
using HerculesBuildManager.Models;

namespace HerculesBuildManager.Services;

/// <summary>Runs non-destructive checks used by both Check Only and Build modes.</summary>
public sealed class PrerequisiteService
{
    private readonly VisualStudioService _visualStudio;
    private readonly GitService _git;
    public PrerequisiteService(VisualStudioService visualStudio, GitService git) { _visualStudio = visualStudio; _git = git; }

    /// <summary>
    /// Performs read-only discovery of the Windows/Visual Studio/Git/build environment.
    /// The returned Visual Studio and Git paths are reused by Build so detection and
    /// execution are based on the same discovered tools.
    /// </summary>
    public async Task<(List<CheckResult> Results, VisualStudioInstance? Vs, string? Git)> CheckAsync(AppSettings settings)
    {
        var results = new List<CheckResult>();
        if (!OperatingSystem.IsWindows()) results.Add(new("Windows", CheckState.Fail, "This utility builds the Windows MSVC version of Hercules."));
        else results.Add(new("Windows", Environment.Is64BitOperatingSystem ? CheckState.Pass : CheckState.Fail,
            RuntimeInformation.OSDescription + (Environment.Is64BitOperatingSystem ? " (64-bit)" : " (not 64-bit)")));

        var instances = await _visualStudio.Find2026Async();
        var vs = instances.FirstOrDefault(v => v.IsComplete && v.IsLaunchable) ?? instances.FirstOrDefault();
        results.Add(vs is null
            ? new("Visual Studio 2026", CheckState.Fail, "Community, Professional, or Enterprise version 18.x was not found.")
            : new("Visual Studio 2026", CheckState.Pass, $"{vs.Edition} {vs.InstallationVersion} at {vs.InstallationPath}"));

        if (vs is not null)
        {
            results.Add(VisualStudioService.HasDesktopCpp(vs)
                ? new("Desktop development with C++", CheckState.Pass, "MSVC tools directory found.")
                : new("Desktop development with C++", CheckState.Fail, "C++ tools were not found."));
            var toolset = VisualStudioService.FindToolset1444(vs);
            results.Add(toolset is null
                ? new("MSVC 14.44", CheckState.Fail, "The known-good 14.44 toolset was not found.")
                : new("MSVC 14.44", CheckState.Pass, toolset));
        }
        else
        {
            results.Add(new("Desktop development with C++", CheckState.Fail, "Cannot check without Visual Studio 2026."));
            results.Add(new("MSVC 14.44", CheckState.Fail, "Cannot check without Visual Studio 2026."));
        }

        var sdk = VisualStudioService.FindWindows11Sdk();
        results.Add(sdk is null ? new("Windows SDK", CheckState.Fail, "No Windows SDK include directory was found.")
            : new("Windows SDK", CheckState.Pass, sdk));

        var git = await _git.LocateAsync();
        results.Add(git is null ? new("Git for Windows", CheckState.Fail, "git.exe was not found.")
            : new("Git for Windows", CheckState.Pass, git));

        var root = Path.GetPathRoot(settings.SourceRoot) ?? @"C:\";
        if (Directory.Exists(root))
        {
            var free = new DriveInfo(root).AvailableFreeSpace;
            results.Add(new("Disk space", free >= 2L * 1024 * 1024 * 1024 ? CheckState.Pass : CheckState.Fail,
                $"{free / 1024d / 1024d / 1024d:N1} GB free on {root}"));
        }
        return (results, vs, git);
    }
}
