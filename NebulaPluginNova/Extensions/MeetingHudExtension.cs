using AmongUs.Data;
using AmongUs.InnerNet.GameDataMessages;
using Assets.CoreScripts;
using Epic.OnlineServices.Presence;
using Hazel;
using Nebula.Game.Statistics;
using Nebula.Modules.Cosmetics;
using Nebula.Patches;
using Nebula.Roles.Impostor;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Virial.Events.Game;
using Virial.Events.Game.Meeting;
using Virial.Events.Player;
using Virial.Game;
using Virial.Text;
using static PlayerMaterial;
using static UnityEngine.GraphicsBuffer;

namespace Nebula.Extensions;

[NebulaRPCHolder]
public static class MeetingHudExtension
{
    //タイマーなど、MeetingHudの拡張
    static public float DiscussionTimer = 0f;
    static public float VotingTimer = 0f;
    static public float LeftTime => DiscussionTimer + VotingTimer;
    static public float ResultTimer = 0f;
    static private int CanVoteMask = 0;
    static private int VoteForMask = 0;
    static private int CanUseAbilityMask = 0;
    static private int UseAbilityForMask = 0;
    //会議中に妨害されているプレイヤーのマスク
    static private int JammedMask = 0;
    static private bool localHasVoted = false;
    static internal string SpreaderAndBG = "VoteSpreaderAndBG";

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static private bool CanVoteForByMask(byte playerId) => (VoteForMask & (1 << playerId)) != 0;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static private bool CanUseAbilityForByMask(byte playerId) => (UseAbilityForMask & (1 << playerId)) != 0;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static private bool CanVoteByMask(byte playerId) => (CanVoteMask & (1 << playerId)) != 0;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static private bool CanUseAbilityByMask(byte playerId) => (CanUseAbilityMask & (1 << playerId)) != 0;

    static public bool CanVoteFor(byte playerId) => !(GamePlayer.GetPlayer(playerId)?.IsDead ?? true) && CanVoteForByMask(playerId) && CanUseAbilityForByMask(playerId);
    static public bool CanVoteFor(GamePlayer player) => !player.IsDead && CanVoteForByMask(player.PlayerId) && CanUseAbilityForByMask(player.PlayerId);
    static public bool CanUseAbilityForLocal(GamePlayer player, bool shouldBeAlive) => CanUseAbilityByMask(GamePlayer.LocalPlayer.PlayerId) && (!shouldBeAlive || !player.IsDead) && CanUseAbilityForByMask(player.PlayerId);
    static public bool CanUseAbilityFor(GamePlayer abilityUser, GamePlayer target, bool shouldBeAlive) => CanUseAbilityByMask(abilityUser.PlayerId) && (!shouldBeAlive || !target.IsDead) && CanUseAbilityForByMask(target.PlayerId);
    static public bool HasVote(byte playerId) => CanVoteByMask(playerId);
    static public bool IsJammed(byte playerId) => (JammedMask & (1 << playerId)) != 0;
    static public bool CanSkip = true;
    static public bool ExileEvenIfTie = false;
    static public bool IsObvious = false;
    static public bool CanShowPhotos = true;
    static public float ActionCoolDown = 0f;
    static public bool CanInvokeSomeAction => !(ActionCoolDown > 0f);
    static public int LastSharedCount = 110;

    //自分自身が投票権を持つ場合、True。
    static public bool CanVote { set; get => field && CanVoteByMask(GamePlayer.LocalPlayer!.PlayerId); }
    //自分自身が会議内で能力を使える場合、True。
    static public bool CanUseAbility => CanUseAbilityByMask(GamePlayer.LocalPlayer!.PlayerId);

    static public GamePlayer? LastReporter = null;
    //直近の投票の結果吊られるプレイヤー
    static public GamePlayer[]? ExiledAllModCache = null;
    
    //直近の投票がタイであったかどうか
    static public bool WasTie = false;

    public static void UpdateVotingMask(int mask) => VoteForMask = mask;
    public static void UpdateSealedMask(int mask) => UseAbilityForMask = ~mask;
    public static void AddSealedMask(int mask) => UseAbilityForMask &= ~mask;
    public static void RemoveUsingAbilityMask(int mask) => CanUseAbilityMask &= ~mask;
    public static void UpdateCanVoteMask(int mask) => CanVoteMask = mask;
    public static void RemoveCanVoteMask(int mask) => CanVoteMask &= ~mask;
    public static void AddJammedMask(int mask) => JammedMask |= mask;


    public static void InitMeetingTimer()
    {
        LogicOptionsNormal logicOptionsNormal = GameManager.Instance.LogicOptions.Cast<LogicOptionsNormal>();
        DiscussionTimer = logicOptionsNormal.GetDiscussionTime();
        VotingTimer = logicOptionsNormal.GetVotingTime();
        ResultTimer = 5f;
        VoteForMask = 0xFFFFFFF;
        CanVoteMask = 0xFFFFFFF;
        UseAbilityForMask = 0xFFFFFFF;
        CanUseAbilityMask = 0xFFFFFFF;
        JammedMask = 0;
        localHasVoted = false;
        CanSkip = true;
        ExileEvenIfTie = false;
        IsObvious = false;
        ExiledAllModCache = null;
        CanShowPhotos = true;
        ActionCoolDown = 0f;
        LastSharedCount = 110;

        int penalty = (int)(GeneralConfigurations.DeathPenaltyOption * (float)(NebulaGameManager.Instance?.AllPlayerInfo.Count(p => p.IsDead) ?? 0f));
        if(GeneralConfigurations.IsInEarlyPhase && GamePlayer.AllPlayers.All(p => !p.IsDead))
        {
            penalty += (int)(float)GeneralConfigurations.EarlyDiscussionReductionOption;
        }

        //DiscussionTimerを引けるだけ引いておいて、引き過ぎた分をVotingTimerに繰り越し
        DiscussionTimer -= penalty;
        if (DiscussionTimer < 0f) VotingTimer += DiscussionTimer;

        //0秒を切らないように調整
        DiscussionTimer = Mathn.Max(0f, DiscussionTimer);
        VotingTimer = Mathn.Max(15f, VotingTimer);
    }

    public static void ReflectVotingMask()
    {
        foreach (var p in MeetingHud.Instance.playerStates.GetFastEnumerator())
        {
            if (((1 << p.PlayerId.Value) & VoteForMask) != 0)
                p.SetEnabled();
            else
                p.SetDisabled();
        }

        if (CanSkip && MeetingHud.Instance.CurrentState == MeetingHud.MeetingStates.NotVoted && CanVote)
            MeetingHud.Instance.SkipVoteButton.SetEnabled();
        else
            MeetingHud.Instance.SkipVoteButton.SetDisabled();
    }

    public static void UpdatePlayerState(this MeetingHud meetingHud)
    {
        foreach (PlayerVoteArea pva in meetingHud.playerStates.GetFastEnumerator())
        {
            var p = NebulaGameManager.Instance?.GetPlayer(pva.PlayerId.Value);
            bool isDead = p == null || p.IsDead || p.WillDie;

            if (pva.AmDead == isDead) continue;

            pva.SetDead(isDead);
            pva.Overlay.gameObject.SetActive(isDead);
        }

        ReflectVotingMask();
    }

    public static void ResetPlayerState(this MeetingHud meetingHud)
    {
        if (MeetingHud.Instance.state <= MeetingHud.MeetingStates.Discussion)
        {
            meetingHud.UpdatePlayerState();
            return;
        }

        Reset();

        //自身の投票状態をリセット
        meetingHud.ClearVote(new(GamePlayer.LocalPlayer!.PlayerId), true);

        meetingHud.UpdatePlayerState();

        foreach (PlayerVoteArea voter in meetingHud.playerStates.GetFastEnumerator())
        {
            voter.ThumbsDown.enabled = false;
            voter.UnsetVote();
            voter.ClearButtons();
        }

        meetingHud.SkipVoteButton.ClearButtons();

        CheckLocalVoteReset();
        GameOperatorManager.Instance?.Run(new MeetingResetEvent());

        if (AmongUsLLImpl.AmongUsClientInstance.AmHost) meetingHud.CheckForEndVoting();
    }

    internal static void CheckLocalVoteReset()
    {
        if (!localHasVoted) return;
        localHasVoted = false;
        GameOperatorManager.Instance?.Run(new PlayerVoteResetLocalEvent(GamePlayer.LocalPlayer!));
    }

    public static Dictionary<byte, int> WeightMap= [];
    public static Dictionary<byte, int> LastVotedForMap = [];
    public static Dictionary<int, int> LastSwapMap = [];
    public static IEnumerable<(byte voter, int voteTo)> GetLastSwappedVotedFor() => LastVotedForMap.Select(entry => LastSwapMap.TryGetValue(entry.Key, out var val) ? (entry.Key, val) : (entry.Key, entry.Value));
    public static bool TryGetLastVotedFor(byte voter, out int voteTo) => LastVotedForMap.TryGetValue(voter, out voteTo);
    public static bool TryGetLastSwappedVotedFor(byte voter, out int voteTo)
    {
        if(LastVotedForMap.TryGetValue(voter, out voteTo))
        {
            if (LastSwapMap.TryGetValue(voteTo, out var swappedVoteTo)) voteTo = swappedVoteTo;
            return true;
        }
        return false;
    }
    
    internal static Dictionary<byte, int> LastVoteCountMap = [];
    internal static int GetLastVoteCount(byte votedFor) => LastVoteCountMap.GetValueOrDefault(votedFor);
    public static int GetLastVoteCount(GamePlayer? votedFor) => LastVoteCountMap.GetValueOrDefault(votedFor?.PlayerId ?? PlayerVoteArea.SkippedVote);
    public static int GetMaxLastVoteCount() => LastVoteCountMap.Values.Max();
    public static List<GameObject> LeftContents = new();
    public static List<(byte exiledId, byte sourceId, CommunicableTextTag playerState, CommunicableTextTag eventTag)> ExtraVictims = new();

    public static void Reset()
    {
        LastVotedForMap.Clear();
        LastSwapMap.Clear();
        LastVoteCountMap.Clear();
        WeightMap.Clear();
        ExtraVictims.Clear();
    }

    public static void AddLeftContent(GameObject obj)
    {
        obj.transform.SetParent(MeetingHud.Instance.transform);
        obj.layer = LayerExpansion.GetUILayer();
        obj.transform.localPosition = new Vector3(-4.8f, 1.8f - 1.2f * (float)LeftContents.Count, -40f);
        LeftContents.Add(obj);
        ActionCoolDown = 0.8f;
    }

    public static void ExpandDiscussionTime()
    {
        IEnumerator CoGainDiscussionTime()
        {
            for (int i = 0; i < 10; i++)
            {
                MeetingHudExtension.VotingTimer += 1f;
                MeetingHud.Instance!.lastSecond = 11;
                yield return new WaitForSeconds(0.1f);
            }
        }
        CoGainDiscussionTime().StartOnScene();
    }

    public static void ExileExtraVictims()
    {
        foreach(var victims in ExtraVictims)
        {
            var player = NebulaGameManager.Instance?.GetPlayer(victims.exiledId);
            if (player == null) continue;

            //既に死亡済み(通常の追放と重複した場合や、同一プレイヤーが重複して登録された場合)なら何もしない
            if (player.IsDead) continue;

            var killer = NebulaGameManager.Instance?.GetPlayer(victims.sourceId);

            player.VanillaPlayer.Exiled();
            player.VanillaPlayer.Data.IsDead = true;
            (player as PlayerModInfo)?.UpdateModDead(true);
            PlayerExtension.ResetOnDying(player.VanillaPlayer);

            player.Unbox().MyState = victims.playerState;

            //Entityイベント発火
            GameOperatorManager.Instance?.Run(new PlayerExtraExiledEvent(player, killer), true);

            if (player.AmOwner && NebulaAchievementManager.GetRecord("death." + player.PlayerState.TranslationKey, out var recDeath)) new StaticAchievementToken(recDeath);
            if(player.AmOwner) new StaticAchievementToken("stats.death." + player.PlayerState.TranslationKey);

            if ((killer?.AmOwner ?? false) && NebulaAchievementManager.GetRecord("kill." + player.PlayerState.TranslationKey, out var recKill)) new StaticAchievementToken(recKill);
            if (player.AmOwner) new StaticAchievementToken("extraVictim");

            NebulaGameManager.Instance?.GameStatistics.RecordEvent(new GameStatistics.Event(GameStatistics.EventVariation.Kill, victims.sourceId == byte.MaxValue ? null : victims.sourceId, 1 << victims.exiledId) { RelatedTag = victims.eventTag });
        }

        ExtraVictims.Clear();
    }

    public static bool MarkedAsExtraVictims(byte playerId) => ExtraVictims.Any(c => c.exiledId == playerId);

    public static void ModCastVote(this MeetingHud meeting, byte playerId, byte suspectIdx,int votes)
    {
        RpcModCastVote.Invoke((playerId, suspectIdx, votes));
    }

    public static PlayerVoteArea GetPlayer(this MeetingHud instance, int playerId) => instance.playerStates.FirstOrDefault(p => p.PlayerId.Value == playerId)!;
    public static bool TryGetPlayer(this MeetingHud instance, int playerId, [MaybeNullWhen(false)]out PlayerVoteArea pva)
    {
        pva = instance.playerStates.FirstOrDefault(p => p.PlayerId.Value == playerId);
        return pva != null;
    }

    private static RemoteProcess<(byte source, byte target, int weight)> RpcModCastVote = new(
        "CaseVote",
        (message, _) =>
        {
            MeetingHud hud = MeetingHud.Instance;

            WeightMap[message.source] = message.weight;
            if (AmongUsLLImpl.LocalPlayer.PlayerId == message.source)
            {
                hud.state = MeetingHud.MeetingStates.Voted;
                localHasVoted = true;
            }

            GameOperatorManager.Instance?.Run(new PlayerVoteCastEvent(GamePlayer.GetPlayer(message.source)!, GamePlayer.GetPlayer(message.target), message.weight));

            if (AmongUsLLImpl.TryGetAmongUsClientInstance(out var amongUsClient) && amongUsClient.AmHost)
            {
                //MeetingHud.CastVote
                NetworkedPlayerInfo playerById = GameData.Instance.GetPlayerById(message.source);
                var playerVoteArea = hud.GetPlayer(message.source);
                
                if (playerVoteArea != null && !playerVoteArea.AmDead && !playerVoteArea.DidVote)
                {
                    if (playerById.AmOwner || amongUsClient.NetworkMode != NetworkModes.LocalGame) AmongUsLLImpl.SoundManagerInstance.PlaySound(hud.VoteLockinSound, false, 1f, null);
                    
                    playerVoteArea.SetVote(message.target);
                    hud.SetDirtyBit(1U);
                    hud.CheckForEndVoting();
                    if(GeneralConfigurations.ShowVoteStateOption) AmongUsLLImpl.LocalPlayer.RpcSendChatNote(message.source, ChatNoteTypes.DidVote);
                }
            }

            if (!GeneralConfigurations.ShowVoteStateOption)
            {
                AmongUsLLImpl.SoundManagerInstance.PlaySound(AmongUsLLImpl.HudManagerBridge.Chat.messageSound, false, 1f, null).pitch = 0.5f + System.Random.Shared.NextSingle() * 0.6f;
            }
        }
        );

    static internal Vector3 VoteAreaPlayerIconPos = new Vector3(-0.95f, 0f, -2.5f);


    internal enum ReportType
    {
        EmergencyMeeting,
        ReportDeadBody,
        ReportDissolvedBody,
    }

    /// <param name="showReporterBody">会議のカットインに通報者の身体を表示するかどうか。</param>
    /// <param name="ignoreReporterDeath">通報者が死亡していても会議を開くかどうか。</param>
    internal static void ModCmdReportDeadBody(GamePlayer player, GamePlayer? deadBody, ReportType reportType, bool canInvokeInSabo, bool consumeEmergencyButton, bool showReporterBody = true, bool ignoreReporterDeath = false)
    {
        RpcModCmdReportDeadBody.Invoke((player, deadBody, reportType, canInvokeInSabo, consumeEmergencyButton, showReporterBody, ignoreReporterDeath));
    }
    private static readonly RemoteProcess<(GamePlayer player, GamePlayer? deadBody, ReportType reportType, bool canInvokeInSabo, bool consumeEmergencyButton, bool showReporterBody, bool ignoreReporterDeath)> RpcModCmdReportDeadBody = new("ReportDissolvedDeadBody", (message, _) =>
    {
        if (AmongUsLLImpl.AmongUsClientInstance.AmHost) ModReportDeadBody(message.player.VanillaPlayer, GameData.Instance.GetPlayerById(message.deadBody?.PlayerId ?? 255), message.reportType, message.canInvokeInSabo, message.consumeEmergencyButton, message.showReporterBody, message.ignoreReporterDeath);
    });

    private static readonly RemoteProcess<(GamePlayer reporter, GamePlayer? dead, ReportType reportType, bool showReporterBody, bool consumeEmergencyButton)> RpcStartMeeting = new("ReportDeadBody", (message, _) =>
    {
        ModStartMeeting(message.reporter.VanillaPlayer, GameData.Instance.GetPlayerById(message.dead?.PlayerId ?? 255), message.reportType, message.showReporterBody, message.consumeEmergencyButton);
    });

    /// <summary>
    /// 次に表示する会議のカットインで、通報者の身体を隠すかどうか。カットインの表示時に消費されます。
    /// </summary>
    internal static bool HideReporterBodyOnNextCutIn = false;

    //PlayerControl.ReportDeadBodyの代替メソッド
    internal static void ModReportDeadBody(PlayerControl reporter, NetworkedPlayerInfo? deadBody, ReportType reportType, bool canInvokeInSabo, bool consumeEmergencyButton, bool showReporterBody = true, bool ignoreReporterDeath = false)
    {
        //会議室が開くか否かのチェック
        if (AmongUsLLImpl.AmongUsClientInstance.IsGameOver || MeetingHud.Instance.AsBoolFast()) return;

        //フェイクタスクでない緊急タスクがある場合ボタンは押せない
        if (!canInvokeInSabo &&
            AmongUsLLImpl.LocalPlayer.myTasks.Find((Il2CppSystem.Predicate<PlayerTask>)
            (task => PlayerTask.TaskIsEmergency(task) &&
                (NebulaGameManager.Instance?.LocalFakeSabotage?.MyFakeTasks.All(
                    type => AmongUsLLImpl.ShipStatusInstance.GetSabotageTask(type)?.TaskType != task.TaskType) ?? true))) != null) return;

        var modReporter = reporter.GetModInfo();

        if (modReporter == null) return;
        if (modReporter.IsDead && !ignoreReporterDeath) return;
        if (!AmongUsLLImpl.AmongUsClientInstance.AmHost) return;

        var reported = GamePlayer.GetPlayer(deadBody ? deadBody!.PlayerId : (byte)255);
        using (RPCRouter.CreateSection("StartMeeting"))
        {
            GameOperatorManager.Instance?.Run<MeetingRequestAcceptedHostEvent>(new(modReporter, reported));
            new NebulaRPCInvoker(() => HudManager.Instance.OpenMeetingRoom(reporter)).InvokeSingle();
            RpcStartMeeting.Invoke((modReporter, reported, reportType, showReporterBody, consumeEmergencyButton));
            MeetingModRpc.RpcNoticeStartMeeting.Invoke((modReporter.PlayerId, deadBody?.PlayerId ?? 255));
        }

        if (consumeEmergencyButton)
        {
            NebulaGameManager.Instance!.EmergencyCalls++;
            if (NebulaGameManager.Instance!.EmergencyCalls == GeneralConfigurations.NumOfMeetingsOption) MeetingModRpc.RpcBreakEmergencyButton.Invoke();
        }
    }

    private static IEnumerator ModCoStartMeeting(PlayerControl reporter, NetworkedPlayerInfo? deadBody, ReportType reportType, bool showReporterBody)
    {
        while (!MeetingHud.Instance.AsBoolFast()) yield return null;
        
        MeetingRoomManager.Instance.RemoveSelf();
        DestroyableSingleton<HudManager>.Instance.InitMap();
        MapBehaviour.Instance.SetPreMeetingPosition((GamePlayer.LocalPlayer?.Position ?? VVector2.Zero).AsUnityVector3(0f), false);
        foreach(var player in GamePlayer.AllPlayers)
        {
            if (player.VanillaPlayer.AsBoolFast()) player.VanillaPlayer.ResetForMeeting();
        }

        if (MapBehaviour.Instance.AsBoolFast(out var map)) map.Close();
        if (Minigame.Instance.AsBoolFast(out var minigame)) minigame.ForceClose();

        AmongUsLLImpl.ShipStatusInstance.OnMeetingCalled();
        KillAnimation.SetMovement(reporter, true);
        GameData.TimeLastMeetingStarted = Time.realtimeSinceStartup;

        var meetingHud = MeetingHud.Instance;
        meetingHud.StartCoroutine(ModCoMeetingHudIntro(meetingHud, reporter, deadBody, reportType, showReporterBody).WrapToIl2Cpp());
        yield break;
    }

    private static IEnumerator ModCoMeetingHudIntro(MeetingHud meetingHud, PlayerControl reporter, NetworkedPlayerInfo? deadBody, ReportType reportType, bool showReporterBody)
    {
        var hudManager = DestroyableSingleton<HudManager>.Instance;

        meetingHud.SkipVoteButton.SetDisabled();
        meetingHud.transform.SetParent(hudManager.transform);
        meetingHud.transform.localPosition = Vector3.zero;
        meetingHud.meetingContents.localPosition = new Vector3(0f, -10f, 0f);

        hudManager.Chat.ForceClosed();
        hudManager.SetHudActive(false);
        hudManager.MapButton.gameObject.SetActive(false);

        var reporterData = reporter.Data;

        bool isEmergencyMeeting = reportType == ReportType.EmergencyMeeting;
        MeetingCalledAnimation meetingCalledAnimation = isEmergencyMeeting ? AmongUsLLImpl.ShipStatusInstance.EmergencyOverlay : AmongUsLLImpl.ShipStatusInstance.ReportOverlay;
        NetworkedPlayerInfo? networkedPlayerInfo = isEmergencyMeeting ? reporterData : deadBody;
        NetworkedPlayerInfo.PlayerOutfit outfit = NebulaGameManager.Instance!.UnknownOutfit.outfit;
        if (reportType != ReportType.ReportDissolvedBody && networkedPlayerInfo != null) outfit = networkedPlayerInfo.DefaultOutfit;
        HideReporterBodyOnNextCutIn = !showReporterBody;
        hudManager.KillOverlay.ShowMeeting(meetingCalledAnimation, outfit);
        yield return hudManager.KillOverlay.WaitForFinish();
        HideReporterBodyOnNextCutIn = false;
        var orderedDeadBodies = Helpers.AllDeadBodies(true).OrderBy(b => b == null ? 64 : b.ParentId).ToArray();
        ModMeetingIntroInit(meetingHud.MeetingIntro, reporterData, orderedDeadBodies);
        foreach (var d in orderedDeadBodies) if (d) GameObject.Destroy(d.gameObject);
        meetingHud.SetMasksEnabled(true);
        DestroyableSingleton<HudManager>.Instance.MapButton.gameObject.SetActive(true);
        yield return Effects.Slide2D(meetingHud.meetingContents, new Vector2(0f, -10f), new Vector2(0f, 0f), 0.25f);
        yield return Effects.Wait(0.5f);
        yield return meetingHud.MeetingIntro.CoRun();
        meetingHud.SetMasksEnabled(false);
        meetingHud.TitleText.text = VanillaTranslationCache.GetString(StringNames.MeetingWhoIsTitle);
        meetingHud.state = MeetingHud.MeetingStates.Discussion;
        ControllerManager.Instance.OpenOverlayMenu(meetingHud.name, null, meetingHud.DefaultButtonSelected, meetingHud.ControllerSelectable, false);
        ConsoleJoystick.SetMode_Menu();
        yield break;
    }

    // From FloatRange (Among Us)
    private static float SpreadEvenly(float min, float max, int i, int stops)
    {
        float num = (float)(i + 1) / ((float)stops + 1f);
        return Mathn.Lerp(min, max, num);
    }
    private static void ModMeetingIntroInit(MeetingIntroAnimation intro, NetworkedPlayerInfo reporter, DeadBody[] deadBodies)
    {
        var prefab = intro.VoteAreaPrefab;
        PlayerVoteArea GeneratePva(Transform parent, Vector3 localPos, NetworkedPlayerInfo? cosmetics, bool asReporter, int maskId)
        {
            PlayerVoteArea pva = GameObject.Instantiate<PlayerVoteArea>(intro.VoteAreaPrefab, parent);
            pva.transform.localPosition = localPos;
            pva.SetMaskLayer(maskId);
            if(cosmetics != null)pva.SetCosmetics(cosmetics);
            else
            {
                pva.Background.sprite = AmongUsLLImpl.ShipStatusInstance.CosmeticsCache.GetNameplate("nameplate_NoPlate").Image;

                pva.PlayerIcon.UpdateFromPlayerOutfit(NebulaGameManager.Instance!.UnknownOutfit.outfit, PlayerMaterial.MaskType.ComplexUI, false, false);
                pva.PlayerIcon.ToggleName(false);
                pva.NameText.text = "???";
                pva.LevelNumberText.transform.parent.gameObject.SetActive(false);
            }
            if(asReporter) pva.SetReporter();
            pva.SetDead(!asReporter);
            
            return pva;
        }
        PlayerVoteArea playerVoteArea = GeneratePva(intro.OverlayParent, intro.ReporterPos, reporter, true, 0);
        
        float num = intro.background.size.x / 2f;
        float num2 = intro.VoteAreaPrefab.MaskArea.bounds.size.y + 0.2f;
        float x = intro.VoteAreaPrefab.MaskArea.bounds.extents.x;
        int num3 = Mathn.CeilToInt((float)deadBodies.Length / 3f);
        for (int i = 0; i < deadBodies.Length; i += 3)
        {
            float num4 = (float)(num3 / 2 - i / 3) * num2;
            int num5 = Mathn.Min(deadBodies.Length - i, 3);
            for (int j = 0; j < num5; j++)
            {
                int num6 = i + j;
                float num7 = SpreadEvenly(-num - x, num + x, j, num5);
                PlayerVoteArea playerVoteArea2 = GeneratePva(intro.DeadParent, new Vector3(num7, num4, 0f), GameData.Instance.GetPlayerById(deadBodies[num6]?.ParentId ?? 255), false, num6);
                intro.deadCards.Add(playerVoteArea2);
            }
        }
        if (deadBodies.Length == 0)
        {
            intro.DeadBodiesText.text = VanillaTranslationCache.GetString(StringNames.NoDeadBodiesFound);
            intro.DeadBodiesText.transform.localPosition = new(0f, 0f, 0f);
            intro.BloodSplat.enabled = false;
        }
        intro.ProtectedRecently.SetActive(false);

        //生死を再確認
        MeetingHud.Instance.ResetPlayerState();
    }

    /// <summary>
    /// 会議の始まりを記録に残す。
    /// </summary>
    /// <remarks>
    /// もとは <c>PlayerControl.StartMeeting</c> のパッチで拾っていたが、会議の流れが
    /// <see cref="ModStartMeeting"/> に置き換わってそちらは呼ばれなくなり、記録が落ちていた。
    /// ここは全クライアントで走るので、どの端末の記録にも残る。
    /// </remarks>
    private static void RecordMeetingStart(PlayerControl reporter, NetworkedPlayerInfo? deadBody)
    {
        TranslatableTag tag = deadBody == null ? EventDetail.EmergencyButton : EventDetail.Report;

        if (deadBody != null)
        {
            //ベイトレポートチェック
            var targetInfo = Helpers.GetPlayer(deadBody.PlayerId)?.GetModInfo();
            if (targetInfo?.Role.Role is Roles.Crewmate.Bait
                && (targetInfo.MyKiller?.PlayerId ?? byte.MaxValue) == reporter.PlayerId
                && targetInfo.Unbox().DeathTimeStamp.ElapsedLessThan(3f))
                tag = EventDetail.BaitReport;
        }

        NebulaGameManager.Instance?.GameStatistics.RecordEvent(new GameStatistics.Event(
            deadBody == null ? GameStatistics.EventVariation.EmergencyButton : GameStatistics.EventVariation.Report,
            reporter.PlayerId,
            deadBody == null ? 0 : (1 << deadBody.PlayerId))
        { RelatedTag = tag });
    }

    /// <param name="consumeEmergencyButton">緊急会議のとき、通報者の緊急ボタンの使用回数を減らすかどうか。</param>
    internal static void ModStartMeeting(PlayerControl reporter, NetworkedPlayerInfo? deadBody, ReportType reportType, bool showReporterBody = true, bool consumeEmergencyButton = true)
    {
        RecordMeetingStart(reporter, deadBody);

        //会議前の位置を共有する
        PlayerModInfo.RpcSharePreMeetingPoint.Invoke((AmongUsLLImpl.LocalPlayer.PlayerId, GamePlayer.LocalPlayer?.Position ?? VVector2.Zero));

        //ShipStatus.StartMeeting ここから
        AmongUsLLImpl.ShipStatusInstance.StartCoroutine(ModCoStartMeeting(reporter, deadBody, reportType, showReporterBody).WrapToIl2Cpp());
        //ShipStatus.StartMeeting ここまで
        if (reporter.AmOwner)
        {
            if (reportType == ReportType.EmergencyMeeting)
            {
                if (consumeEmergencyButton) reporter.RemainingEmergencies--;
                DataManager.Player.Stats.IncrementStat(StatID.EmergenciesCalled);
                return;
            }
            DataManager.Player.Stats.IncrementStat(StatID.BodiesReported);
        }
    }

    internal static RemoteProcess<int> RequestEditDiscussionTime = new("RequestEditDiscussionTime", (sec, _) =>
    {
        if (!AmongUsLLImpl.AmongUsClientInstance.AmHost) return;
        if(MeetingHud.Instance.AsBoolFast() && MeetingHudExtension.LeftTime > 0f) EditDiscussionTime!.Invoke((sec, MeetingHudExtension.DiscussionTimer > 0f));
    });

    private static RemoteProcess<(int sec, bool discussion)> EditDiscussionTime = new("EditDiscussionTime", (message, _) =>
    {
        static IEnumerator CoReduceDiscussionTime(int time, bool discussion)
        {
            for (int i = 0; i < time * 2; i++)
            {
                if(discussion && MeetingHudExtension.DiscussionTimer > 0f)
                    MeetingHudExtension.DiscussionTimer -= 0.5f;
                else
                    MeetingHudExtension.VotingTimer -= 0.5f;
                yield return new WaitForSeconds(0.1f);
            }
        }

        static IEnumerator CoExpandDiscussionTime(int time, bool discussion)
        {
            for (int i = 0; i < time; i++)
            {
                if(discussion)
                    MeetingHudExtension.DiscussionTimer += 1f;
                else
                    MeetingHudExtension.VotingTimer += 1f;
                MeetingHud.Instance!.lastSecond = 11;
                yield return new WaitForSeconds(0.1f);
            }
        }

        (message.sec > 0 ? CoExpandDiscussionTime(message.sec, message.discussion) : CoReduceDiscussionTime(-message.sec, message.discussion)).StartOnScene();
    });

    internal static void RequestForceSkip(bool keepCurrentVoting) => RpcRequestForceSkip.Invoke(keepCurrentVoting);
    private static RemoteProcess<bool> RpcRequestForceSkip = new("RequestForceSkip", (keepCurrentVoting, _) =>
    {
        if (!AmongUsLLImpl.AmongUsClientInstance.AmHost) return;
        var meetingHud = MeetingHud.Instance;
        if (!meetingHud.AsBoolFast()) return;
        var state = meetingHud.state;
        if (state == MeetingHud.MeetingStates.Voted || state == MeetingHud.MeetingStates.NotVoted)
        {
            if (!keepCurrentVoting) meetingHud.ResetPlayerState();
            meetingHud.ForceSkipAll();
        }
    });

    internal static RemoteProcess<int> RpcShareAbandonment = new("ShareVoteAbandonment", (mask, _) =>
    {
        GameOperatorManager.Instance?.SubscribeSingleListener<TaskPhaseRestartEvent>(ev =>
        {
            var localPlayer = GamePlayer.LocalPlayer;
            if (localPlayer == null) return;
            if (((1 << localPlayer.PlayerId) & mask) != 0)
            {
                if (GeneralConfigurations.KillCooldownPenaltyOption > 0f && (!GeneralConfigurations.KillCooldownPenaltyElseImpostorOption || !localPlayer.IsImpostor)) localPlayer.GainAttribute(PlayerAttributes.CooldownSpeed, GeneralConfigurations.KillCooldownPenaltyOption, -1f, true, 0);
                if (GeneralConfigurations.DecelerationPenaltyRateOption < 1f) localPlayer.GainSpeedAttribute(GeneralConfigurations.DecelerationPenaltyRateOption, GeneralConfigurations.DecelerationPenaltyDurationOption, true, 0);
            }
        });
    });

}

