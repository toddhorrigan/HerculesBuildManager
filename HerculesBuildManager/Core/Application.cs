using System.Diagnostics;
using HerculesBuildManager.Models;
using HerculesBuildManager.Services;
using HerculesBuildManager.UI;

namespace HerculesBuildManager.Core;

/// <summary>Coordinates the menu and intentionally delegates real work to services.</summary>
public sealed class Application
{
    private readonly Panel _panel = new();
    private readonly PortableStore _store = new();
    private AppSettings _settings = new();
    private HelpService _help = null!;

    /// <summary>
    /// Starts HBM, loads portable settings, handles interrupted-work recovery,
    /// and keeps returning to the main menu until the user chooses Exit.
    /// The startup checks are kept here so every operation begins from the same
    /// known application state.
    /// </summary>
    public async Task<int> RunAsync(string[] args)
    {
        if (!OperatingSystem.IsWindows())
        {
            Console.Error.WriteLine("HerculesBuildManager runs only on 64-bit Windows.");
            return 2;
        }
        // Initialize the terminal once. The console is intentionally not cleared later,
        // so the user can scroll back and review what HBM has already reported.
        _panel.Initialize();
        _panel.Banner();

        // Settings live beside HBM so the executable remains portable. If no settings
        // file exists, PortableStore returns the standard C:\Hercules defaults.
        _settings = _store.LoadSettings();
        // A saved computer name that differs from the current machine usually means
        // HBM was copied to another PC. Ask before reusing paths that may not exist here.
        if (!string.Equals(_settings.ComputerName, Environment.MachineName, StringComparison.OrdinalIgnoreCase))
        {
            _panel.Header("HBM-MOVED", "0", "STARTUP > MOVED COMPUTER", "PORTABLE SETTINGS");
            _panel.WriteLine($"These settings were last used on {_settings.ComputerName}.");
            if (!_panel.Confirm("Keep the saved folder paths on this computer", "Keep the saved paths and continue.", "Reset all paths to the standard C:\\Hercules defaults.")) _settings = new AppSettings();
            _settings.ComputerName = Environment.MachineName;
            _store.SaveSettings(_settings);
        }
        // Help is loaded after the portable location is established. A leftover
        // checkpoint is reviewed before the menu because it records an operation that
        // may have stopped before HBM reached its normal completion point.
        _help = new HelpService();
        await HandleCheckpointAsync();

        while (true)
        {
            _panel.Header("", "", "", "MAIN MENU");
            _panel.WriteLine("1. Check system prerequisites");
            _panel.WriteLine("2. Build / Rebuild Hercules");
            _panel.WriteLine("3. Review / Delete backups");
            _panel.WriteLine("4. View previous logs");
            _panel.WriteLine("5. Change folder locations");
            _panel.WriteLine();
            _panel.WriteLine("H. Help");
            _panel.WriteLine("X. Exit");
            _panel.WriteLine();
            var option = NormalizeOption(_panel.ReadOption());
            try
            {
                switch (option)
                {
                    case "H": case "HELP": _help.Show(_panel, "main"); break;
                    case "1": case "CHECK": await CheckOnlyAsync(); break;
                    case "2": case "BUILD": case "REBUILD": await BuildAsync(); break;
                    case "3": case "BACKUP": case "BACKUPS": Backups(); break;
                    case "4": case "LOG": case "LOGS": Logs(); break;
                    case "5": case "SETTING": case "SETTINGS": Settings(); break;
                    case "RETURN": break;
                    case "X": case "EXIT": case "END": return 0;
                    default: _panel.WriteColor("Enter 1-5, H for Help, or X to Exit.", ConsoleColor.Yellow); Pause(); break;
                }
            }
            catch (Exception ex)
            {
                _panel.WriteColor("ERROR: " + ex.Message, ConsoleColor.Red);
                Pause();
            }
        }
    }

    /// <summary>
    /// Performs the same prerequisite inspection used by a real build, but deliberately
    /// does not clone, update, patch, compile, deploy, or delete anything. A log is
    /// still written so the user has a permanent record of what HBM found.
    /// </summary>
    private async Task CheckOnlyAsync()
    {
        using var log = new FileLogger(_settings.LogRoot);
        var services = CreateServices(log);
        _panel.Header("", "", "", "SYSTEM PREREQUISITE CHECK");
        _panel.WriteLine("Checking this computer...");
        _panel.WriteLine();
        var check = await services.Prerequisites.CheckAsync(_settings);
        for (var i = 0; i < check.Results.Count; i++) { _panel.Result(i + 1, check.Results[i]); log.Write($"CHECK {check.Results[i].Name}: {check.Results[i].State} - {check.Results[i].Detail}"); }
        _panel.WriteLine();
        if (check.Results.Any(r => r.State == CheckState.Fail))
            _panel.WriteColor("One or more required prerequisites failed.", ConsoleColor.Red);
        else if (check.Results.Any(r => r.State == CheckState.Warning))
            _panel.WriteColor("Prerequisite check completed with warnings.", ConsoleColor.Yellow);
        else
            _panel.WriteColor("All required prerequisites passed.", ConsoleColor.Green);
        _panel.WriteLine("CHECK ONLY made no changes.");
        _panel.WriteLine("Log: " + log.Path); Pause();
    }

    /// <summary>
    /// Executes the guarded Hercules build workflow. Each potentially destructive or
    /// environment-changing step is preceded by verification and, where appropriate,
    /// explicit user confirmation. The checkpoint records the last major stage.
    /// </summary>
    private async Task BuildAsync()
    {
        using var log = new FileLogger(_settings.LogRoot);
        var s = CreateServices(log);
        var checkpoint = new Checkpoint { Operation = "Build", Stage = "Prerequisites", LogPath = log.Path };
        _store.SaveCheckpoint(checkpoint);
        _panel.Header("", "", "", "BUILD / REBUILD HERCULES");
        // Never begin source or installation changes until the machine passes the same
        // prerequisite checks available from menu option 1.
        var check = await s.Prerequisites.CheckAsync(_settings);
        for (var i = 0; i < check.Results.Count; i++) _panel.Result(i + 1, check.Results[i]);
        if (check.Vs is null || check.Git is null || check.Results.Any(r => r.State == CheckState.Fail))
        {
            if (check.Vs is not null && _panel.Confirm("Open Visual Studio Installer to add missing components", "Open the official installer so missing components can be added.", "Do not open the installer; stop this build attempt."))
                VisualStudioService.OpenInstallerForModify(check.Vs);
            _panel.WriteColor("Build stopped. Correct failed prerequisites, then run again.", ConsoleColor.Red);
            log.Write("FINAL RESULT: PREREQUISITE FAILURE"); Pause(); return;
        }

        // The source root itself is safe to create. Cloning is different, so HBM asks
        // before creating a new Hyperion repository when one is not already present.
        Directory.CreateDirectory(_settings.SourceRoot);
        if (!Directory.Exists(_settings.RepositoryPath))
        {
            if (!_panel.Confirm($"Clone Hyperion into {_settings.RepositoryPath}", "Create the source folder and clone the official Hyperion repository.", "Do not clone; stop this build attempt.")) return;
            checkpoint.Stage = "Cloning source"; checkpoint.Updated = DateTimeOffset.Now; _store.SaveCheckpoint(checkpoint);
            var clone = await s.Git.CloneAsync(check.Git, _settings.SourceRoot);
            if (!clone.Succeeded) throw new InvalidOperationException("Git clone failed. See the log.");
        }

        // Inspect Git before pulling. Known HBM artifacts can be handled safely, but an
        // unfamiliar tracked change stops the build rather than risking someone else's work.
        var status = await s.Git.StatusAsync(check.Git, _settings.RepositoryPath);
        if (!status.Succeeded) throw new InvalidOperationException("git status failed.");
        if (!string.IsNullOrWhiteSpace(status.StandardOutput))
        {
            var lines = status.StandardOutput.Split(['\r','\n'], StringSplitOptions.RemoveEmptyEntries);
            var unknownTracked = lines.Where(line => !line.StartsWith("??", StringComparison.Ordinal) &&
                !line.Contains("vstools.cmd", StringComparison.OrdinalIgnoreCase)).ToList();
            var untracked = lines.Where(line => line.StartsWith("??", StringComparison.Ordinal)).ToList();

            _panel.WriteColor("LOCAL SOURCE CHANGES DETECTED", ConsoleColor.Yellow);
            foreach (var line in lines)
            {
                var path = line.Length > 3 ? line[3..].Trim() : line;
                if (line.StartsWith("??", StringComparison.Ordinal))
                {
                    var full = Path.Combine(_settings.RepositoryPath, path);
                    var detail = File.Exists(full) ? $"{new FileInfo(full).Length:N0} bytes" : "untracked";
                    var label = path.Contains("vstools.cmd.backup", StringComparison.OrdinalIgnoreCase) ? "recognized backup" : detail;
                    _panel.WriteLine($"  UNTRACKED  {path}  [{label}]");
                }
                else if (path.Equals("vstools.cmd", StringComparison.OrdinalIgnoreCase))
                    _panel.WriteLine("  MODIFIED   vstools.cmd  [recognized build modification]");
                else
                    _panel.WriteColor($"  TRACKED    {path}  [not recognized]", ConsoleColor.Red);
            }
            if (unknownTracked.Count > 0)
                throw new InvalidOperationException("Unrecognized tracked source changes were found. No update or build was attempted.");
            if (untracked.Count > 0 && !_panel.Confirm("Continue", "Continue and leave every untracked file exactly as it is.", "Stop the build without changing the untracked files.")) return;
        }

        var updated = false;
        if (_panel.Confirm("Download the newest Hyperion source", "Run git pull before building and preserve the recognized local change.", "Do not update; build the source currently on this computer."))
        {
            // Preserve a recognized local vstools.cmd before restoring the tracked file.
            // This allows a fast-forward pull without discarding the known-good local work.
            var hadKnownPatch = s.Hercules.VSToolsState(_settings.RepositoryPath) == "patched";
            if (hadKnownPatch)
            {
                s.Hercules.CreateTimestampedBackup(_settings.RepositoryPath);
                var restore = await s.Git.RestoreFileAsync(check.Git, _settings.RepositoryPath, "vstools.cmd");
                if (!restore.Succeeded) throw new InvalidOperationException("Could not temporarily restore vstools.cmd before git pull.");
            }
            var pull = await s.Git.PullAsync(check.Git, _settings.RepositoryPath);
            if (!pull.Succeeded) throw new InvalidOperationException("git pull failed. See the log.");
            updated = true;
        }

        // Point the Hercules helper script at the detected Visual Studio installation,
        // then verify that vstools.cmd is either pristine or exactly the known HBM patch.
        s.Hercules.SetVsToolsEnvironment(check.Vs);
        var state = s.Hercules.VSToolsState(_settings.RepositoryPath);
        if (state == "original")
        {
            _panel.WriteLine("The known-good 14.44 x64 change is not present in vstools.cmd.");
            if (!_panel.Confirm("Apply the known-good vstools.cmd change", "Create a timestamped backup, apply the MSVC 14.44 x64 change, and verify it.", "Do not modify vstools.cmd; stop this build attempt.")) return;
            s.Hercules.PatchVSTools(_settings.RepositoryPath);
        }
        else if (state != "patched") throw new InvalidOperationException("vstools.cmd is missing or has an unknown structure. No edit was made.");

        checkpoint.Stage = "Compiler verification"; checkpoint.Updated = DateTimeOffset.Now; _store.SaveCheckpoint(checkpoint);
        // Confirm the compiler selected by vstools.cmd before compiling anything. This
        // prevents an unexpected MSVC toolset from silently producing a different build.
        var compiler = await s.Hercules.VerifyCompilerAsync(_settings.RepositoryPath);
        if (!HerculesService.CompilerIsKnownGood(compiler)) throw new InvalidOperationException("Compiler verification did not report MSVC 19.44.x.");

        _panel.WriteLine(); _panel.WriteLine("PLAN: Rebuild Hercules_VS2022.sln as Release x64, then verify,");
        _panel.WriteLine("back up the working installation, deploy, and roll back if deployment fails.");
        if (!_panel.Confirm("Proceed with the Release x64 build", "Start the build, then back up and deploy only if it succeeds.", "Do not build; return without changing the installed Hercules copy.")) return;
        checkpoint.Stage = "Building Release x64"; checkpoint.Updated = DateTimeOffset.Now; _store.SaveCheckpoint(checkpoint);
        // The actual rebuild is allowed only after the user sees the plan and approves it.
        // Build output remains live in the terminal and is also captured in the log.
        var build = await s.Hercules.BuildAsync(_settings.RepositoryPath);
        _panel.WriteLine(); _panel.WriteLine("Build output has ended. Press any key to continue."); Console.ReadKey(true);
        if (!build.Succeeded) throw new InvalidOperationException("The Hercules build failed. See the complete log.");

        var commit = await s.Git.CommitAsync(check.Git, _settings.RepositoryPath);
        if (!commit.Succeeded) throw new InvalidOperationException("Could not record the Git commit.");
        checkpoint.Stage = "Backup and deployment"; checkpoint.Updated = DateTimeOffset.Now; _store.SaveCheckpoint(checkpoint);
        // Deployment performs its own validation, backs up the current installation,
        // stages the new files, and rolls back from the verified backup if replacement fails.
        var backup = s.Deployment.Deploy(_settings, commit.StandardOutput.Trim(), updated, log.Path);
        log.Write("FINAL RESULT: SUCCESS");
        log.Write($"Git commit: {commit.StandardOutput.Trim()}");
        log.Write($"Installation: {_settings.InstallRoot}");
        log.Write($"Backup: {backup ?? "No prior installation"}");
        _store.DeleteCheckpoint();
        _panel.WriteColor("BUILD SUCCESSFUL", ConsoleColor.Green);
        _panel.WriteLine("Installation: " + _settings.InstallRoot);
        _panel.WriteLine("Backup:       " + (backup ?? "No prior installation"));
        _panel.WriteLine("Source:       " + _settings.RepositoryPath);
        _panel.WriteLine("Log:          " + log.Path);
        if (_panel.Confirm("Open the log in Notepad", "Open the completed build log now.", "Leave the log closed and continue.")) ProcessRunner.StartInteractive("notepad.exe", $"\"{log.Path}\"");
        Pause();
    }

    /// <summary>Lists existing installation backups and requires two deliberate
    /// confirmations before a selected backup can be permanently deleted.</summary>
    private void Backups()
    {
        _panel.Header("", "", "", "BACKUP MANAGEMENT");
        var list = DeploymentService.GetBackups(_settings.BackupRoot).ToList();
        if (list.Count == 0) { _panel.WriteLine("No backups were found."); Pause(); return; }
        for (var i = 0; i < list.Count; i++) _panel.WriteLine($"{i + 1,2}. {Path.GetFileName(list[i].Path),-31} {list[i].Size / 1024d / 1024d,8:N1} MB");
        _panel.WriteLine(); _panel.WriteLine("Type a backup number to inspect, or press Enter to return.");
        var value = _panel.Prompt();
        if (!int.TryParse(value, out var n) || n < 1 || n > list.Count) return;
        var selected = list[n - 1];
        _panel.WriteLine(selected.Path); _panel.WriteLine($"Created: {selected.Created:G}   Size: {selected.Size / 1024d / 1024d:N1} MB");
        if (_panel.Confirm("Permanently delete this specific backup", "Proceed to the separate DELETE confirmation.", "Keep this backup unchanged."))
        {
            _panel.WriteColor("Type DELETE exactly to confirm: ", ConsoleColor.Red, false);
            DeploymentService.DeleteBackup(selected.Path, Console.ReadLine() ?? "");
        }
    }

    /// <summary>Shows recent HBM log files and opens the selected log in Notepad.</summary>
    private void Logs()
    {
        _panel.Header("", "", "", "BUILD LOGS");
        Directory.CreateDirectory(_settings.LogRoot);
        var logs = Directory.EnumerateFiles(_settings.LogRoot, "*.log").OrderDescending().Take(20).ToList();
        for (var i = 0; i < logs.Count; i++) _panel.WriteLine($"{i + 1,2}. {Path.GetFileName(logs[i])}");
        var value = _panel.Prompt("OPEN NUMBER ===>");
        if (int.TryParse(value, out var n) && n >= 1 && n <= logs.Count) ProcessRunner.StartInteractive("notepad.exe", $"\"{logs[n - 1]}\"");
    }

    /// <summary>
    /// Changes paths used by future HBM operations. This routine only saves setting
    /// values; it does not move, rename, or delete any existing Hercules directories.
    /// </summary>
    private void Settings()
    {
        _panel.Header("", "", "", "FOLDER LOCATIONS");
        _panel.WriteColor("CAUTION", ConsoleColor.Yellow);
        _panel.WriteColor("Changing these locations affects future HBM operations.", ConsoleColor.Yellow);
        _panel.WriteColor("It does not move files or folders that already exist.", ConsoleColor.Yellow);
        _panel.WriteLine();
        _panel.WriteLine("Press Enter to keep the current location.");
        _settings.SourceRoot = AskPath("Source root", _settings.SourceRoot);
        _settings.InstallRoot = AskPath("Install root", _settings.InstallRoot);
        _settings.LogRoot = AskPath("Log root", _settings.LogRoot);
        _settings.BackupRoot = AskPath("Backup root", _settings.BackupRoot);
        _settings.ComputerName = Environment.MachineName;
        _store.SaveSettings(_settings);
        _panel.WriteColor("Portable settings saved beside the program.", ConsoleColor.Green); Pause();
    }

    private string AskPath(string name, string current) { _panel.WriteLine($"{name}: {current}"); var value = _panel.Prompt("NEW PATH ===>"); return string.IsNullOrWhiteSpace(value) ? current : value; }

    /// <summary>
    /// Reports a checkpoint left by an earlier interrupted operation. HBM never resumes
    /// a mutation blindly; normal safety checks run again on the next build attempt.
    /// </summary>
    private async Task HandleCheckpointAsync()
    {
        var cp = _store.LoadCheckpoint();
        if (cp is null) return;
        _panel.Header("HBM-RESUME", "R", "STARTUP > RECOVERY", "PREVIOUS OPERATION");
        _panel.WriteLine($"Operation: {cp.Operation}"); _panel.WriteLine($"Last stage: {cp.Stage}"); _panel.WriteLine($"Updated:   {cp.Updated:G}");
        _panel.WriteLine("Safety checks are always rerun; HBM never blindly resumes a mutation.");
        if (!_panel.Confirm("Keep this checkpoint for the next build attempt", "Retain the recovery record for the next run.", "Delete the checkpoint and start the next run fresh.")) _store.DeleteCheckpoint();
        await Task.CompletedTask;
    }

    /// <summary>Creates one set of collaborating services that share the current log,
    /// keeping command execution and its diagnostic record together for this operation.</summary>
    private (PrerequisiteService Prerequisites, GitService Git, HerculesService Hercules, DeploymentService Deployment) CreateServices(FileLogger log)
    {
        var runner = new ProcessRunner(log); var git = new GitService(runner); var vs = new VisualStudioService(runner);
        return (new PrerequisiteService(vs, git), git, new HerculesService(runner, log), new DeploymentService(log));
    }

    /// <summary>Normalizes menu input so numbers and readable command aliases such as
    /// CHECK, BUILD, LOGS, and EXIT can use the same dispatch logic.</summary>
    private static string NormalizeOption(string value)
    {
        var option = value.Trim().ToUpperInvariant();
        if (option.StartsWith('=')) option = option[1..];
        // At the main menu, a dotted jump begins with the requested main option.
        if (option.Contains('.')) option = option.Split('.')[0];
        return option;
    }

    private static void Pause() { Console.WriteLine(); Console.Write("Press any key to return to the Main Menu..."); Console.ReadKey(true); Console.WriteLine(); }
}
