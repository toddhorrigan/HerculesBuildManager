using System.Diagnostics;

namespace HerculesBuildManager.Services;

public sealed record ProcessResult(int ExitCode, string StandardOutput, string StandardError)
{
    public bool Succeeded => ExitCode == 0;
}

/// <summary>Executes external tools without invoking a shell unless explicitly requested.</summary>
public sealed class ProcessRunner
{
    private readonly FileLogger _log;
    public ProcessRunner(FileLogger log) => _log = log;

    /// <summary>Runs a child process while capturing stdout/stderr into both the returned
    /// result and the HBM log. With live=true the same output is echoed to the terminal.</summary>
    public async Task<ProcessResult> RunAsync(string file, string arguments, string? workingDirectory = null,
        bool live = false, CancellationToken cancellationToken = default)
    {
        _log.Write($"COMMAND: {file} {arguments}");
        var start = new ProcessStartInfo(file, arguments)
        {
            WorkingDirectory = workingDirectory ?? Environment.CurrentDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = !live
        };
        using var process = new Process { StartInfo = start, EnableRaisingEvents = true };
        var stdout = new List<string>();
        var stderr = new List<string>();
        process.OutputDataReceived += (_, e) => { if (e.Data is null) return; stdout.Add(e.Data); _log.Raw(e.Data); if (live) Console.WriteLine(e.Data); };
        process.ErrorDataReceived += (_, e) => { if (e.Data is null) return; stderr.Add(e.Data); _log.Raw(e.Data); if (live) { Console.ForegroundColor = ConsoleColor.Red; Console.WriteLine(e.Data); Console.ResetColor(); } };
        try
        {
            if (!process.Start()) return new(-1, "", "Process did not start.");
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            await process.WaitForExitAsync(cancellationToken);
            _log.Write($"EXIT CODE: {process.ExitCode}");
            return new(process.ExitCode, string.Join(Environment.NewLine, stdout), string.Join(Environment.NewLine, stderr));
        }
        catch (Exception ex)
        {
            _log.Write($"PROCESS ERROR: {ex}");
            return new(-1, string.Join(Environment.NewLine, stdout), ex.Message);
        }
    }

    /// <summary>Starts an interactive Windows application. Elevation is requested only
    /// when the caller explicitly asks for it, such as opening Visual Studio Installer.</summary>
    public static void StartInteractive(string file, string arguments = "", bool elevate = false)
    {
        Process.Start(new ProcessStartInfo(file, arguments)
        {
            UseShellExecute = true,
            Verb = elevate ? "runas" : "open"
        });
    }
}
