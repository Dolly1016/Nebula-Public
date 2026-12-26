using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using Virial;

namespace Nebula.Patches.BugFix;

/// <summary>
/// 高リフレッシュレートで垂直同期がオンのとき、回す向きの判定が異常に厳しくなる問題。
/// </summary>
[HarmonyPatch(typeof(SafeMinigame), nameof(SafeMinigame.Update))]
internal class SafeMinigameUpdatePatch
{
    static private float elapsedTime = 0f;
    static bool Prefix(SafeMinigame __instance)
    {
        if (__instance.latched[2]) return true; //回転のフェイズが終わっていたらあまり気にしなくてよい。

        if (AmongUsUtil.IsInFastUpdate)
        {
            elapsedTime += Time.deltaTime;
            if (elapsedTime < AmongUsUtil.DeltaTime70) return false;
            elapsedTime = 0f;
            return true;
        }
        return true;
    }
}

[HarmonyPatch(typeof(SafeMinigame), nameof(SafeMinigame.AngleNear))]
internal class SafeMinigameAngleNearPatch
{
    static void Prefix(SafeMinigame __instance, [HarmonyArgument(0)]ref float actual)
    {
        if (actual > 360f) actual -= 360f;
    }
}

[HarmonyPatch(typeof(SafeMinigame), nameof(SafeMinigame.CheckTumblr))]
internal class SafeMinigameCheckTumblrPatch
{
    static private float trackedDir = 0f;
    static private float previousAngle = 0f;
    static private float farthestAngle = 0f;
    static private float retreat = 0f;

    static void Prefix(SafeMinigame __instance, [HarmonyArgument(0)] float delta, [HarmonyArgument(1)] ref float tumRotZ, [HarmonyArgument(3)] int expected)
    {
        if (tumRotZ > 360f) tumRotZ -= 360f;

        float angle = tumRotZ;
        float dir = __instance.lastTumDir;
        if (dir != trackedDir)
        {
            trackedDir = dir;
            farthestAngle = previousAngle;
            retreat = 0f;
        }
        previousAngle = angle;
        if (dir == 0f) return;

        //角度は境目で飛ぶためdeltaで測る
        retreat += delta * dir;
        if (retreat <= 0f)
        {
            retreat = 0f;
            farthestAngle = angle;
        }

        bool willReverse = delta * dir > 0f && Mathn.Abs(__instance.reversalBuffer + delta) > 0.15f;
        if (willReverse && !__instance.AngleNear(angle + 45f, dir, expected, 7f) && __instance.AngleNear(farthestAngle + 45f, dir, expected, 7f))
            tumRotZ = farthestAngle;
    }
}