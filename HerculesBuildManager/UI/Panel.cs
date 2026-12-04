using HerculesBuildManager.Models;

namespace HerculesBuildManager.UI;

/// <summary>Clean, scrolling terminal UI for Hercules Build Manager.</summary>
public sealed class Panel
{
    /// <summary>Sets terminal encoding and base colors once. No screen clearing is done,
    /// preserving a scrollable history of checks, prompts, build output, and results.</summary>
    public void Initialize()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Console.BackgroundColor = ConsoleColor.Black;
        Console.ForegroundColor = ConsoleColor.Gray;
    }

    /// <summary>Prints the program identity once at startup rather than repeating it with every menu.</summary>
    public void Banner()
    {
        WriteColor($"Hercules Build Manager {Services.HerculesService.ProgramVersion}", ConsoleColor.Cyan);
        WriteColor("Copyright (C) 2027 Tatertodd (R)", ConsoleColor.Green);
        WriteColor("imTatertodd@gmail.com", ConsoleColor.Green);
        Console.WriteLine();
    }

    // The first three arguments are retained so the application logic stays stable,
    // but the classic terminal UI displays only the descriptive heading.
    public void Header(string id, string optionPath, string menuPath, string title)
    {
        Console.WriteLine();
        WriteColor(title, ConsoleColor.Cyan);
        Console.WriteLine();
    }

    /// <summary>Displays prerequisite state with color reserved for PASS, WARNING, and FAIL
    /// so important results remain easy to scan in a scrolling terminal.</summary>
    public void Result(int number, CheckResult result)
    {
        var word = result.State switch
        {
            CheckState.Pass => "PASS",
            CheckState.Warning => "WARNING",
            _ => "FAIL"
        };
        var color = result.State switch
        {
            CheckState.Pass => ConsoleColor.Green,
            CheckState.Warning => ConsoleColor.Yellow,
            _ => ConsoleColor.Red
        };

        Console.Write($"{result.Name,-36} ");
        WriteColor(word, color);
        WriteLine("  " + result.Detail);
    }

    public string Prompt(string label = "Select an option:")
    {
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.Write(label + " ");
        Console.ForegroundColor = ConsoleColor.White;
        var value = Console.ReadLine() ?? "";
        Console.ForegroundColor = ConsoleColor.Gray;
        return value.Trim();
    }

    public string ReadOption() => Prompt("Select an option:");

    /// <summary>Explains the consequence of both answers before accepting Y/N. This is
    /// intentionally verbose because confirmations often guard a state-changing action.</summary>
    public bool Confirm(string question, string yesMeaning, string noMeaning)
    {
        Console.WriteLine();
        WriteWrapped("Y = " + yesMeaning, ConsoleColor.Yellow);
        WriteWrapped("N = " + noMeaning, ConsoleColor.Yellow);
        Console.WriteLine();
        WriteColor(question + " (Y/N): ", ConsoleColor.Yellow, newline: false);
        while (true)
        {
            var key = Console.ReadKey(true).Key;
            if (key == ConsoleKey.Y) { Console.WriteLine("Y"); return true; }
            if (key == ConsoleKey.N || key == ConsoleKey.Escape) { Console.WriteLine("N"); return false; }
        }
    }

    public void WriteWrapped(string text, ConsoleColor color)
    {
        const int width = 78;
        var remaining = text.Trim();
        while (remaining.Length > width)
        {
            var cut = remaining.LastIndexOf(' ', width);
            if (cut < 1) cut = width;
            WriteColor(remaining[..cut], color);
            remaining = "    " + remaining[cut..].TrimStart();
        }
        WriteColor(remaining, color);
    }

    public void Footer(string extra = "")
    {
        Console.WriteLine();
        if (!string.IsNullOrWhiteSpace(extra))
            WriteColor(extra, ConsoleColor.Cyan);
    }

    public void WriteLine(string text = "") => Console.WriteLine(text);

    public void WriteColor(string text, ConsoleColor color, bool newline = true)
    {
        var old = Console.ForegroundColor;
        Console.ForegroundColor = color;
        if (newline) Console.WriteLine(text); else Console.Write(text);
        Console.ForegroundColor = old;
    }

    public static string Fit(string text, int width = 78) =>
        text.Length <= width ? text : text[..Math.Max(0, width - 1)] + "…";
}
