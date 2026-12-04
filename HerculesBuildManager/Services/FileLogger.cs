using System.Text;

namespace HerculesBuildManager.Services;

/// <summary>
/// Thread-safe plain-text logger.  The log is deliberately independent of console
/// colors so it remains searchable and readable in Notepad.
/// </summary>
public sealed class FileLogger : IDisposable
{
    private readonly StreamWriter _writer;
    private readonly object _gate = new();
    public string Path { get; }

    public FileLogger(string logRoot)
    {
        Directory.CreateDirectory(logRoot);
        Path = System.IO.Path.Combine(logRoot, $"HerculesBuild_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.log");
        _writer = new StreamWriter(Path, false, new UTF8Encoding(false)) { AutoFlush = true };
    }

    public void Write(string message)
    {
        lock (_gate) _writer.WriteLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}  {message}");
    }

    public void Raw(string message)
    {
        lock (_gate) _writer.WriteLine(message);
    }

    public void Dispose() => _writer.Dispose();
}
