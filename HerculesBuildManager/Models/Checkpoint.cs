namespace HerculesBuildManager.Models;

/// <summary>Small recovery record retained after a pause or failure.</summary>
public sealed class Checkpoint
{
    // A checkpoint describes where an operation last reached. It is not a command to
    // resume blindly; startup reports it and the normal safety checks run again.
    public string ComputerName { get; set; } = Environment.MachineName;
    public DateTimeOffset Updated { get; set; } = DateTimeOffset.Now;
    public string Operation { get; set; } = "None";
    public string Stage { get; set; } = "Not started";
    public string? LogPath { get; set; }
}
