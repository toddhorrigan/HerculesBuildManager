using System.Reflection;
using HerculesBuildManager.Models;

namespace HerculesBuildManager.Services;

/// <summary>
/// Implements the known-good local Hercules procedure recorded on the HP desktop.
/// Every edit is exact-match based; an unexpected upstream file causes a safe stop.
/// </summary>
public sealed class HerculesService
{
    private const string OriginalVSTools = "if /i \"%vstarget%\" == \"amd64\" call \"%VCVARSDIR%\\vcvars64.bat\"";
    private const string PatchedVSTools = "if /i \"%vstarget%\" == \"amd64\" call \"%VCVARSDIR%\\vcvarsall.bat\" x64 -vcvars_ver=14.44";
    private readonly ProcessRunner _runner;
    private readonly FileLogger _log;
    public HerculesService(ProcessRunner runner, FileLogger log) { _runner = runner; _log = log; }

    /// <summary>Classifies vstools.cmd as the exact upstream form, the exact known HBM
    /// patch, missing, or unknown. Unknown content is never modified automatically.</summary>
    public string VSToolsState(string repository)
    {
        var path = Path.Combine(repository, "vstools.cmd");
        if (!File.Exists(path)) return "missing";
        var text = File.ReadAllText(path);
        if (text.Contains(PatchedVSTools, StringComparison.OrdinalIgnoreCase)) return "patched";
        if (text.Contains(OriginalVSTools, StringComparison.OrdinalIgnoreCase)) return "original";
        return "unknown";
    }

    public string CreateTimestampedBackup(string repository)
    {
        var path = Path.Combine(repository, "vstools.cmd");
        if (!File.Exists(path)) throw new FileNotFoundException("vstools.cmd was not found.", path);
        var backup = path + $".backup.{DateTime.Now:yyyyMMdd-HHmmss}";
        File.Copy(path, backup, false);
        _log.Write($"Created timestamped vstools.cmd backup: {backup}");
        return backup;
    }

    /// <summary>Applies only the recorded MSVC 14.44 x64 substitution. HBM first
    /// verifies an exact source line and creates a timestamped backup before writing.</summary>
    public string PatchVSTools(string repository)
    {
        var path = Path.Combine(repository, "vstools.cmd");
        var text = File.ReadAllText(path);
        if (text.Contains(PatchedVSTools, StringComparison.OrdinalIgnoreCase)) return "Already patched.";
        if (!text.Contains(OriginalVSTools, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("vstools.cmd no longer contains the expected original line. No edit was made.");
        var backup = CreateTimestampedBackup(repository);
        File.WriteAllText(path, text.Replace(OriginalVSTools, PatchedVSTools, StringComparison.OrdinalIgnoreCase));
        if (!File.ReadAllText(path).Contains(PatchedVSTools, StringComparison.OrdinalIgnoreCase))
            throw new IOException("The vstools.cmd verification failed after writing.");
        _log.Write($"Backed up vstools.cmd to {backup} and applied the 14.44 x64 line.");
        return backup;
    }

    /// <summary>Sets VS180COMNTOOLS for both this process and the user environment so
    /// the Hercules Visual Studio helper can locate the selected VS 2026 installation.</summary>
    public void SetVsToolsEnvironment(VisualStudioInstance vs)
    {
        var tools = Path.Combine(vs.InstallationPath, "Common7", "Tools");
        Environment.SetEnvironmentVariable("VS180COMNTOOLS", tools, EnvironmentVariableTarget.User);
        Environment.SetEnvironmentVariable("VS180COMNTOOLS", tools, EnvironmentVariableTarget.Process);
        _log.Write($"VS180COMNTOOLS={tools}");
    }

    /// <summary>Runs the same vstools.cmd setup used by the build, then asks cl.exe to
    /// identify itself so HBM can reject an unexpected compiler before rebuilding.</summary>
    public async Task<ProcessResult> VerifyCompilerAsync(string repository) =>
        await _runner.RunAsync("cmd.exe", "/d /s /c \"call vstools.cmd 64 && cl 2>&1\"", repository, live: true);

    public async Task<ProcessResult> BuildAsync(string repository)
    {
        // The solution's Rebuild target reproduces Visual Studio's Release|x64 rebuild from the terminal.
        var solution = Path.Combine(repository, "Hercules_VS2022.sln");
        if (!File.Exists(solution)) return new(-1, "", $"Solution not found: {solution}");
        return await _runner.RunAsync("cmd.exe",
            "/d /s /c \"call vstools.cmd 64 && msbuild Hercules_VS2022.sln /t:Rebuild /m /p:Configuration=Release /p:Platform=x64\"",
            repository, live: true);
    }

    public static bool CompilerIsKnownGood(ProcessResult result) =>
        result.Succeeded && (result.StandardOutput + result.StandardError).Contains("19.44.", StringComparison.OrdinalIgnoreCase);

    public static string ProgramVersion => Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.3";
}
