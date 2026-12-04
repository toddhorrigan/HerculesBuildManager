using System.Text;
using HerculesBuildManager.Models;

namespace HerculesBuildManager.Services;

/// <summary>Performs verified backup, deployment, and automatic rollback.</summary>
public sealed class DeploymentService
{
    private readonly FileLogger _log;

    public DeploymentService(FileLogger log) => _log = log;

    /// <summary>
    /// Deploys only verified build output. The current installation is copied and
    /// size-checked first; new files are staged separately; any replacement exception
    /// triggers an automatic rollback from the verified backup.
    /// </summary>
    public string? Deploy(AppSettings settings, string commit, bool sourceUpdated, string logPath)
    {
        ValidateBuildOutput(settings.BuildOutputPath, requireConfiguration: false);
        Directory.CreateDirectory(settings.BackupRoot);

        string? backup = null;
        if (Directory.Exists(settings.InstallRoot) && Directory.EnumerateFileSystemEntries(settings.InstallRoot).Any())
        {
            backup = Path.Combine(settings.BackupRoot, $"Hyperion_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}");
            CopyTree(settings.InstallRoot, backup);
            VerifyEquivalent(settings.InstallRoot, backup);
            _log.Write($"Verified installation backup: {backup}");
        }

        // Stage beside the live installation. Nothing is promoted to InstallRoot until
        // the new tree has the executables and configuration required to run Hercules.
        var staging = settings.InstallRoot + ".new";
        if (Directory.Exists(staging)) Directory.Delete(staging, true);

        CopyTree(settings.BuildOutputPath, staging);

        // The Hyperion build leaves the supplied configuration file in the
        // repository root rather than in msvc.AMD64.bin. Deploy that fresh
        // source-controlled file with the runnable binaries.
        var sourceConfiguration = Path.Combine(settings.RepositoryPath, "hercules.cnf");
        if (!File.Exists(sourceConfiguration))
            throw new FileNotFoundException("The Hyperion source configuration file is missing.", sourceConfiguration);

        var deployedConfiguration = Path.Combine(staging, "hercules.cnf");
        File.Copy(sourceConfiguration, deployedConfiguration, true);
        _log.Write($"Deployed Hyperion configuration: {sourceConfiguration} -> {deployedConfiguration}");

        ValidateBuildOutput(staging, requireConfiguration: true);

        try
        {
            if (Directory.Exists(settings.InstallRoot)) Directory.Delete(settings.InstallRoot, true);
            Directory.Move(staging, settings.InstallRoot);
            WriteBuildInfo(settings.InstallRoot, commit, sourceUpdated, logPath);
            ValidateBuildOutput(settings.InstallRoot, requireConfiguration: true);
            _log.Write($"Deployment verified: {settings.InstallRoot}");
            return backup;
        }
        catch
        {
            _log.Write("Deployment failed. Starting rollback.");
            if (Directory.Exists(settings.InstallRoot)) Directory.Delete(settings.InstallRoot, true);
            if (backup is not null) CopyTree(backup, settings.InstallRoot);
            throw;
        }
    }

    public static IEnumerable<(string Path, DateTime Created, long Size)> GetBackups(string root)
    {
        if (!Directory.Exists(root)) yield break;
        foreach (var dir in Directory.EnumerateDirectories(root).OrderDescending())
            yield return (dir, Directory.GetCreationTime(dir), Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length));
    }

    public static void DeleteBackup(string path, string confirmation)
    {
        if (!string.Equals(confirmation, "DELETE", StringComparison.Ordinal))
            throw new InvalidOperationException("Deletion was not confirmed.");
        Directory.Delete(path, true);
    }

    private static void ValidateBuildOutput(string root, bool requireConfiguration)
    {
        var requiredFiles = requireConfiguration
            ? new[] { "hercules.exe", "herclin.exe", "hercules.cnf" }
            : new[] { "hercules.exe", "herclin.exe" };

        foreach (var file in requiredFiles)
            if (!File.Exists(Path.Combine(root, file)))
                throw new FileNotFoundException($"Required build output is missing: {file}");
    }

    /// <summary>Compares aggregate byte counts as a quick backup completeness check.
    /// This is not a cryptographic comparison; its purpose is to catch an incomplete copy.</summary>
    private static void VerifyEquivalent(string original, string copy)
    {
        var a = Directory.EnumerateFiles(original, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);
        var b = Directory.EnumerateFiles(copy, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);
        if (a != b) throw new IOException("Backup verification failed because total file sizes differ.");
    }

    private static void CopyTree(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var directory in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(destination, Path.GetRelativePath(source, directory)));
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(destination, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, true);
        }
    }

    private static void WriteBuildInfo(string installRoot, string commit, bool updated, string logPath)
    {
        var text = new StringBuilder()
            .AppendLine("Hercules Hyperion Build Information")
            .AppendLine($"Build date: {DateTime.Now:O}")
            .AppendLine($"Git commit: {commit}")
            .AppendLine($"Source updated before build: {updated}")
            .AppendLine("Configuration: Release x64")
            .AppendLine($"HerculesBuildManager: {HerculesService.ProgramVersion}")
            .AppendLine($"Computer: {Environment.MachineName}")
            .AppendLine($"Windows: {Environment.OSVersion}")
            .AppendLine($"64-bit OS: {Environment.Is64BitOperatingSystem}")
            .AppendLine($"Log: {logPath}");
        File.WriteAllText(Path.Combine(installRoot, "HerculesBuildInfo.txt"), text.ToString());
    }
}
