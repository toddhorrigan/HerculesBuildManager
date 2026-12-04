namespace HerculesBuildManager.Models;

/// <summary>Portable, non-secret settings stored beside the executable.</summary>
public sealed class AppSettings
{
    public string ComputerName { get; set; } = Environment.MachineName;
    // These defaults make a first run usable without configuration. Changing the values
    // affects future operations only; HBM does not move existing directories.
    public string SourceRoot { get; set; } = @"C:\Hercules\Source";
    public string InstallRoot { get; set; } = @"C:\Hercules\Hyperion";
    public string LogRoot { get; set; } = @"C:\Hercules\Logs";
    public string BackupRoot { get; set; } = @"C:\Hercules\Backups";

    public string RepositoryPath => Path.Combine(SourceRoot, "hyperion");
    public string BuildOutputPath => Path.Combine(RepositoryPath, "msvc.AMD64.bin");
}
