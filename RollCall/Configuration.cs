using Dalamud.Configuration;
using Dalamud.Plugin;

namespace RollCall;

public class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    public bool DebugTrace { get; set; }

    public bool HideSupportButton { get; set; }

    public int ResultSeconds { get; set; } = 30;

    public bool ResultsDuringDuty { get; set; }

    public static Configuration Load(IDalamudPluginInterface pluginInterface) =>
        pluginInterface.GetPluginConfig() as Configuration ?? new Configuration();

    public void Save() => Services.PluginInterface.SavePluginConfig(this);
}
