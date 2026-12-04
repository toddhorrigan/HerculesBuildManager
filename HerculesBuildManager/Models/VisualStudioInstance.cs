namespace HerculesBuildManager.Models;

/// <summary>Subset of vswhere data needed by HerculesBuildManager.</summary>
public sealed class VisualStudioInstance
{
    public string InstanceId { get; init; } = "";
    public string InstallationName { get; init; } = "";
    public string InstallationPath { get; init; } = "";
    public string InstallationVersion { get; init; } = "";
    public string ProductId { get; init; } = "";
    public bool IsComplete { get; init; }
    public bool IsLaunchable { get; init; }
    public string Edition => ProductId.Split('.').LastOrDefault() ?? "Unknown";
}
