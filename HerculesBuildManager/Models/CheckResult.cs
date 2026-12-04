namespace HerculesBuildManager.Models;

public enum CheckState { Pass, Warning, Fail }

/// <summary>One prerequisite result suitable for the screen and final log.</summary>
public sealed record CheckResult(string Name, CheckState State, string Detail);
