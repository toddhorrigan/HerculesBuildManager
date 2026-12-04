using System.Text.Json;
using HerculesBuildManager.UI;

namespace HerculesBuildManager.Services;

/// <summary>Loads user-editable two-level help from Resources/help.json.</summary>
public sealed class HelpService
{
    private readonly Dictionary<string, HelpTopic> _topics;
    public HelpService()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Resources", "help.json");
        _topics = File.Exists(path)
            ? JsonSerializer.Deserialize<Dictionary<string, HelpTopic>>(File.ReadAllText(path), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? []
            : [];
    }

    public void Show(Panel panel, string topic)
    {
        var help = _topics.GetValueOrDefault(topic) ?? new HelpTopic { Brief = "No help topic is available.", Detailed = "Add this topic to Resources/help.json." };
        panel.Header("", "", "", "HELP");
        PrintWrapped(panel, help.Brief);
        panel.WriteColor("Technical details", ConsoleColor.Cyan);
        panel.WriteLine();
        PrintWrapped(panel, help.Detailed);
        panel.WriteLine("Press any key to return to the Main Menu...");
        Console.ReadKey(true);
        panel.WriteLine();
    }

    private static void PrintWrapped(Panel panel, string text)
    {
        foreach (var paragraph in text.Replace("\r", "").Split('\n'))
        {
            var remaining = paragraph.Trim();
            while (remaining.Length > 76)
            {
                var cut = remaining.LastIndexOf(' ', 76);
                if (cut < 1) cut = 76;
                panel.WriteLine(remaining[..cut]); remaining = remaining[cut..].TrimStart();
            }
            panel.WriteLine(remaining); panel.WriteLine();
        }
    }

    public sealed class HelpTopic { public string Brief { get; set; } = ""; public string Detailed { get; set; } = ""; }
}
