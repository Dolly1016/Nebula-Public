using Nebula.Behavior;
using Nebula.Roles.Complex;
using System.Text.RegularExpressions;
using TMPro;
using Virial;
using Virial.Assignable;
using Virial.Game;
using Virial.Media;
using Virial.Text;

namespace Nebula.Modules.GUIWidget;

internal static class LinkedTextHelper
{
    private const string RoleLinkPrefix = "role:";
    private const string EndLinkPrefix = "end:";
    static private readonly Regex RoleTag = new(@"%ROLE:([A-Za-z0-9_]+)%");
    static private readonly Regex EndTag = new(@"%END:([A-Za-z0-9_.-]+)%");

    static private DefinedAssignable? FindAssignable(string internalName) =>
        NebulaAPI.Assignables.AllAssignables.FirstOrDefault(a => string.Equals(a.InternalName, internalName, StringComparison.OrdinalIgnoreCase));

    static private GameEnd? FindGameEnd(string immutableId) =>
        GameEnd.AllEndConditions.FirstOrDefault(e => string.Equals(e.ImmutableId, immutableId, StringComparison.OrdinalIgnoreCase));

    static private string GetEndDisplayName(GameEnd end) => end.DisplayText.GetString().Replace("%EXTRA%", "").Color(end.Color);

    static public string Expand(string text)
    {
        text = RoleTag.Replace(text, m =>
            FindAssignable(m.Groups[1].Value) is { } assignable ? $"<link=\"{RoleLinkPrefix}{assignable.InternalName}\">{assignable.DisplayColoredName}</link>" : m.Value);
        text = EndTag.Replace(text, m =>
            FindGameEnd(m.Groups[1].Value) is { } end ? $"<link=\"{EndLinkPrefix}{end.ImmutableId}\">{GetEndDisplayName(end)}</link>" : m.Value);
        return text;
    }

    static public string ToRoleLink(DefinedAssignable assignable, string text)
    {
        if (assignable is Secret) assignable = ShownSecret.OptionRole;

        //リンクは入れ子にできない
        int end = text.IndexOf("<link=");
        if (end < 0) end = text.Length;
        return $"<link=\"{RoleLinkPrefix}{assignable.InternalName}\">{text[..end]}</link>{text[end..]}";
    }

    static private Virial.Media.GUIWidget? GetEndOverlay(GameEnd end)
    {
        var tips = DocumentTipManager.GetWinConditionTips(end).ToArray();
        if (tips.Length == 0) return null;

        var titleAttr = GUI.API.GetAttribute(AttributeAsset.OverlayTitle);
        var contentAttr = GUI.API.GetAttribute(AttributeAsset.OverlayContent);
        List<Virial.Media.GUIWidget> widgets = [GUI.API.RawText(GUIAlignment.Left, titleAttr, GetEndDisplayName(end))];
        foreach (var tip in tips)
        {
            widgets.Add(GUI.API.VerticalMargin(0.08f));
            widgets.Add(GUI.API.RawText(GUIAlignment.Left, contentAttr, ("・" + tip.Title).Bold()));
            widgets.Add(GUI.API.HorizontalHolder(GUIAlignment.Left, GUI.API.HorizontalMargin(0.15f), GUI.API.RawText(GUIAlignment.Left, contentAttr, tip.Text)));
        }
        return GUI.API.VerticalHolder(GUIAlignment.Left, widgets);
    }

    static public void SetUp(TextMeshPro text, Func<DefinedAssignable, Virial.Media.GUIWidget?>? roleOverlay = null)
    {
        text.ForceMeshUpdate();
        if (text.textInfo.linkCount == 0) return;

        var bounds = text.textBounds;
        var collider = UnityHelper.CreateObject<BoxCollider2D>("LinkCollider", text.transform, new UnityEngine.Vector3(0f, 0f, -0.01f));
        collider.isTrigger = true;
        collider.offset = bounds.center;
        collider.size = bounds.size;
        var button = collider.gameObject.SetUpButton();

        bool hovering = false;
        int lastLink = -1;

        string? GetLinkId(out int linkIndex)
        {
            linkIndex = -1;
            var cam = UnityHelper.FindCamera(LayerExpansion.GetUILayer());
            if (cam == null) return null;
            linkIndex = TMP_TextUtilities.FindIntersectingLink(text, Input.mousePosition, cam);
            if (linkIndex < 0) return null;
            return text.textInfo.linkInfo[linkIndex].GetLinkID();
        }

        button.OnMouseOver.AddListener(() => hovering = true);
        button.OnMouseOut.AddListener(() =>
        {
            hovering = false;
            lastLink = -1;
            NebulaManager.Instance.HideHelpWidgetIf(button);
        });
        button.OnClick.AddListener(() =>
        {
            var id = GetLinkId(out _);
            if (id != null && id.StartsWith(RoleLinkPrefix) && FindAssignable(id.Substring(RoleLinkPrefix.Length)) is { } assignable)
                HelpScreen.OpenAssignableHelp(assignable);
        });

        var script = collider.gameObject.AddComponent<ScriptBehaviour>();
        script.UpdateHandler += () =>
        {
            if (!hovering) return;
            var id = GetLinkId(out int linkIndex);
            if (linkIndex == lastLink) return;
            lastLink = linkIndex;

            Virial.Media.GUIWidget? overlay = null;
            if (id != null && id.StartsWith(RoleLinkPrefix) && FindAssignable(id.Substring(RoleLinkPrefix.Length)) is { } assignable)
                overlay = roleOverlay?.Invoke(assignable) ?? HelpScreen.GetAssignableOverlay(assignable);
            else if (id != null && id.StartsWith(EndLinkPrefix) && FindGameEnd(id.Substring(EndLinkPrefix.Length)) is { } end)
                overlay = GetEndOverlay(end);

            if (overlay == null)
                NebulaManager.Instance.HideHelpWidgetIf(button);
            else
                NebulaManager.Instance.SetHelpWidget(button, overlay);
        };
    }
}
