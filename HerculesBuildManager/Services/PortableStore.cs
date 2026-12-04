using System.Text.Json;
using HerculesBuildManager.Models;

namespace HerculesBuildManager.Services;

/// <summary>Reads and writes portable JSON files beside the executable.</summary>
public sealed class PortableStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    public string BaseDirectory { get; } = AppContext.BaseDirectory;
    public string SettingsPath => Path.Combine(BaseDirectory, "settings.json");
    public string CheckpointPath => Path.Combine(BaseDirectory, "checkpoint.json");

    /// <summary>Loads portable settings. Missing or unreadable settings deliberately
    /// fall back to safe standard defaults instead of preventing HBM from starting.</summary>
    public AppSettings LoadSettings()
    {
        if (!File.Exists(SettingsPath)) return new AppSettings();
        try { return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsPath), JsonOptions) ?? new AppSettings(); }
        catch { return new AppSettings(); }
    }

    /// <summary>Persists only HBM path/computer settings; no passwords are stored here.</summary>
    public void SaveSettings(AppSettings settings) => File.WriteAllText(SettingsPath, JsonSerializer.Serialize(settings, JsonOptions));
    public Checkpoint? LoadCheckpoint() => File.Exists(CheckpointPath)
        ? JsonSerializer.Deserialize<Checkpoint>(File.ReadAllText(CheckpointPath), JsonOptions) : null;
    public void SaveCheckpoint(Checkpoint value) => File.WriteAllText(CheckpointPath, JsonSerializer.Serialize(value, JsonOptions));
    public void DeleteCheckpoint() { if (File.Exists(CheckpointPath)) File.Delete(CheckpointPath); }
}
