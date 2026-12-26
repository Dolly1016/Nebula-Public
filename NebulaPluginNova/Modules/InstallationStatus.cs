using Nebula.Behavior;
using Nebula.Modules.GUIWidget;
using System.Text.RegularExpressions;
using Virial;
using Virial.Media;
using Virial.Text;

namespace Nebula.Modules;

public record AddonInstallationStatus(string Id, string Name, string Version, int Build, int Hash, bool NeedHandshake);

public record InstallationStatus(string AmongUsVersion, string NoSVersion, int Epoch, int Build, AddonInstallationStatus[] Addons, string ReleaseTag)
{
    static public InstallationStatus Current() => new(
        Application.version,
        NebulaPlugin.VisualVersion,
        NebulaPlugin.PluginEpoch,
        NebulaPlugin.PluginBuildNum,
        NebulaAddon.AllAddons.Select(a => new AddonInstallationStatus(a.Id, a.AddonName, a.Version, a.Build, a.HandshakeHash, a.NeedHandshake)).ToArray(),
        NebulaPlugin.ReleaseTag);

    internal void Write(MessageWriter writer)
    {
        writer.Write(AmongUsVersion);
        writer.Write(NoSVersion);
        writer.Write(Epoch);
        writer.Write(Build);
        writer.Write(Addons.Length);
        foreach (var addon in Addons)
        {
            writer.Write(addon.Id);
            writer.Write(addon.Name);
            writer.Write(addon.Version);
            writer.Write(addon.Build);
            writer.Write(addon.Hash);
            writer.Write(addon.NeedHandshake);
        }
        //旧バージョンとの互換のため末尾に書く
        writer.Write(ReleaseTag);
    }

    static internal InstallationStatus Read(MessageReader reader)
    {
        var amongUsVersion = reader.ReadString();
        var nosVersion = reader.ReadString();
        var epoch = reader.ReadInt32();
        var build = reader.ReadInt32();
        var addons = new AddonInstallationStatus[reader.ReadInt32()];
        for (int i = 0; i < addons.Length; i++)
            addons[i] = new(reader.ReadString(), reader.ReadString(), reader.ReadString(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadBoolean());
        string releaseTag = reader.BytesRemaining > 0 ? reader.ReadString() : "";
        return new(amongUsVersion, nosVersion, epoch, build, addons, releaseTag);
    }

    internal bool CanUpdateToThis
    {
        get
        {
            if (Epoch != NebulaPlugin.PluginEpoch || Build == NebulaPlugin.PluginBuildNum) return false;

            //URLに使うので形式を確認
            return !ReleaseTag.Contains("..") && Regex.IsMatch(ReleaseTag, $@"\A[vsc],[A-Za-z0-9._\-]+,{Epoch},{Build}\z");
        }
    }
}

[NebulaRPCHolder]
public class InstallationStatusSharing
{
    static private readonly LongRemoteProcess<(byte targetId, UncertifiedReason reason, InstallationStatus status)> RpcShareInstallationStatus = new(
        "ShareInstallationStatus",
        (writer, message) =>
        {
            writer.Write(message.targetId);
            writer.Write((byte)message.reason);
            message.status.Write(writer);
        },
        reader => (reader.ReadByte(), (UncertifiedReason)reader.ReadByte(), InstallationStatus.Read(reader)),
        (message, calledByMe) =>
        {
            if (calledByMe) return;
            if (message.targetId != AmongUsLLImpl.LocalPlayer.PlayerId) return;
            ShowWindow(message.reason, message.status);
        });

    static public void SendTo(byte targetId, UncertifiedReason reason) => RpcShareInstallationStatus.Invoke((targetId, reason, InstallationStatus.Current()));

    private record Row(string Label, string HostValue, string LocalValue, bool Mismatched, bool IsNoS = false);

    static private MetaScreen? lastWindow = null;

    static private IEnumerable<Row> GetRows(InstallationStatus host, InstallationStatus local)
    {
        yield return new(Language.Translate("installationStatus.amongUs"), host.AmongUsVersion, local.AmongUsVersion, host.AmongUsVersion != local.AmongUsVersion);
        yield return new(Language.Translate("installationStatus.nos"), host.NoSVersion, local.NoSVersion, host.Epoch != local.Epoch || host.Build != local.Build, true);

        string notInstalled = Language.Translate("installationStatus.notInstalled");
        string scriptNotLoaded = Language.Translate("installationStatus.scriptNotLoaded");
        var hostAddons = host.Addons.ToDictionary(a => a.Id);
        var localAddons = local.Addons.ToDictionary(a => a.Id);
        var addonRows = hostAddons.Keys.Union(localAddons.Keys).Select(id =>
        {
            hostAddons.TryGetValue(id, out var h);
            localAddons.TryGetValue(id, out var l);
            bool needHandshake = (h?.NeedHandshake ?? false) || (l?.NeedHandshake ?? false);
            bool handshakeMismatched = h != null && l != null && h.NeedHandshake != l.NeedHandshake;
            bool mismatched = needHandshake && (h == null || l == null || h.Hash != l.Hash || handshakeMismatched);
            bool showHash = h != null && l != null && h.Hash != l.Hash && h.Version == l.Version && h.Build == l.Build;
            string ToText(AddonInstallationStatus? a) => a == null ? notInstalled : a.Version + (showHash ? $" #{(uint)a.Hash:X8}" : "") + (handshakeMismatched && !a.NeedHandshake ? $" ({scriptNotLoaded})" : "");
            return new Row((h ?? l)!.Name, ToText(h), ToText(l), mismatched);
        });
        foreach (var row in addonRows.OrderBy(r => r.Label)) yield return row;
    }

    static private void ShowWindow(UncertifiedReason reason, InstallationStatus host)
    {
        if (lastWindow) lastWindow!.CloseScreen();

        var attr = GUI.API.GetAttribute(AttributeAsset.DocumentStandard);
        var headerAttr = new TextAttribute(GUI.Instance.GetAttribute(AttributeParams.StandardBaredBoldLeft)) { FontSize = new(1.2f, 0.6f, 1.2f), Size = new(7f, 6f) };
        const float LabelWidth = 2.4f, ValueWidth = 1.9f;

        Virial.Media.GUIWidget? updateButton = null;
#if PC && !FIXED_VERSION
        if (host.CanUpdateToThis)
        {
            updateButton = GUI.API.LocalizedButton(GUIAlignment.Center, GUI.API.GetAttribute(AttributeAsset.OptionsButtonMedium), "installationStatus.update", _ =>
                NebulaManager.Instance.StartCoroutine(new ModUpdater.ReleasedInfo(host.ReleaseTag, null).CoUpdateAndShowDialog(HudManager.Instance.transform).WrapToIl2Cpp()));
        }
#endif
        float extraWidth = updateButton != null ? 1.4f : 0f;

        Virial.Media.GUIWidget Cell(TextAttribute attribute, string text, float width) =>
            GUI.API.VerticalHolder(GUIAlignment.Left, [GUI.API.RawText(GUIAlignment.Left, attribute, text)], width);
        Virial.Media.GUIWidget RowWidget(TextAttribute attribute, string label, string hostValue, string localValue, Virial.Media.GUIWidget? button = null)
        {
            List<Virial.Media.GUIWidget> cells = [Cell(attribute, label, LabelWidth), Cell(attribute, hostValue, ValueWidth), Cell(attribute, localValue, ValueWidth)];
            if (button != null) cells.Add(button);
            else if (extraWidth > 0f) cells.Add(GUI.API.HorizontalMargin(extraWidth));
            return GUI.API.HorizontalHolder(GUIAlignment.Left, cells);
        }

        var rows = GetRows(host, InstallationStatus.Current()).Where(r => r.Mismatched).Select(r => RowWidget(attr, r.Label, r.HostValue, r.LocalValue, r.IsNoS ? updateButton : null)).ToArray();
        string reasonKey = UncertifiedPlayer.ReasonToTranslationKey(reason);

        var window = MetaScreen.GenerateWindow(new(6.8f + extraWidth, 4.4f), HudManager.Instance.transform, Vector3.zero, true, false, background: BackgroundSetting.Modern);
        window.SetWidget(new VerticalWidgetsHolder(GUIAlignment.Center,
            GUI.API.LocalizedText(GUIAlignment.Center, GUI.API.GetAttribute(AttributeAsset.OverlayTitle), reasonKey),
            GUI.API.LocalizedText(GUIAlignment.Center, new TextAttribute(GUI.Instance.GetAttribute(AttributeParams.StandardBared)) { FontSize = new(1.3f, 0.6f, 1.3f), Size = new(6.5f, 1f) }, "installationStatus.description"),
            GUI.API.VerticalMargin(0.1f),
            RowWidget(headerAttr, Language.Translate("installationStatus.item"), Language.Translate("installationStatus.host"), Language.Translate("installationStatus.local")),
            new GUIScrollView(GUIAlignment.Center, new(6.5f + extraWidth, 2.1f), () => GUI.API.VerticalHolder(GUIAlignment.Left, rows)),
            GUI.API.VerticalMargin(0.1f),
            GUI.API.LocalizedButton(GUIAlignment.Center, AttributeAsset.CenteredBoldFixed, "ui.dialog.exit", _ => AmongUsClient.Instance.ExitGame(DisconnectReasons.ExitGame))
            ), new VVector2(0.5f, 0.5f), out _);
        lastWindow = window;
    }
}
