using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Nebula.Behavior;
using Virial.Game;

namespace Nebula.Modules;

/// <summary>
/// The Fungleのキノコカオス。見た目の変更にNoSのOutfitを使用します。
/// </summary>
[NebulaRPCHolder]
internal static class FungleOutfitSabotage
{
    private const string OutfitTagName = "MushroomMixup";
    private const int OutfitIdNum = 1;
    private const byte Empty = byte.MaxValue;
    private const int DataLength = 6;
    private const float SyncInterval = 2f;

    static private bool isRunning = false;
    static private readonly HashSet<byte> mixedPlayers = [];

    static public void SetUp(ShipStatus ship)
    {
        isRunning = false;
        mixedPlayers.Clear();
        GetSystem(ship)!.secondsForAutoHeal = GeneralConfigurations.FungleMushroomMixupDurationOption.CurrentValue;
    }

    static private MushroomMixupSabotageSystem? GetSystem(ShipStatus ship) =>
        ship.AsBoolFast() && ship.Systems.TryGetValue(SystemTypes.MushroomMixupSabotage, out var system) ? system.TryCast<MushroomMixupSabotageSystem>() : null;

    static private byte RandomIndex(float emptyChance, int length) =>
        length == 0 || System.Random.Shared.NextSingle() < emptyChance ? Empty : (byte)System.Random.Shared.Next(length);

    static internal void HostTrigger(MushroomMixupSabotageSystem system)
    {
        var players = GamePlayer.AllPlayers.Where(p => !p.IsDead && !p.IsDisconnected).ToArray();
        var skinOwners = GamePlayer.AllPlayers.DistinctBy(p => p.DefaultOutfit.outfit.SkinId).Select(p => p.PlayerId).ToArray();

        List<byte> data = [];
        foreach (var player in players)
        {
            var others = players.Where(p => p != player).ToArray();
            var skin = RandomIndex(system.skinEmptyChance, skinOwners.Length);
            data.Add(player.PlayerId);
            data.Add((others.Length > 0 ? others.Random() : player).PlayerId);
            data.Add(RandomIndex(system.hatEmptyChance, system.hatIds.Length));
            data.Add(RandomIndex(system.visorEmptyChance, system.visorIds.Length));
            data.Add(skin == Empty ? Empty : skinOwners[skin]);
            data.Add(RandomIndex(system.petEmptyChance, system.petIds.Length));
        }
        RpcMixUp.Invoke(data.ToArray());
        system.IsDirty = true;
    }

    static private readonly RemoteProcess<byte[]> RpcMixUp = new("MushroomMixup", (data, _) =>
    {
        var system = GetSystem(AmongUsLLImpl.ShipStatusInstance);
        if (system == null) return;

        isRunning = true;
        system.currentSecondsUntilHeal = system.secondsForAutoHeal;
        system.syncTimer = 0f;

        for (int i = 0; i + DataLength <= data.Length; i += DataLength)
        {
            var player = GamePlayer.GetPlayer(data[i]);
            if (player == null || player.IsDead) continue;
            MixUp(system, player, GenerateOutfit(system, player, data.AsSpan(i, DataLength)));
        }

        var localPlayer = AmongUsLLImpl.LocalPlayer;
        if (!localPlayer.Data.IsDead)
        {
            if (FindTask(localPlayer) == null) localPlayer.AddSystemTask(SystemTypes.MushroomMixupSabotage);
            system.screenTint.Activate();
        }
        PlayEffect(system.activateSfx);
    });

    static private OutfitDefinition GenerateOutfit(MushroomMixupSabotageSystem system, GamePlayer player, ReadOnlySpan<byte> data)
    {
        static string Get(Il2CppStringArray ids, byte index, string empty) => index < ids.Length ? ids[index] : empty;

        OutfitDefinition.OutfitId id = new(player.PlayerId, OutfitIdNum);
        OutfitDefinition outfit = new(id, new NetworkedPlayerInfo.PlayerOutfit()
        {
            PlayerName = "",
            ColorId = (GamePlayer.GetPlayer(data[1]) ?? player).DefaultOutfit.outfit.ColorId,
            HatId = Get(system.hatIds, data[2], "hat_NoHat"),
            VisorId = Get(system.visorIds, data[3], "visor_EmptyVisor"),
            SkinId = (data[4] == Empty ? null : GamePlayer.GetPlayer(data[4]))?.DefaultOutfit.outfit.SkinId ?? "skin_None",
            PetId = Get(system.petIds, data[5], "pet_EmptyPet"),
            NamePlateId = "nameplate_NoPlate"
        }, []) { CanSeeNameForKiller = true };
        NebulaGameManager.Instance!.OutfitMap[id] = outfit;
        return outfit;
    }

    static private void MixUp(MushroomMixupSabotageSystem system, GamePlayer player, OutfitDefinition outfit)
    {
        mixedPlayers.Add(player.PlayerId);
        PlayCloud(system, player, AmongUsLLImpl.ShipStatusInstance.CosmeticsCache.CoPopulateFromOutfit(outfit.outfit), () =>
        {
            if (!isRunning || !mixedPlayers.Contains(player.PlayerId)) return;
            player.Unbox().AddOutfit(new(outfit, OutfitTagName, OutfitPriority.MushroomMixup, true));
        });
    }

    static private void PlayCloud(MushroomMixupSabotageSystem system, GamePlayer player, Il2CppSystem.Collections.IEnumerator? doWhileAnimating, Action doInsideCloud)
    {
        var cloud = GameObject.Instantiate(system.playerAnimationPrefab, player.VanillaPlayer.transform, false);
        cloud.SetPlayer(player.VanillaPlayer);

        //透明なプレイヤーの居場所を隠す
        void HideIfInvisible()
        {
            if (player.Unbox().IsInvisible) cloud.sprite.enabled = false;
        }
        HideIfInvisible();
        cloud.gameObject.AddComponent<ScriptBehaviour>().UpdateHandler += HideIfInvisible;

        cloud.StartAnimation(doWhileAnimating, doInsideCloud);
    }

    static private PlayerTask? FindTask(PlayerControl player) => player.myTasks.Find((Il2CppSystem.Predicate<PlayerTask>)(t => t.TaskType == TaskTypes.MushroomMixupSabotage));

    static private void PlayEffect(AudioClip clip)
    {
        SoundManager.Instance.PlaySound(clip, false, 1f, null);
        VibrationManager.Vibrate(0.3f, 0.3f, 1f, VibrationManager.VibrationFalloff.Linear);
    }

    static internal void Update(MushroomMixupSabotageSystem system, float deltaTime)
    {
        if (isRunning)
        {
            mixedPlayers.RemoveWhere(id =>
            {
                var player = GamePlayer.GetPlayer(id);
                if (player == null || player.IsDisconnected) return true;
                if (!player.IsDead) return false;
                player.Unbox().RemoveOutfit(OutfitTagName);
                return true;
            });
        }

        if (system.IsActive)
        {
            system.currentSecondsUntilHeal -= deltaTime;
            system.syncTimer += deltaTime;
            if (system.syncTimer > SyncInterval)
            {
                system.syncTimer = 0f;
                system.IsDirty = true;
            }
        }

        if (isRunning && !system.IsActive) Finish(system);
    }

    static private void Finish(MushroomMixupSabotageSystem system)
    {
        isRunning = false;
        bool inMeeting = MeetingHud.Instance.AsBoolFast();

        foreach (var id in mixedPlayers)
        {
            var player = GamePlayer.GetPlayer(id);
            if (player == null) continue;
            if (inMeeting)
                player.Unbox().RemoveOutfit(OutfitTagName);
            else
                PlayCloud(system, player, null, () => player.Unbox().RemoveOutfit(OutfitTagName));
        }
        mixedPlayers.Clear();

        var localPlayer = AmongUsLLImpl.LocalPlayer;
        var task = FindTask(localPlayer);
        if (task != null) localPlayer.RemoveTask(task);

        if (system.screenTint.meshRenderer.enabled) system.screenTint.Deactivate();
        if (!inMeeting) PlayEffect(system.deactivateSfx);
    }
}

[HarmonyPatch(typeof(MushroomMixupSabotageSystem), nameof(MushroomMixupSabotageSystem.UpdateSystem))]
internal static class MushroomMixupTriggerPatch
{
    static bool Prefix(MushroomMixupSabotageSystem __instance, [HarmonyArgument(1)] Hazel.MessageReader msgReader)
    {
        if (msgReader.ReadByte() == (byte)MushroomMixupSabotageSystem.Operation.TriggerSabotage && AmongUsLLImpl.AmongUsClientInstance.AmHost)
            FungleOutfitSabotage.HostTrigger(__instance);
        return false;
    }
}

[HarmonyPatch(typeof(MushroomMixupSabotageSystem), nameof(MushroomMixupSabotageSystem.Deteriorate))]
internal static class MushroomMixupDeterioratePatch
{
    static bool Prefix(MushroomMixupSabotageSystem __instance, [HarmonyArgument(0)] float deltaTime)
    {
        FungleOutfitSabotage.Update(__instance, deltaTime);
        return false;
    }
}
