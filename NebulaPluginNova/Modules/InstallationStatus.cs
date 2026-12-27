using Nebula.Behavior;
using Nebula.Modules.GUIWidget;
using System.Text.RegularExpressions;
using Virial;
using Virial.Media;
using Virial.Text;

namespace Nebula.Modules;

public record AddonInstallationStatus(string Id, string Name, string Version, int Build, int Hash, bool NeedHandshake, int MarketplaceEntryId = -1);

public record InstallationStatus(string AmongUsVersion, string NoSVersion, int Epoch, int Build, AddonInstallationStatus[] Addons, string ReleaseTag)
{
    static public InstallationStatus Current() => new(
        Application.version,
        NebulaPlugin.VisualVersion,
        NebulaPlugin.PluginEpoch,
        NebulaPlugin.PluginBuildNum,
        NebulaAddon.AllAddons.Select(a => new AddonInstallationStatus(a.Id, a.AddonName, a.Version, a.Build, a.HandshakeHash, a.NeedHandshake, a.MarketplaceEntryId)).ToArray(),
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
        foreach (var addon in Addons) writer.Write(addon.MarketplaceEntryId);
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
        if (reader.BytesRemaining >= addons.Length * sizeof(int))
            for (int i = 0; i < addons.Length; i++) addons[i] = addons[i] with { MarketplaceEntryId = reader.ReadInt32() };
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
    static private readonly LongRemoteProcess<(byte targetId, UncertifiedReason reason, InstallationStatus status, bool needReply)> RpcShareInstallationStatus = new(
        "ShareInstallationStatus",
        (writer, message) =>
        {
            writer.Write(message.targetId);
            writer.Write((byte)message.reason);
            message.status.Write(writer);
            //旧バージョンとの互換のため末尾に書く
            writer.Write(message.needReply);
        },
        reader => (reader.ReadByte(), (UncertifiedReason)reader.ReadByte(), InstallationStatus.Read(reader), reader.BytesRemaining > 0 && reader.ReadBoolean()),
        (message, calledByMe) =>
        {
            if (calledByMe) return;
            if (message.targetId != AmongUsLLImpl.LocalPlayer.PlayerId) return;
            SetStatus(PlayerControl.AllPlayerControls.GetFastEnumerator().FirstOrDefault(p => p.AmHost()), message.status);
            ShowWindow(message.reason, message.status, null);
            //旧バージョンのホストは返信のRPCを知らない
            if (message.needReply) RpcReplyInstallationStatus.Invoke((message.targetId, InstallationStatus.Current()));
        });

    static private readonly LongRemoteProcess<(byte senderId, InstallationStatus status)> RpcReplyInstallationStatus = new(
        "ReplyInstallationStatus",
        (writer, message) =>
        {
            writer.Write(message.senderId);
            message.status.Write(writer);
        },
        reader => (reader.ReadByte(), InstallationStatus.Read(reader)),
        (message, calledByMe) =>
        {
            if (calledByMe || !AmongUsClient.Instance.AmHost) return;
            SetStatus(Helpers.GetPlayer(message.senderId), message.status);
        });

    static private void SetStatus(PlayerControl? player, InstallationStatus status)
    {
        if (player?.gameObject.TryGetComponent<UncertifiedPlayer>(out var certification) ?? false) certification.InstallationStatus = status;
    }

    static public void SendTo(byte targetId, UncertifiedReason reason) => RpcShareInstallationStatus.Invoke((targetId, reason, InstallationStatus.Current(), true));

    private record Row(string Label, string HostValue, string LocalValue, bool Mismatched, bool IsNoS = false, NebulaAddon? UpdatableAddon = null, int OthersHash = 0, int InstallableEntryId = -1);

    static private MetaScreen? lastWindow = null;

    static private IEnumerable<Row> GetRows(InstallationStatus host, InstallationStatus local, bool amHost)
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
            NebulaAddon? updatableAddon = h != null && l != null && h.Hash != l.Hash && NebulaAddon.GetAddon(id) is { CanFetchLatest: true } addon ? addon : null;
            var (mine, others) = amHost ? (h, l) : (l, h);
            return new Row((h ?? l)!.Name, ToText(h), ToText(l), mismatched, false, updatableAddon, others?.Hash ?? 0, mine == null ? others!.MarketplaceEntryId : -1);
        });
        foreach (var row in addonRows.OrderBy(r => r.Label)) yield return row;
    }

    static private IEnumerator CoUpdateAddon(NebulaAddon addon, int othersHash)
    {
        var waiting = MetaScreen.GenerateWindow(new Vector2(3f, 1.2f), HudManager.Instance.transform, Vector3.zero, true, false, withCloseButton: false);
        waiting.SetWidget(new MetaWidgetOld.Text(new(TextAttributeOld.NormalAttr) { Size = new(3f, 1.2f) }) { TranslationKey = "installationStatus.addon.fetching" });

        int? hash = null;
        yield return addon.CoFetchLatest(h => hash = h);
        if (waiting) waiting.CloseScreen();

        string result = !hash.HasValue ? "failed" : hash == othersHash ? "matched" : hash == addon.HandshakeHash ? "alreadyLatest" : "updated";
        if (AmongUsLLImpl.TryGetHudManager(out var hud, out _)) MetaUI.ShowConfirmDialog(hud.transform, new TranslateTextComponent("installationStatus.addon." + result));
    }

    //playerNameは相手がホストならnull
    static internal void ShowWindow(UncertifiedReason reason, InstallationStatus other, string? playerName)
    {
        if (lastWindow) lastWindow!.CloseScreen();

        bool amHost = playerName != null;
        var current = InstallationStatus.Current();
        var mismatchedRows = (amHost ? GetRows(current, other, true) : GetRows(other, current, false)).Where(r => r.Mismatched).ToArray();

        var attr = GUI.API.GetAttribute(AttributeAsset.DocumentStandard);
        var headerAttr = new TextAttribute(GUI.Instance.GetAttribute(AttributeParams.StandardBaredBoldLeft)) { FontSize = new(1.2f, 0.6f, 1.2f), Size = new(7f, 6f) };
        const float LabelWidth = 2.4f, ValueWidth = 1.9f;

        Virial.Media.GUIWidget RowButton(string translationKey, Action onClick) => GUI.API.LocalizedButton(GUIAlignment.Center, GUI.API.GetAttribute(AttributeAsset.OptionsButtonMedium), translationKey, _ => onClick.Invoke());
        Virial.Media.GUIWidget? GetButton(Row row)
        {
#if PC && !FIXED_VERSION
            if (row.IsNoS && other.CanUpdateToThis && (!amHost || other.Build > NebulaPlugin.PluginBuildNum))
                return RowButton("installationStatus.update", () => NebulaManager.Instance.StartCoroutine(new ModUpdater.ReleasedInfo(other.ReleaseTag, null).CoUpdateAndShowDialog(HudManager.Instance.transform).WrapToIl2Cpp()));
#endif
            if (row.UpdatableAddon != null) return RowButton("installationStatus.update", () => NebulaManager.Instance.StartCoroutine(CoUpdateAddon(row.UpdatableAddon, row.OthersHash).WrapToIl2Cpp()));
            if (row.InstallableEntryId != -1) return RowButton("installationStatus.install", () => Marketplace.OpenDetailWindow(true, row.InstallableEntryId, HudManager.Instance.transform));
            return null;
        }
        var buttons = mismatchedRows.Select(GetButton).ToArray();
        float extraWidth = buttons.Any(b => b != null) ? 1.4f : 0f;

        Virial.Media.GUIWidget Cell(TextAttribute attribute, string text, float width) =>
            GUI.API.VerticalHolder(GUIAlignment.Left, [GUI.API.RawText(GUIAlignment.Left, attribute, text)], width);
        Virial.Media.GUIWidget RowWidget(TextAttribute attribute, string label, string hostValue, string localValue, Virial.Media.GUIWidget? button = null)
        {
            List<Virial.Media.GUIWidget> cells = [Cell(attribute, label, LabelWidth), Cell(attribute, hostValue, ValueWidth), Cell(attribute, localValue, ValueWidth)];
            if (button != null) cells.Add(button);
            else if (extraWidth > 0f) cells.Add(GUI.API.HorizontalMargin(extraWidth));
            return GUI.API.HorizontalHolder(GUIAlignment.Left, cells);
        }

        var rows = mismatchedRows.Select((r, i) => RowWidget(attr, r.Label, r.HostValue, r.LocalValue, buttons[i])).ToArray();
        string reasonKey = UncertifiedPlayer.ReasonToTranslationKey(reason);

        var window = MetaScreen.GenerateWindow(new(6.8f + extraWidth, 4.4f), HudManager.Instance.transform, Vector3.zero, true, false, background: BackgroundSetting.Modern);
        window.SetWidget(new VerticalWidgetsHolder(GUIAlignment.Center,
            GUI.API.LocalizedText(GUIAlignment.Center, GUI.API.GetAttribute(AttributeAsset.OverlayTitle), reasonKey),
            GUI.API.RawText(GUIAlignment.Center, new TextAttribute(GUI.Instance.GetAttribute(AttributeParams.StandardBared)) { FontSize = new(1.3f, 0.6f, 1.3f), Size = new(6.5f, 1f) }, amHost ? Language.Translate("installationStatus.description.host").Replace("%PLAYER%", playerName) : Language.Translate("installationStatus.description")),
            GUI.API.VerticalMargin(0.1f),
            RowWidget(headerAttr, Language.Translate("installationStatus.item"), Language.Translate(amHost ? "installationStatus.local" : "installationStatus.host"), Language.Translate(amHost ? "installationStatus.player" : "installationStatus.local")),
            new GUIScrollView(GUIAlignment.Center, new(6.5f + extraWidth, 2.1f), () => GUI.API.VerticalHolder(GUIAlignment.Left, rows)),
            GUI.API.VerticalMargin(0.1f),
            amHost
                ? GUI.API.LocalizedButton(GUIAlignment.Center, AttributeAsset.CenteredBoldFixed, "ui.dialog.close", _ => window.CloseScreen())
                : GUI.API.LocalizedButton(GUIAlignment.Center, AttributeAsset.CenteredBoldFixed, "ui.dialog.exit", _ => AmongUsClient.Instance.ExitGame(DisconnectReasons.ExitGame))
            ), new VVector2(0.5f, 0.5f), out _);
        lastWindow = window;
    }
}
