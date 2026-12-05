using AmongUs.Data;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace NebulaAndroid.Patches;

/// <summary>
/// NoS (Android) ではジョイスティック操作のみをサポートする。
/// 右スティック (HudManager.joystickR) はジョイスティック操作時にしか生成されず、
/// タッチ操作 (ScreenJoystick) では null のまま参照されて毎フレーム例外が発生するため。
/// </summary>
[HarmonyPatch(typeof(HudManager), nameof(HudManager.SetTouchType))]
public static class ForceVirtualJoystickPatch
{
    public static void Prefix([HarmonyArgument(0)] ref ControlTypes type)
    {
        if (type != ControlTypes.ScreenJoystick) return;

        type = ControlTypes.VirtualJoystick;
        if (DataManager.Settings.Input.InputMode == ControlTypes.ScreenJoystick)
            DataManager.Settings.Input.InputMode = ControlTypes.VirtualJoystick;
    }
}

/// <summary>
/// 設定画面の「操作」から操作方法の選択とジョイスティックサイズを取り除き、案内文を表示する。
/// </summary>
[HarmonyPatch(typeof(OptionsMenuBehaviour), nameof(OptionsMenuBehaviour.UpdateButtons))]
public static class HideControlTypeOptionsPatch
{
    private const string NoticeName = "NoSJoystickOnlyNotice";

    public static void Postfix(OptionsMenuBehaviour __instance)
    {
        if (DataManager.Settings.Input.InputMode == ControlTypes.ScreenJoystick)
            DataManager.Settings.Input.InputMode = ControlTypes.VirtualJoystick;

        var joystickButton = __instance.JoystickButton.transform.parent;
        var touchButton = __instance.TouchButton.transform.parent;

        joystickButton.gameObject.SetActive(false);
        touchButton.gameObject.SetActive(false);
        __instance.JoystickSizeSlider.gameObject.SetActive(false);

        var parent = joystickButton.parent;
        if (parent.FindChild(NoticeName)) return;

        var template = joystickButton.GetComponentInChildren<TextMeshPro>(true);
        if (!template) return;

        var notice = GameObject.Instantiate(template, parent);
        notice.name = NoticeName;
        foreach (var translator in notice.GetComponents<TextTranslatorTMP>()) GameObject.Destroy(translator);
        notice.gameObject.SetActive(true);

        var left = joystickButton.localPosition;
        var right = touchButton.localPosition;
        notice.transform.localPosition = new Vector3((left.x + right.x) * 0.5f, (left.y + right.y) * 0.5f, left.z);
        notice.transform.localScale = joystickButton.localScale;
        notice.rectTransform.sizeDelta = new Vector2(Mathf.Abs(right.x - left.x) + 2.5f, notice.rectTransform.sizeDelta.y);
        notice.alignment = TextAlignmentOptions.Center;
        notice.fontStyle = FontStyles.Normal;
        notice.text = Language.Translate("mobile.options.joystickOnly");
    }
}
