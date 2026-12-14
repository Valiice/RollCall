using Dalamud.Configuration;
using Dalamud.Plugin;

namespace RollCall;

public class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 2;

    public bool DebugTrace { get; set; }

    public bool HideSupportButton { get; set; }

    public int ResultSeconds { get; set; } = 30;

    public bool ResultsDuringDuty { get; set; }

    public string? LastSeenVersion { get; set; }

    public bool DiscordNoticeDismissed { get; set; }

    public bool ShowHeaderLinks { get; set; } = true;

    public static Configuration Load(IDalamudPluginInterface pluginInterface)
    {
        var config = pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        // Version 1 had a Support-only toggle; ShowHeaderLinks replaces it and covers Discord too.
        if (config.Version < 2)
        {
            config.ShowHeaderLinks = !config.HideSupportButton;
            config.Version = 2;
        }

        return config;
    }

    public void Save() => Services.PluginInterface.SavePluginConfig(this);
}
