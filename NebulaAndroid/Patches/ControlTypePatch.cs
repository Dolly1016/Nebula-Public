using AmongUs.Data;
using HarmonyLib;
using Nebula.Utilities;

namespace NebulaAndroid.Patches;

[HarmonyPatch(typeof(OptionsMenuBehaviour), nameof(OptionsMenuBehaviour.UpdateButtons))]
public static class JoystickSizeSliderPatch
{
    public static void Postfix(OptionsMenuBehaviour __instance) => ShowJoystickSizeSlider(__instance);

    internal static void ShowJoystickSizeSlider(OptionsMenuBehaviour menu)
    {
        var slider = menu.JoystickSizeSlider;
        if (!slider) return;
        slider.gameObject.SetActive(true);

        bool enabled = AndroidInputHelper.IsJoystickMode;
        slider.enabled = enabled;
        if (enabled) slider.SetEnabledColors(); else slider.SetDisabledColors();
        slider.Value = menu.JoystickSizes.ReverseLerp(DataManager.Settings.Input.TouchJoystickSize);
    }
}

/// <summary>
/// バニラは言語の切り替え時などにジョイスティックサイズのスライダーを隠すため、再表示する。
/// </summary>
[HarmonyPatch(typeof(OptionsMenuBehaviour), nameof(OptionsMenuBehaviour.ResetText))]
public static class ShowJoystickSizeSliderPatch
{
    public static void Postfix(OptionsMenuBehaviour __instance) => JoystickSizeSliderPatch.ShowJoystickSizeSlider(__instance);
}
