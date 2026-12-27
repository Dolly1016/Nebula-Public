using AmongUs.GameOptions;
using InnerNet;
using Nebula.Behavior;
using UnityEngine.ResourceManagement.AsyncOperations;
using Virial;
using Virial.Assignable;

namespace Nebula.Patches;

public static class AdjustedNumImpostorsModded
{
    public static int GetAdjustedNumImpostorsModded(this AmongUs.GameOptions.IGameOptions options, int players)
    {
        int numImpostors = AmongUsLLImpl.CurrentGameOptionsInstance.NumImpostors;
        int num = 3;
        int[] intArray = ModdedOptionValues.MaxImpostors;
        if (intArray != null && players < intArray.Length)
        {
            num = intArray[players];
        }
        return Mathn.Clamp(numImpostors, 0, num);//0を許容する。
    }
}

[HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.CoStartGameHost))]
public static class GameStartHostPatch { 
    static bool Prefix(AmongUsClient __instance, ref Il2CppSystem.Collections.IEnumerator __result)
    {
        var alternativeRoutine = GeneralConfigurations.CurrentGameMode.GetAlternativeRoutine(true);
        if (alternativeRoutine == null) return true;

        if (AmongUsLLImpl.LobbyInstance.AsBoolFast()) AmongUsLLImpl.LobbyInstance.Despawn();
        
        __result = alternativeRoutine.WrapToIl2Cpp();
        return false;
    }
}

[HarmonyPatch(typeof(AmongUsClient._CoStartGameClient_d__30), nameof(AmongUsClient._CoStartGameClient_d__30.MoveNext))]
public static class GameStartClientPatch
{
    static private AmongUsClient._CoStartGameClient_d__30? cache = null;
    static private Il2CppSystem.Collections.IEnumerator? alternativeCoroutine = null;
    static bool Prefix(AmongUsClient._CoStartGameClient_d__30 __instance, ref bool __result)
    {
        if(cache != __instance)
        {
            cache = __instance;
            alternativeCoroutine = GeneralConfigurations.CurrentGameMode.GetAlternativeRoutine(false)?.WrapToIl2Cpp();

            //ロビーの削除だけはやる
            if(alternativeCoroutine != null && AmongUsLLImpl.LobbyInstance.AsBoolFast()) AmongUsLLImpl.LobbyInstance.Despawn();
        }

        if(alternativeCoroutine != null)
        {
            __result = alternativeCoroutine.MoveNext();
            __instance.__2__current = alternativeCoroutine.Current;
            return false;
        }
        return true;
    }
}

[NebulaRPCHolder]
file static class RoleRpcs
{
    readonly internal static RemoteProcess RpcRemoveDisconnected = new("RemoveDisconnectedPlayers", m =>
    {
        GameData.Instance.RemoveDisconnectedPlayers();
    }, false);
}

[HarmonyPatch(typeof(RoleManager), nameof(RoleManager.SelectRoles))]
public static class InitializeRolePatch
{
    //AlternativeRoutineを使用しない場合ここに到達する。
    static bool Prefix(RoleManager __instance)
    {
        if (!GameData.Instance.AsBoolFast(out var gameData)) return false; // 例外パターン

        bool anyoneDisconnected = gameData.AllPlayers.GetFastEnumerator().Any(p => p.AsBoolFast(out var data) && data.Disconnected);

        if (anyoneDisconnected) RoleRpcs.RpcRemoveDisconnected.Invoke();
        

        //ロール割り当て
        DecideImpostors(out var impostors, out var others);

        NebulaGameManager.Instance!.RoleAllocator = GeneralConfigurations.CurrentGameMode.InstantiateRoleAllocator();
        NebulaGameManager.Instance.RoleAllocator.Assign(impostors, others);
        

        return false;
    }

    static internal void DecideImpostors(out List<byte> impostors, out List<byte> others)
    {
        var players = PlayerControl.AllPlayerControls.GetFastEnumerator().OrderBy(p => AssignmentRandom.Instance.Next()).ToList();
        //var players = PlayerControl.AllPlayerControls.GetFastEnumerator().OrderBy(p => p.AmOwner ? 0 : (p.PlayerId + 1)).ToList();

        int adjustedNumImpostors = GameOptionsManager.Instance.CurrentGameOptions.GetAdjustedNumImpostorsModded(PlayerControl.AllPlayerControls.Count);

        impostors = new();
        others = new();

        for (int i = 0; i < players.Count; i++)
            if (i < adjustedNumImpostors)
                impostors.Add(players[i].PlayerId);
            else
                others.Add(players[i].PlayerId);
    }
}

[HarmonyPatch(typeof(GameManager), nameof(GameManager.StartGame))]
public static class StartGamePatch
{
    static void Postfix(GameManager __instance)
    {
        __instance.ShouldCheckForGameEnd = false;
    }
}

[HarmonyPatch(typeof(RoleManager),nameof(RoleManager.AssignRoleOnDeath))]
public static class SetGhostRolePatch
{
    static bool Prefix()
    {
        return false;
    }
}

[HarmonyPatch(typeof(GameManager), nameof(GameManager.CheckTaskCompletion))]
static class CheckTaskCompletionPatch
{
    static bool Prefix(GameManager __instance,ref bool __result)
    {
        __result = false;
        return false;
    }
}

[HarmonyPatch(typeof(GameManager), nameof(GameManager.CheckEndGameViaTasks))]
static class CheckEndGameViaTasksPatch
{
    static bool Prefix(GameManager __instance, ref bool __result)
    {
        __result = false;
        return false;
    }
}

[HarmonyPatch(typeof(LogicGameFlowNormal), nameof(LogicGameFlowNormal.IsGameOverDueToDeath))]
public static class BlockGameOverPatch
{
    public static bool Prefix(LogicGameFlowNormal __instance, ref bool __result)
    {
        __result = false;
        return false;
    }
}

[HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.CoCreateOnlineGame))]
static class CreateOnlineGamePatch
{
    static void Prefix(AmongUsClient __instance)
    {
        ConfigurationValues.RestoreAll();
    }
}

/*
[HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.CoStartGameHost))]
static class CoStartGameHostPatch
{
    static void Postfix(AmongUsClient __instance, ref Il2CppSystem.Collections.IEnumerator __result)
    {
        var original = __result;
        System.Collections.IEnumerator CoStartGameHostMod()
        {
            byte originalMapId = AmongUsUtil.GetCurrentNormalOption().MapId;
            //GameOptionsManager.Instance.normalGameHostOptions.MapId = 1;
            //ここで、マップをスポーンさせる前にランダムマップ生成用のパラメータを共有する
            yield return original;
            AmongUsUtil.GetCurrentNormalOption().MapId = originalMapId;
        }

        __result = CoStartGameHostMod().WrapToIl2Cpp();
    }
}
*/
