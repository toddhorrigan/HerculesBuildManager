using System.Text.Json;
using HerculesBuildManager.Models;

namespace HerculesBuildManager.Services;

/// <summary>Detects Visual Studio through Microsoft's installed vswhere utility.</summary>
public sealed class VisualStudioService
{
    private readonly ProcessRunner _runner;
    public VisualStudioService(ProcessRunner runner) => _runner = runner;

    public static string VsWherePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
        "Microsoft Visual Studio", "Installer", "vswhere.exe");

    /// <summary>Uses Microsoft's installed vswhere tool to enumerate VS 2026 (18.x)
    /// Community, Professional, or Enterprise instances that HBM knows how to use.</summary>
    public async Task<IReadOnlyList<VisualStudioInstance>> Find2026Async()
    {
        if (!File.Exists(VsWherePath)) return [];
        var result = await _runner.RunAsync(VsWherePath, "-all -prerelease -format json -utf8");
        if (!result.Succeeded || string.IsNullOrWhiteSpace(result.StandardOutput)) return [];
        using var json = JsonDocument.Parse(result.StandardOutput);
        var list = new List<VisualStudioInstance>();
        foreach (var item in json.RootElement.EnumerateArray())
        {
            string Text(string name) => item.TryGetProperty(name, out var p) ? p.GetString() ?? "" : "";
            bool Flag(string name) => item.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.True;
            var version = Text("installationVersion");
            var productId = Text("productId");
            if (!version.StartsWith("18.", StringComparison.OrdinalIgnoreCase)) continue;
            if (!(productId.EndsWith(".Community", StringComparison.OrdinalIgnoreCase) ||
                  productId.EndsWith(".Professional", StringComparison.OrdinalIgnoreCase) ||
                  productId.EndsWith(".Enterprise", StringComparison.OrdinalIgnoreCase))) continue;
            list.Add(new VisualStudioInstance
            {
                InstanceId = Text("instanceId"), InstallationName = Text("installationName"),
                InstallationPath = Text("installationPath"), InstallationVersion = version,
                ProductId = productId, IsComplete = Flag("isComplete"), IsLaunchable = Flag("isLaunchable")
            });
        }
        return list;
    }

    /// <summary>Checks for the MSVC tools tree used by Desktop development with C++.</summary>
    public static bool HasDesktopCpp(VisualStudioInstance vs) =>
        Directory.Exists(Path.Combine(vs.InstallationPath, "VC", "Tools", "MSVC"));

    /// <summary>Finds the specifically recorded 14.44 toolset required by this HBM procedure.</summary>
    public static string? FindToolset1444(VisualStudioInstance vs) =>
        Directory.Exists(Path.Combine(vs.InstallationPath, "VC", "Tools", "MSVC"))
            ? Directory.EnumerateDirectories(Path.Combine(vs.InstallationPath, "VC", "Tools", "MSVC"))
                .FirstOrDefault(p => Path.GetFileName(p).StartsWith("14.44", StringComparison.OrdinalIgnoreCase)) : null;

    public static string? FindWindows11Sdk() {
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Windows Kits", "10", "Include");
        return Directory.Exists(root) ? Directory.EnumerateDirectories(root).OrderDescending().FirstOrDefault() : null;
    }

    public static void OpenInstallerForModify(VisualStudioInstance vs)
    {
        var setup = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft Visual Studio", "Installer", "setup.exe");
        if (!File.Exists(setup)) throw new FileNotFoundException("Visual Studio Installer was not found.", setup);
        ProcessRunner.StartInteractive(setup, $"modify --installPath \"{vs.InstallationPath}\"", elevate: true);
    }
}
