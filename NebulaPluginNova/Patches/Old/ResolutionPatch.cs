using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Virial.Runtime;

namespace Nebula.Patches;

[HarmonyPatch(typeof(ResolutionManager), nameof(ResolutionManager.SetResolution))]
internal static class ResolutionManagerSetResolutionPatch
{
    public static void Postfix()
    {
        //解像度はフレームの終わりに変わる
        NebulaManager.Instance.StartDelayAction(0.1f, AmongUsLLImpl.Instance.OnScreenSizeChanged);
    }
}