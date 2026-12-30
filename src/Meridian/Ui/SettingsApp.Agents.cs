using Meridian.Services;

namespace Meridian.Ui;

/// <summary>What agents made here, and how to let one in.</summary>
public sealed partial class SettingsApp
{
    private static readonly string s_self = Environment.ProcessPath ?? "Meridian.exe";

    private int _copied;

    private void Agents(Theme theme)
    {
        using (Column(id: "agents").FillWidth())
        using (Section("Widgets and agents"))
        {
            Text("Ask Claude, Codex or another agent on this computer for a widget or a theme, and it appears here. Connect it once:").Small().Muted().Wrap();
            using (Column(id: 1).FillWidth().Gap(8))
            {
                Connect(1, "Claude Code", "Copies a command to run in a terminal");
                Connect(2, "Codex", "Copies a command to run in a terminal");
                Connect(3, "Another agent", "Copies the lines for its MCP settings: Claude Desktop, LM Studio, Cursor and others");
            }

            using (Column(id: 2, label: "Widgets").FillWidth().Gap(8))
            {
                Text("Widgets on the desktop").Bold();
                if (shell.Widgets.Count == 0)
                {
                    Text("None yet. With an agent connected, ask for one: \"Make me a currency converter widget in Meridian\".").Small().Muted().Wrap();
                }
                else if (!Settings.DrawsDesktop)
                {
                    Text("They show when Meridian's desktop is on.").Small().Muted().Wrap();
                }

                foreach (Widget widget in shell.Widgets)
                {
                    Added(widget.Number, widget.Name, widget.Sources.Length == 0 ? "Asks nothing of the internet" : "Asks " + string.Join(", ", widget.Sources.Select(static source => source.Host).Distinct()), RemoveWidgetCommand(widget.Id));
                }
            }

            if (Skins.All.Count > Skins.BuiltIn.Count)
            {
                using (Column(id: 3, label: "Added themes").FillWidth().Gap(8))
                {
                    Text("Added themes").Bold();
                    for (int i = Skins.BuiltIn.Count; i < Skins.All.Count; i++)
                    {
                        Added(i, Skins.All[i].Name, Skins.All[i].About, RemoveThemeCommand(Skins.All[i].Id));
                    }
                }
            }
        }

        void Added(int id, string name, string about, Command remove)
        {
            using (Row(id: id, label: name).FillWidth().Gap(16).ItemsCenter())
            {
                using (Column().Grow().MinWidth(0).Gap(2))
                {
                    Text(name).Ellipsis();
                    Text(about).Small().Muted().Wrap();
                }

                Push("Remove", remove);
            }
        }
    }

    private void Connect(int which, string name, string about)
    {
        using (Row(id: which, label: name).FillWidth().Gap(16).ItemsCenter())
        {
            using (Column().Grow().MinWidth(0).Gap(2))
            {
                Text(name);
                Text(about).Small().Muted().Wrap();
            }

            Push(_copied == which ? "Copied" : "Copy", CopyCommand(which));
        }
    }

    [Command]
    private void Copy(int which)
    {
        SetClipboard(which switch
        {
            1 => $"claude mcp add --scope user meridian -- \"{s_self}\" --mcp",
            2 => $"codex mcp add meridian -- \"{s_self}\" --mcp",
            _ => $$"""
                {
                  "mcpServers": {
                    "meridian": {
                      "command": "{{s_self.Replace("\\", "\\\\", StringComparison.Ordinal)}}",
                      "args": ["--mcp"]
                    }
                  }
                }
                """,
        });
        _copied = which;
    }

    [Command]
    private void RemoveWidget(string id) => shell.RemoveWidget(id);

    [Command]
    private void RemoveTheme(string id) => shell.RemoveTheme(id);
}
