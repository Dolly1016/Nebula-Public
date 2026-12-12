#if ANDROID
using AmongUs.Data;
using Nebula.Behavior;

namespace Nebula.Utilities;

public static class AndroidInputHelper
{
    public static bool IsJoystickMode => DataManager.Settings.Input.InputMode == ControlTypes.VirtualJoystick;

    public static bool IsMouseMode => !IsJoystickMode;

    public static void ShowOnlyInMouseMode(GameObject obj)
    {
        var renderers = obj.GetComponentsInChildren<Renderer>(true);
        var colliders = obj.GetComponentsInChildren<Collider2D>(true);
        bool? lastShown = null;

        void Update()
        {
            bool shown = IsMouseMode;
            if (lastShown == shown) return;
            lastShown = shown;
            foreach (var r in renderers) if (r) r.enabled = shown;
            foreach (var c in colliders) if (c) c.enabled = shown;
        }

        var script = obj.AddComponent<ScriptBehaviour>();
        script.UpdateHandler += Update;
        Update();
    }
}
#endif
