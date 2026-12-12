using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;

namespace NebulaWindows;

[BepInPlugin(Nebula.NebulaPlugin.PluginGuid, "Nebula", Nebula.NebulaPlugin.PluginVersion)]
[BepInProcess("Among Us.exe")]
[BepInIncompatibility("jp.dreamingpig.amongus.nebula.loader")]
public class NebulaLoader : BasePlugin
{
    static public NebulaLoader MyPlugin = null!;

    static public ConfigEntry<bool> AllowHttpCommunication { get; private set; } = null!;
    static public ConfigEntry<string> UrlConverter { get; private set; } = null!;

    //Helpers.ConvertUrl から LoaderPlugin 経由のリフレクションで呼ばれる
    static public string ConvertUrl(string url)
    {
        var converter = UrlConverter?.Value ?? "";
        if (converter.Length <= 1) return url;
        return converter.Replace("<url>", url);
    }

    public override void Load()
    {
        MyPlugin = this;
        AllowHttpCommunication = Config.Bind("Options", "AllowHttpCommunication", true, "In environments with limited internet access, setting this option to false may allow the game to run.");
        UrlConverter = Config.Bind("Options", "UrlConverter", "<url>", "You can convert the URL used by NoS to access the Internet into a specified format.");

        //PC 版ローダーと異なり、Load より前に設定を参照できるよう先に登録しておく
        Nebula.NebulaPlugin.LoaderPlugin = this;
        Nebula.NebulaPlugin.Load();
    }
}
