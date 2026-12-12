using AmongUs.Data;
using Nebula.Behavior;
using Nebula.Game.Statistics;
using Nebula.Modules.Cosmetics;
using System.Text;
using Virial.DI;
using Virial.Events.Player;
using static Nebula.Modules.HelpScreen;

namespace Nebula.Patches;


[HarmonyPatch(typeof(HudManager), nameof(HudManager.Start))]
public static class HudManagerStartPatch
{
    static void Prefix(HudManager __instance)
    {
        NebulaGameManager.Instance?.Abandon();
    }
    static void Postfix(HudManager __instance)
    {
        DIManager.Instance.Instantiate<Virial.Game.Game>();
        
        var renderer = UnityHelper.CreateObject<SpriteRenderer>("Light(Dummy)", AmongUsUtil.GetShadowCollab().ShadowCamera.transform, new Vector3(0, 0, -4f), LayerExpansion.GetDrawShadowsLayer());
        renderer.sprite = VanillaAsset.FullScreenSprite;
        renderer.material.shader = NebulaAsset.StoreBackShader;
        renderer.color = Color.clear;
        
        __instance.TaskPanel.transform.localPosition = new(0, 0, 0);

        IEnumerator CoUpdatePos(NotificationPopper popper)
        {
            void UpdateZ(float z)
            {
                var edge = popper.aspectPosition.DistanceFromEdge;
                edge.z = z;
                popper.aspectPosition.DistanceFromEdge = edge;
            }
            while (true)
            {
                if (AmongUsLLImpl.LobbyInstance.AsBoolFast()) UpdateZ(-34f);
                if (AmongUsLLImpl.ShipStatusInstance.AsBoolFast()) UpdateZ(-800f);
                yield return null;
            }
        }
        __instance.Notifier.StartCoroutine(CoUpdatePos(__instance.Notifier).WrapToIl2Cpp());
    }
}

#if ANDROID
[HarmonyPatch(typeof(HudManager), nameof(HudManager.SetTouchType))]
public static class SetJoyStickSizePatch
{
    public static void Postfix(HudManager __instance, [HarmonyArgument(0)] ControlTypes type)
    {
        if(type == ControlTypes.VirtualJoystick)
        {
            if (__instance.joystickR == null)
            {
                MonoBehaviour monoBehaviour2 = GameObject.Instantiate<MonoBehaviour>(__instance.RightVJoystick);
                if (monoBehaviour2 != null)
                {
                    monoBehaviour2.transform.SetParent(__instance.transform, false);
                    __instance.joystickR = monoBehaviour2.GetComponent<VirtualJoystick>();
                    __instance.joystickR.ToggleVisuals(LobbyBehaviour.Instance == null);
                }
            }

            VirtualJoystickLayout.Apply(__instance);
        }
    }
}

[HarmonyPatch(typeof(HudManager), nameof(HudManager.SetJoystickSize))]
public static class SetJoystickSizePatch
{
    public static void Postfix(HudManager __instance) => VirtualJoystickLayout.Apply(__instance);
}

public static class VirtualJoystickLayout
{
    private const float BaseScale = 0.85f;
    public const float FullLargeAreaSize = 1.5f;

    private static float CurrentSize => DataManager.Settings.Input.TouchJoystickSize;
    public static float AreaProgress => Mathf.Clamp01((CurrentSize - 1f) / (FullLargeAreaSize - 1f));

    private static readonly Vector2 BaseDistance = new(0.7f, 0.64f);

    public static void Apply(HudManager hud)
    {
        float size = CurrentSize;
        float scale = size * BaseScale;

        if (hud.joystick != null)
        {
            var left = hud.joystick.TryCast<VirtualJoystick>();
            if (left) ApplyTo(left!, size, scale, null);
        }
        if (hud.joystickR) ApplyTo(hud.joystickR, size, scale, AspectPosition.EdgeAlignments.RightBottom);
    }

    private static void ApplyTo(VirtualJoystick joystick, float size, float scale, AspectPosition.EdgeAlignments? alignment)
    {
        var aspectPos = joystick.gameObject.GetComponent<AspectPosition>();
        if (!aspectPos) return;
        if (alignment.HasValue) aspectPos.Alignment = alignment.Value;

        //設定値1.0を超える場合は、画面隅側の外縁の位置が1.0のときと揃うように、大きくなった半径の分だけ内側に寄せる
        float extra = size > 1f ? joystick.OuterRadius * BaseScale * (size - 1f) : 0f;
        aspectPos.DistanceFromEdge = new(BaseDistance.x + extra, BaseDistance.y + extra, -10f);
        aspectPos.transform.localScale = new(scale, scale, 1f);
        aspectPos.AdjustPosition();
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.AdjustLighting))]
public static class SetFlashlightInputMethodPatch
{
    public static bool Prefix() => false;
}
#endif


[HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
public static class HudManagerUpdatePatch
{
    static void Postfix(HudManager __instance)
    {
        __instance.UpdateHudContent();
        NebulaGameManager.Instance?.OnUpdate();
        NebulaGameManager.Instance?.AllPlayerInfo.Do(p => p.Unbox().HudUpdate());

        if ((NebulaGameManager.Instance?.GameMode?.CanOpenHelpScreen ?? true) && !TextField.AnyoneValid &&  NebulaInput.GetInput(Virial.Compat.VirtualKeyInput.Help).KeyDownForAction && !IntroCutscene.Instance.AsBoolFast() && !Minigame.Instance.AsBoolFast() && !ExileController.Instance.AsBoolFast())
        {
            HelpScreen.TryOpenHelpScreen(0);
        }
    }
}


[HarmonyPatch(typeof(HudManager), nameof(HudManager.CoShowIntro))]
public static class HudManagerCoStartGamePatch
{
    static bool Prefix(HudManager __instance,ref Il2CppSystem.Collections.IEnumerator __result)
    {
        IEnumerator GetEnumerator(){
            //UIを閉じる
            NebulaManager.Instance.CloseAllUI();

            while (!ShipStatus.Instance.AsBoolFast())
            {
                yield return null;
            }
            __instance.IsIntroDisplayed = true;
            __instance.FullScreen.transform.localPosition = new Vector3(0f, 0f, -250f);

            var gameManager = AmongUsLLImpl.GameManagerInstance;
            //スタンプの位置を変更
            StampHelpers.SetStampShowerToUnderHud(() => !gameManager.GameHasStarted);

            yield return __instance.ShowEmblem(true);
            IntroCutscene introCutscene = GameObject.Instantiate<IntroCutscene>(__instance.IntroPrefab, __instance.transform);
            yield return introCutscene.CoBegin();

            yield return ModPreSpawnInPatch.ModPreSpawnIn(__instance.transform, GameStatistics.EventVariation.GameStart, EventDetail.GameStart);

            float killCooldown = GeneralConfigurations.UseShortenCooldownAtGameStartOption ? ModAbilityButtonImpl.CoolDownOnGameStart : AmongUsLLImpl.Instance.VanillaKillCooldown;
            AmongUsLLImpl.LocalPlayer.killTimer = killCooldown;
            if (GeneralConfigurations.EmergencyCooldownAtGameStart) AmongUsUtil.SetEmergencyCoolDown(10f, false, false);

            __instance.KillButton.SetCoolDown(killCooldown, AmongUsLLImpl.Instance.VanillaKillCooldown);

            var systems = AmongUsLLImpl.ShipStatusInstance.Systems;
            if (systems.TryGetValue(SystemTypes.Sabotage, out var sabo)) sabo.TryCast<SabotageSystemType>()?.SetInitialSabotageCooldown();
            if (systems.TryGetValue(SystemTypes.Doors, out var door)) door.TryCast<IDoorSystem>()?.SetInitialSabotageCooldown();

            AmongUsLLImpl.LocalPlayer.AdjustLighting();
            yield return __instance.CoFadeFullScreen(Color.black, Color.clear, 0.2f, false);
            __instance.FullScreen.transform.localPosition = new Vector3(0f, 0f, -500f);
            __instance.IsIntroDisplayed = false;
            __instance.CrewmatesKilled.gameObject.SetActive(gameManager.ShowCrewmatesKilled());
            gameManager.StartGame();
        }
        __result = GetEnumerator().WrapToIl2Cpp();

        return false;
    }

}

[HarmonyPatch(typeof(TaskPanelBehaviour), nameof(TaskPanelBehaviour.SetTaskText))]
class TaskTextPatch
{
    public static void Postfix(TaskPanelBehaviour __instance)
    {
        try
        {
            if (PlayerControl.LocalPlayer.AsBoolFast(out var localPlayer))
            {
                string GetEmergencyTasksText()
                {
                    Il2CppSystem.Text.StringBuilder sb = new(), dummy = new();
                    foreach (var task in localPlayer.myTasks.GetFastEnumerator())
                    {
                        if (!PlayerTask.TaskIsEmergency(task)) continue;

                        task.AppendTaskText(dummy);
                        task.AppendTaskText(sb);
                    }
                    return sb.ToString();
                }
                __instance.taskText.text = GameOperatorManager.Instance?.Run(new PlayerTaskTextLocalEvent(GamePlayer.LocalPlayer, __instance.taskText.text, GetEmergencyTasksText)).Text;
            }
        }
        catch { }
    }
}

[HarmonyPatch(typeof(ProgressTracker), nameof(ProgressTracker.Start))]
class ProgressTrackerPatch
{
    public static void Postfix(ProgressTracker __instance)
    {
        __instance.transform.localPosition -= new Vector3(0f, 0f, 25f);//MeetingHudを前に出している分、同じく前に出す。
    }
}