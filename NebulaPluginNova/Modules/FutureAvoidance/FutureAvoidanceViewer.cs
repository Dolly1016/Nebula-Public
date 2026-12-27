using Nebula.Modules.GUIWidget;
using Nebula.Roles;
using Virial.Assignable;
using Virial.Media;
using Virial.Text;

namespace Nebula.Modules;

internal static class FutureAvoidanceViewer
{
    static private readonly Vector2 WindowSize = new(6.4f, 4.9f);
    static private readonly Virial.Compat.Vector2 ListSize = new(6f, 3.08f);

    static private MetaScreen? lastWindow = null;
    static private AvoidedFuture? currentFuture = null;

    static public void OpenLatest()
    {
        if (FutureAvoidance.History.Count > 0)
        {
            Open(FutureAvoidance.History[^1]);
            return;
        }

        Close();
        lastWindow = MetaScreen.GenerateWindow(new Vector2(5f, 1.2f), HudManager.Instance.transform, Vector3.zero, true, true, background: BackgroundSetting.Modern);
        lastWindow.SetWidget(GUI.API.VerticalHolder(GUIAlignment.Center,
            GUI.API.VerticalMargin(0.1f),
            GUI.API.LocalizedText(GUIAlignment.Center, new TextAttribute(GUI.Instance.GetAttribute(AttributeParams.StandardBaredNonFlexible)) { FontSize = new(1.8f, 0.6f, 1.8f), Size = new(4.6f, 0.28f) }, "ui.futureAvoidance.empty"),
            GUI.API.VerticalMargin(0.15f),
            GetAvoidButton()), new Vector2(0.5f, 1f), out _);
    }

    static public void Open(AvoidedFuture future)
    {
        Close();
        lastWindow = MetaScreen.GenerateWindow(WindowSize, HudManager.Instance.transform, Vector3.zero, true, true, background: BackgroundSetting.Modern);
        MetaScreen.SetUpNavButton(lastWindow, increment =>
        {
            int count = FutureAvoidance.History.Count;
            int index = FutureAvoidance.IndexOf(currentFuture!);
            Show(FutureAvoidance.History[increment ? (index + 1) % count : (index <= 0 ? count : index) - 1]);
        });
        Show(future);
    }

    static private void Show(AvoidedFuture future)
    {
        currentFuture = future;
        lastWindow!.SetWidget(GetWidget(future), out _);
    }

    static public void OnAvoided(AvoidedFuture future, AvoidedFuture? lastFuture)
    {
        if (!lastWindow) return;
        if (currentFuture == null)
            Open(future);
        else if (currentFuture == lastFuture)
            Show(future);
    }

    static public void Close()
    {
        if (lastWindow) lastWindow!.CloseScreen();
        lastWindow = null;
        currentFuture = null;
    }

    static private Virial.Media.GUIWidget GetAvoidButton() =>
        GUI.API.LocalizedButton(GUIAlignment.Center, new TextAttribute(GUI.API.GetAttribute(AttributeAsset.CenteredBoldFixed)) { Size = new(1.8f, 0.28f) }, "ui.futureAvoidance.avoid", _ => FutureAvoidance.Request());

    static private string ToText(AvoidedAssignment assignment, bool masked)
    {
        var display = assignment.Role.GetExpectedDisplay(assignment.Arguments, masked);
        return LinkedTextHelper.ToRoleLink(display.icon.assignable, display.icon.assignable.GetRoleIconTag(display.icon.type, masked) + display.displayName)
            + string.Concat(assignment.Modifiers.Select(m => LinkedTextHelper.ToRoleLink(m.modifier, m.modifier.GetRoleIconVariationTag(m.modifier.GetExpectedDisplay(m.arguments).iconVariation, masked))));
    }

    static private Virial.Media.GUIWidget GetOverlay(AvoidedAssignment assignment, DefinedAssignable assignable)
    {
        var modifier = assignment.Modifiers.FirstOrDefault(m => m.modifier == assignable);
        return GUI.API.RawText(GUIAlignment.Left, GUI.API.GetAttribute(AttributeAsset.OverlayContent), modifier.modifier?.GetExpectedDisplay(modifier.arguments).displayName ?? assignable.DisplayColoredName);
    }

    static private Virial.Media.GUIWidget GetList(AvoidedAssignment[] assignments)
    {
        const float RowHeight = 0.23f;

        TextAttribute GetAttribute(float width) => new(GUI.API.GetAttribute(AttributeAsset.DocumentStandard)) { Size = new(width, 6f), Wrapping = false };
        var nameAttr = GetAttribute(1.8f);
        var roleAttr = GetAttribute(3.2f);

        Virial.Media.GUIWidget GetColumn(Func<AvoidedAssignment, Virial.Media.GUIWidget> cell) =>
            GUI.API.VerticalHolder(GUIAlignment.Center, assignments.Select(a => GUI.API.HorizontalHolder(GUIAlignment.Left, [cell.Invoke(a)], RowHeight)));

        return GUI.API.HorizontalHolder(GUIAlignment.Center,
            GetColumn(a => GUI.API.RawText(GUIAlignment.Left, nameAttr, a.ColoredName)),
            GUI.API.HorizontalMargin(0.2f),
            GetColumn(a => GUI.Instance.LinkedText(GUIAlignment.Left, roleAttr, ToText(a, true), assignable => GetOverlay(a, assignable))));
    }

    static private Virial.Media.GUIWidget GetWidget(AvoidedFuture future)
    {
        var centerAttr = new TextAttribute(GUI.Instance.GetAttribute(AttributeParams.StandardBaredNonFlexible)) { FontSize = new(1.4f, 0.6f, 1.4f), Size = new(6f, 0.25f) };
        var myAttr = new TextAttribute(GUI.Instance.GetAttribute(AttributeParams.StandardBared)) { FontSize = new(2f, 0.8f, 2f), Size = new(6f, 1f) };

        var avoiderText = Language.Translate("ui.futureAvoidance.avoider").Replace("%PLAYER%", future.AvoiderName);
        var mine = future.Assignments.FirstOrDefault(a => a.PlayerId == PlayerControl.LocalPlayer.PlayerId);
        return GUI.API.VerticalHolder(GUIAlignment.Center, [
            GUI.API.LocalizedText(GUIAlignment.Center, GUI.API.GetAttribute(AttributeAsset.OverlayTitle), "ui.futureAvoidance.title"),
            GUI.API.RealtimeText(GUIAlignment.Center, centerAttr, () => avoiderText + (FutureAvoidance.IndexOf(future) is >= 0 and var index ? $" ({index + 1}/{FutureAvoidance.History.Count})" : ""), 1),
            GUI.API.VerticalMargin(0.1f),
            mine == null ? null : GUI.API.RawText(GUIAlignment.Center, myAttr, Language.Translate("ui.futureAvoidance.you").Replace("%ROLE%", ToText(mine, false))),
            GUI.API.VerticalMargin(0.1f),
            new GUIScrollView(GUIAlignment.Center, ListSize, () => GUI.API.VerticalHolder(GUIAlignment.Left, [GetList(future.Assignments)], ListSize.x)),
            GUI.API.VerticalMargin(0.08f),
            GetAvoidButton()], WindowSize.x);
    }
}
