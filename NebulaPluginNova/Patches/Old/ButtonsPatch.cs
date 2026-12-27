using MS.Internal.Xml.XPath;
using Nebula.Game.Statistics;
using Virial;
using Virial.Events;
using Virial.Events.Player;

namespace Nebula.Patches;

[HarmonyPatch(typeof(SabotageButton), nameof(SabotageButton.Refresh))]
public static class SabotageButtonPatch
{
    static bool Prefix(SabotageButton __instance)
    {
        try
        {
            if (!AmongUsLLImpl.TryGetLocalPlayer(out var localPlayer) || localPlayer.inVent || !AmongUsLLImpl.GameManagerInstance.SabotagesEnabled() || localPlayer.petting)
                __instance.SetDisabled();
            else
                __instance.SetEnabled();
        }catch
        {
            __instance.SetDisabled();
        }
        return false;
    }
}

[HarmonyPatch(typeof(SabotageButton), nameof(SabotageButton.DoClick))]
public static class SabotageButtonDoClickPatch
{
    static bool Prefix(SabotageButton __instance)
    {
        if (!(GamePlayer.LocalPlayer?.CanInvokeSabotage ?? false)) return false;
        if (!AmongUsLLImpl.TryGetLocalPlayer(out var localPlayer)) return false;
        if (localPlayer.inVent) return false;
        if (!AmongUsLLImpl.GameManagerInstance.SabotagesEnabled()) return false;

        AmongUsLLImpl.HudManagerInstance.ToggleMapVisible(new MapOptions{ Mode = MapOptions.Modes.Sabotage });

        return false;
    }
}

// HnS無効にしているので不要？
/*
[HarmonyPatch(typeof(AdminButton), nameof(AdminButton.Refresh))]
public static class AdminButtonPatch
{
    static bool Prefix(AdminButton __instance)
    {
        try
        {
            if (!(GameManager.Instance == null))
            {
                LogicGameFlowHnS logicGameFlowHnS = GameManager.Instance.LogicFlow.TryCast<LogicGameFlowHnS>()!;
                if (logicGameFlowHnS != null)
                {
                    __instance.useable = logicGameFlowHnS.SeekerAdminMapEnabled(AmongUsLLImpl.LocalPlayer);
                    if (!__instance.useable || AmongUsUtil.MapIsOpen)
                        __instance.SetDisabled();
                    else
                        __instance.SetEnabled();
                }
            }
        }catch
        {
            __instance.SetDisabled();
        }
        return false;
    }
}
*/

[HarmonyPatch(typeof(HudManager), nameof(HudManager.SetHudActive), typeof(PlayerControl), typeof(RoleBehaviour), typeof(bool))]
public static class HudActivePatch
{
    internal class HudActiveChangeEvent : Virial.Events.Event
    {
        public HudActiveChangeEvent() { }
    }

    static bool Prefix(HudManager __instance,[HarmonyArgument(0)]PlayerControl localPlayer, [HarmonyArgument(1)]RoleBehaviour role, [HarmonyArgument(2)]bool isActive)
    {
        __instance.UpdateHudContent();

        var bridge = AmongUsLLImpl.HudManagerBridge;
        bridge.UseButtonParentObj.SetActive((NebulaGameManager.Instance?.GameMode?.ShowButtons ?? true) && isActive && !MeetingHud.Instance.AsBoolFast());
        bridge.TaskPanelObj.SetActive(isActive);
        bridge.RoomTrackerObj.SetActive(isActive);
        __instance.joystick?.ToggleVisuals(isActive);
        __instance.ToggleRightJoystick(isActive);

        GameOperatorManager.Instance?.Run(new HudActiveChangeEvent());
        return false;
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.Revive))]
public static class RevivePatch
{
    static bool Prefix(PlayerControl __instance)
    {
        __instance.Data.IsDead = false;
        (GamePlayer.GetPlayer(__instance.PlayerId) as PlayerModInfo)?.UpdateModDead(false);
        __instance.gameObject.layer = LayerMask.NameToLayer("Players");
        __instance.MyPhysics.ResetMoveState(true);
        __instance.clickKillCollider.enabled = true;
        var cosmetics = __instance.cosmetics;
        cosmetics.SetPetSource(__instance);
        cosmetics.SetNameMask(true);
        if (__instance.AmOwner)
        {
            if (AmongUsLLImpl.TryGetHudManager(out var hudManager, out var bridge))
            {
                bridge.ShadowQuadObj.SetActive(true);
                hudManager.SetHudActive(true);
                bridge.Chat.ForceClosed();
                bridge.Chat.SetVisible(false);
            }
        }

        return false;
    }
}


[HarmonyPatch(typeof(VentButton), nameof(VentButton.DoClick))]
public static class VentClickPatch
{
    static bool Prefix(VentButton __instance)
    {
        if ((!AmongUsLLImpl.LocalPlayer.inVent) && (GamePlayer.LocalPlayer?.Unbox().Role?.VentCoolDown?.IsProgressing ?? false))
            return false;

        if (__instance.currentTarget != null)
        {
            var role = GamePlayer.LocalPlayer!.Role;
        }

        return true;
    }
}

[HarmonyPatch(typeof(KillButton), nameof(KillButton.DoClick))]
public static class KillButtonClickPatch
{
    static bool Prefix(KillButton __instance)
    {
        if (__instance.enabled && NebulaGameManager.Instance?.KillButtonTracker?.CurrentTarget != null && !__instance.isCoolingDown && __instance.graphic.color.a > 0.9f && !AmongUsLLImpl.LocalPlayer.Data.IsDead && AmongUsLLImpl.LocalPlayer.CanMove)
        {
            var target = NebulaGameManager.Instance?.KillButtonTracker?.CurrentTarget!;
            var cancelable = GameOperatorManager.Instance?.Run(new PlayerTryVanillaKillLocalEvent(GamePlayer.LocalPlayer!, target));
            if (!(cancelable?.IsCanceled ?? false))
            {
                //キャンセルされなければキルを実行する
                GamePlayer.LocalPlayer?.MurderPlayer(target, PlayerState.Dead, EventDetail.Kill, Virial.Game.KillParameter.NormalKill);
            }

            //クールダウンをリセットする
            if (cancelable?.ResetCooldown ?? false) NebulaAPI.CurrentGame?.KillButtonLikeHandler.StartCooldown();

            __instance.SetTarget(null);
        }
        return false;
    }
}

[HarmonyPatch(typeof(KillButton), nameof(KillButton.SetTarget))]
public static class KillButtonSetTargetPatch
{
    static bool Prefix(KillButton __instance)
    {
        return __instance.gameObject.active;
    }
}

[HarmonyPatch(typeof(RoleBehaviour), nameof(RoleBehaviour.InitializeAbilityButton))]
class BlockInitializeAbilityButtonPatch
{
    static bool Prefix(RoleBehaviour __instance)
    {
        HudManager.Instance.AbilityButton.gameObject.SetActive(false);
        return false;
    }
}

//アドミンボタンだけつけないように変更
[HarmonyPatch(typeof(RoleBehaviour), nameof(RoleBehaviour.Initialize))]
class BlockInitializePatch
{
    static bool Prefix(RoleBehaviour __instance, [HarmonyArgument(0)] PlayerControl player)
    {
        __instance.Player = player;
        if (!player.AmOwner) return false;

        if (AmongUsLLImpl.TryGetHudManager(out var hudManager, out var bridge))
        {
            if (__instance.IsImpostor)
            {
                if (__instance.CanUseKillButton)
                {
                    bridge.KillButton.Show();
                    if (player.killTimer < 10f) player.SetKillTimer(10f);
                }
                bridge.SabotageButton.Show();
                bridge.ImpostorVentButton.Show();
            }
            hudManager.SetHudActive(player, __instance, true);
        }
        PlayerNameColor.SetForRoleDirectly(player, __instance);
        __instance.InitializeAbilityButton();

        return false;
    }
}

[HarmonyPatch(typeof(ReportButton), nameof(ReportButton.DoClick))]
public static class ReportButtonClickPatch
{
    static bool Prefix(ReportButton __instance)
    {
        var info = GamePlayer.LocalPlayer;
        if (info == null) return true;

        if (NebulaGameManager.Instance?.LocalStatus?.CannotReportOrSuppressed ?? false) return false;

        if (info.IsDived || info.IsBlown) return false;
        return true;
    }
}

[HarmonyPatch(typeof(UseButton), nameof(UseButton.SetFromSettings))]
class UseButtonSettingsPatch
{
    public static void Postfix(UseButton __instance, [HarmonyArgument(0)] UseButtonSettings settings)
    {
        if((int)settings.Text == ModStringNames.Marketplace)
        {
            __instance.buttonLabelText.text = Language.Translate("button.label.marketplace");
        }
        else if((int)settings.Text == ModStringNames.FutureAvoidance)
        {
            __instance.buttonLabelText.text = Language.Translate("button.label.futureAvoidance");
        }
    }
}