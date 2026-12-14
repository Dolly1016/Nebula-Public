using Nebula.Behavior;
using Nebula.Collab;
using Nebula.Game.Hud;
using Nebula.Game.Statistics;
using Nebula.Modules.Cosmetics;
using Nebula.Modules.PreStartProcess;
using Nebula.Roles;
using Nebula.Roles.Abilities;
using Nebula.Roles.Crewmate;
using Nebula.VoiceChat;
using System.Diagnostics.CodeAnalysis;
using TMPro;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.SceneManagement;
using Virial;
using Virial.Assignable;
using Virial.Common;
using Virial.Components;
using Virial.DI;
using Virial.Events.Game;
using Virial.Events.Game.Meeting;
using Virial.Events.Player;
using Virial.Game;
using Virial.Text;
using Virial.Utilities;

namespace Nebula.Game;

public enum NebulaGameStates
{
    NotStarted,
    Initialized,
    WaitGameResult,
    Finished
}

public class RuntimeGameAsset
{
    AsyncOperationHandle<GameObject>? handle = null;
    public MapBehaviour MinimapPrefab = null!;
    public float MapScale;
    public GameObject MinimapObjPrefab => MinimapPrefab.transform.GetChild(1).gameObject;
    public void SetHandle(AsyncOperationHandle<GameObject> handle) => this.handle = handle;
    public void Abandon()
    {
        try
        {
            if (handle?.IsValid() ?? false) handle.Release();
        }catch(Exception e)
        {
            NebulaAPI.Logging.BepInExLogger().Error(e.ToString());
        }
    }
}

public static class RoleHistoryHelper { 
    static internal IEnumerable<T> EachMoment<T>(this IReadOnlyList<RoleHistory> history, Predicate<RoleHistory> predicate, Func<RuntimeRole, RuntimeGhostRole?, List<RuntimeAssignable>, T> converter)
    {
        RuntimeRole? role = null;
        RuntimeGhostRole? ghostRole = null;
        List<RuntimeAssignable> modifiers = new();
        bool isDead = false;

        float lastTime = history[0].Time;
        T last;
        
        bool isFirst = true;
        foreach(var h in history.Append(null))
        {
            if (h != null && !predicate(h)) continue;

            //情報の更新前に直前の様子を記録
            if (role != null)
            {
                last = converter.Invoke(role, isDead ? ghostRole : null, modifiers);
                if (h == null || (lastTime + 1f < h.Time && !isFirst)) yield return last;
            }
            
                


            if (h == null) break;
            lastTime = h.Time;

            isDead = true;
            if (!h.IsModifier && h.Assignable is RuntimeRole ri) role = ri;
            else if (!h.IsModifier && h.Assignable is RuntimeGhostRole gri) ghostRole = gri;
            else if (h.IsSet) modifiers.Add(h.Assignable);
            else modifiers.Remove(h.Assignable);

            isFirst = false;
        }
    }

    /// <summary>
    /// あとから見返すための役職名に変換します。全ての情報が開示されている必要があります。
    /// </summary>
    /// <param name="role"></param>
    /// <param name="ghostRole"></param>
    /// <param name="modifier"></param>
    /// <param name="isShort"></param>
    /// <returns></returns>
    static public string ConvertToRoleName(RuntimeRole role, RuntimeGhostRole? ghostRole, List<RuntimeAssignable> modifier, bool isShort)
    {
        string result;

        VColor color;

        //アイコンは役職定義ではなく実体から引く。実体の方が見た目の事情を知っている。
        if (ghostRole != null)
        {
            result = ghostRole.GetRoleIconTag() + (isShort ? ghostRole.Role.DisplayColoredShort : ghostRole.Role.DisplayColoredName);
            color = ghostRole.Role.Color;
            ghostRole.DecorateNameConstantly(ref result, true, true);
            result = ghostRole.OverrideRoleName(result, isShort, true) ?? result;
        }
        else
        {
            result = role.GetRoleIconTag() + (isShort ? role.DisplayColoredShort : role.DisplayColoredName);
            color = role.Role.Color;
            role.DecorateNameConstantly(ref result, true, true);
            result = role.OverrideRoleName(result, isShort, true) ?? result;
        }

        foreach (var m in modifier)
        {
            var newName = m.OverrideRoleName(result, isShort, true);
            if (newName != null) result = newName;
        }
        
        foreach (var m in modifier) m.DecorateNameConstantly(ref result, true, true);
        return result.Color(color);
    }
}

public record TitleTrait(Action<ITitleShower> Updater);
public interface ITitleShower
{
    Transform Transform { get; }
    TMPro.TextMeshPro MainText { get; }
    TMPro.TextMeshPro ShadowText { get; }
    void SetTextColor(VColor color);
    void SetTextAlpha(float alpha);
}
public enum TitleType
{
    Standard,
    Exile,
}

public class TitleShower : AbstractModule<Virial.Game.Game>, IGameOperator
{
    private class TitleText : ITitleShower
    {
        TextMeshPro mainText, shadowText;
        Transform textHolder;
        VColor textColor = VColor.White;
        TitleTrait? trait = null;

        Transform ITitleShower.Transform => textHolder;
        TMPro.TextMeshPro ITitleShower.MainText => mainText;
        TMPro.TextMeshPro ITitleShower.ShadowText => shadowText;
        void ITitleShower.SetTextColor(VColor color)
        {
            mainText.color = color.ToUnityColor();
            shadowText.color = (color * VColor.Black.AlphaMultiplied(0.6f)).ToUnityColor();
        }

        void ITitleShower.SetTextAlpha(float alpha)
        {
            mainText.color = mainText.color.SetAlpha(alpha);
            shadowText.color = shadowText.color.SetAlpha(alpha * 0.6f);
        }

        public TitleText(Transform parent, string name, TextMeshPro original, Vector3 scale, Vector2 sizeDelta, TextAlignmentOptions? alignment = null, bool keepOutline = false, bool withShadow = true)
        {
            var holder = UnityHelper.CreateObject(name, parent, Vector3.zero);
            mainText = GameObject.Instantiate(original, holder.transform);
            if (mainText.TryGetComponent<TextTranslatorTMP>(out var translator)) translator.enabled = false;
            mainText.transform.localPosition = new(0f, 0f, 0f);
            mainText.rectTransform.pivot = new(0.5f, 0.5f);
            mainText.rectTransform.localScale = scale;
            mainText.rectTransform.sizeDelta = sizeDelta;
            if (alignment.HasValue) mainText.alignment = alignment.Value;
            if (!keepOutline) mainText.outlineColor = new Color32(0, 0, 0, 0);
            mainText.color = new(1f, 1f, 1f);

            mainText.text = "";

            shadowText = GameObject.Instantiate(mainText, holder.transform);
            shadowText.transform.localPosition = new(0.05f, -0.05f, 1f);
            shadowText.color = VColor.Black.AlphaMultiplied(0.6f).ToUnityColor();
            shadowText.gameObject.SetActive(withShadow);

            textHolder = holder.transform;

            SetPivot(new(0.5f, 0.5f));
        }

        public void SetPivot(Vector2 pivot)
        {
            mainText.rectTransform.pivot = pivot;
            shadowText.rectTransform.pivot = pivot;
        }

        public void SetText(string text, VColor color, float duration, float shakeMagnitude)
        {
            float alpha = 1f;
            float timer = duration;
            float shakeTimer = 0f;
            SetText(text, color, new(_ =>
            {
                var deltaTime = FastMethods.GetDeltaTimeFast();
                if (shakeMagnitude > 0f)
                {
                    shakeTimer -= deltaTime;
                    if (shakeTimer < 0f)
                    {
                        shakeTimer = 0.08f;
                        textHolder.localPosition = new(
                            ((float)System.Random.Shared.NextDouble() - 0.5f) * shakeMagnitude,
                            ((float)System.Random.Shared.NextDouble() - 0.5f) * shakeMagnitude);
                    }
                }
                else
                {
                    textHolder.localPosition = VVector3.Zero;
                }

                if (timer > 0f)
                {
                    timer -= deltaTime;
                    alpha = 1f;
                }
                else
                {
                    alpha -= deltaTime * 0.5f;
                }
                alpha = Mathn.Clamp01(alpha);

                mainText.color = textColor.AlphaMultiplied(alpha).ToUnityColor();
                shadowText.color = VColor.Black.AlphaMultiplied(0.6f * alpha).ToUnityColor();
            }));
        }

        public void SetText(string text, VColor color, TitleTrait trait)
        {
            textHolder.transform.localScale = VVector3.One;
            textHolder.transform.localPosition = VVector3.Zero;
            textHolder.transform.localEulerAngles = VVector3.Zero;

            mainText.text = text;
            shadowText.text = text;
            textColor = color;
            Update();
            this.trait = trait;
        }

        public void Update() => trait?.Updater.Invoke(this);
    }

    public const float StandardShakeMagnitude = 0.06f;

    private readonly TitleText standardText, exileText;

    public TitleShower()
    {
        var parent = UnityHelper.CreateObject("TitleShowerHolder", HudManager.Instance.transform, new(0f, 0f, -100f));
        standardText = new(parent.transform, "TitleShower", HudManager.Instance.IntroPrefab.ImpostorTitle, new(3f, 3f, 1f), new(2.4f, 3f));
        exileText = new(parent.transform, "ExileTitleShower", VanillaAsset.MapAsset[0].ExileCutscenePrefab.Text, Vector3.one, new(10f, 2f), TextAlignmentOptions.Center, keepOutline: true, withShadow: false);

        this.RegisterPermanently();
    }

    private TitleText GetText(TitleType type) => type == TitleType.Exile ? exileText : standardText;

    public TitleShower SetPivot(Vector2 pivot, TitleType type = TitleType.Standard)
    {
        GetText(type).SetPivot(pivot);
        return this;
    }

    public TitleShower SetText(string text, VColor color, float duration, bool shake = false, TitleType type = TitleType.Standard)
        => SetText(text, color, duration, shake ? StandardShakeMagnitude : 0f, type);

    public TitleShower SetText(string text, VColor color, float duration, float shakeMagnitude, TitleType type = TitleType.Standard)
    {
        GetText(type).SetText(text, color, duration, shakeMagnitude);
        return this;
    }

    public TitleShower SetText(string text, VColor color, TitleTrait trait) => SetText(text, color, trait, TitleType.Standard);

    public TitleShower SetText(string text, VColor color, TitleTrait trait, TitleType type)
    {
        GetText(type).SetText(text, color, trait);
        return this;
    }

    void HudUpdate(GameHudUpdateEvent ev)
    {
        standardText.Update();
        exileText.Update();
    }
}

[NebulaRPCHolder]
internal class NebulaGameManager : AbstractModuleContainer, IRuntimePropertyHolder, Virial.Game.Game
{
    static private NebulaGameManager? instance = null;
    static public NebulaGameManager? Instance { get => instance; }

    private Dictionary<byte, GamePlayer> allModPlayers;
    private Dictionary<int, IPlayerlike> allPlayerlikes;
    private GamePlayer[] allOrderedPlayers;

    public List<AchievementTokenBase> AllAchievementTokens = new();
    public T? GetAchievementToken<T>(string achievement) where T : AchievementTokenBase {
        return AllAchievementTokens.FirstOrDefault(a => a.Achievement.Id == achievement) as T;
    }

    public IGameModeModule? GameMode { get; private set; } = null;

    private GameParameters GenerateParameter()
    {
        bool notStarted = GameState == NebulaGameStates.NotStarted;
        
        int players = notStarted ? PlayerControl.AllPlayerControls.Count : allModPlayers.Count;
        int impostors = AmongUsUtil.AdjustedImpostors(players);
        byte mapId = NebulaAPI.AmongUs.MapId;
        return new GameParameters(mapId, impostors, players);
    }

    public GameParameters GameParameter { get {
            if (GameState == NebulaGameStates.NotStarted) return GenerateParameter();
            if (field == null) field = GenerateParameter();
            return field;
        }
        private set;
    } = null!;
    void Virial.Game.Game.SetGameMode(IGameModeModule gamemode)
    {
        (this as IModuleContainer).AddModule(gamemode);
        GameMode = gamemode;
    }

    //ゲーム開始時からの経過時間
    public float CurrentTime { get; private set; } = 0f;

    //ゲームの開始・終了時刻。いずれも世界標準時。まだ迎えていない間はnull。
    public DateTime? StartedAtUtc { get; private set; } = null;
    public DateTime? EndedAtUtc { get; private set; } = null;

    //各種進行状況
    public NebulaGameStates GameState { get; private set; } = NebulaGameStates.NotStarted;
    internal void SetAsStarted()
    {
        if (GameState <= NebulaGameStates.NotStarted) GameState = NebulaGameStates.Initialized;
    }
    public EndState? EndState { get; set; } = null;

    //ゲーム内アセット
    public RuntimeGameAsset RuntimeAsset { get; private init; }

    //エンティティマネージャ
    public GameOperatorManager GameEntityManager { get; init; } = new();

    //各種モジュール
    public HudGrid HudGrid { get; private set; }
    public GameStatistics GameStatistics { get; private set; } = new();
    public CriteriaManager CriteriaManager { get; private set; } = new();

#if PC
    internal LobbySlideManager LobbySlideManager { get; private set; } = new();
#endif

    public ConsoleRestriction ConsoleRestriction { get; private set; } = new();
    public AttributeShower AttributeShower { get; private set; } = new();
    public RPCScheduler Scheduler { get; private set; } = new();
    public LocalStatus LocalStatus { get; private set; } = new();
    private SystemMessageNotification? systemMessageShower = null;
    public FakeSabotageStatus? LocalFakeSabotage => GamePlayer.LocalPlayer?.Unbox().FakeSabotage;
    public IRoleAllocator? RoleAllocator { get; internal set; } = null;

    private KillButtonLikeHandler killButtonLikeHandler = new KillButtonLikeHandlerImpl(new VanillaKillButtonHandler(HudManager.Instance.KillButton));
    internal KillRequestHandler KillRequestHandler { get; private init; } = new();

    public bool IgnoreWalls => LocalPlayer?.EyesightIgnoreWalls ?? false;
    public Dictionary<byte, PlayerTitle?> TitleMap = new();
    public bool TryGetTitle(byte playerId, [MaybeNullWhen(false)] out PlayerTitle title) => TitleMap.TryGetValue(playerId, out title);

    static private OutfitDefinition.OutfitId UnknownOutfitId = new(-1, 0);
    public OutfitDefinition UnknownOutfit => OutfitMap[UnknownOutfitId];
    public Dictionary<OutfitDefinition.OutfitId, Virial.Game.OutfitDefinition> OutfitMap = new(
        [KeyValuePair.Create<OutfitDefinition.OutfitId, Virial.Game.OutfitDefinition>(UnknownOutfitId, new(UnknownOutfitId, new() { PlayerName = "", ColorId = NebulaPlayerTab.CamouflageColorId, HatId = "hat_NoHat", SkinId = "skin_None", VisorId = "visor_EmptyVisor", PetId = "pet_EmptyPet" }, []))]);
    public bool TryGetOutfit(OutfitDefinition.OutfitId id, [MaybeNullWhen(false)] out OutfitDefinition outfit) => OutfitMap.TryGetValue(id, out outfit);
    public WideCamera WideCamera { get; init; } = new();

    //自身のキルボタン用トラッカー
    internal ObjectTracker<IPlayerlike> KillButtonTracker = null!;
    public int EmergencyCalls = 0;

    //天界視点フラグ
    public bool CanBeSpectator { get; private set; }
    private SpectatorsAbility? LocalSpectatorAbility { get; set; } = null;
    public bool CanSeeAllInfo => (CanBeSpectator && ClientOption.GetValue(ClientOption.ClientOptionType.SpoilerAfterDeath) == 1 && (LocalSpectatorAbility?.CanSeeRole ?? true)) || GameState >= NebulaGameStates.Finished;
    public void ChangeToSpectator(bool tryGhostAssignment = true)
    {
        if (CanBeSpectator) return;
        CanBeSpectator = true;

        if (!HudManager.InstanceExists) return;

        if (!LocalPlayer.AttemptedGhostAssignment) RpcTryAssignGhostRole.Invoke(LocalPlayer);

        LocalSpectatorAbility = new SpectatorsAbility().Register(this);
    }

    //ゲーム内履歴
    public List<RoleHistory> RoleHistory = new();
    IReadOnlyList<RoleHistory> IArchivedGame.RoleHistory => RoleHistory;
    IArchivedPlayer? IArchivedGame.GetPlayer(byte playerId) => GetPlayer(playerId);
    IEnumerable<IArchivedPlayer> IArchivedGame.GetAllPlayers() => AllPlayerInfo;
    IArchivedEvent[] IArchivedGame.ArchivedEvents => GameStatistics.Sealed;
    byte IArchivedGameData.MapId => NebulaAPI.AmongUs.MapId;
    int IArchivedGameData.InMapId => NebulaAsset.GetInMapId(NebulaAPI.AmongUs.MapId);
    DateTime? IArchivedGameData.StartedAtUtc => StartedAtUtc;
    DateTime? IArchivedGameData.EndedAtUtc => EndedAtUtc;
    ArchivedGameEnd? IArchivedGameData.EndInfo => EndState != null ? ArchivedGameEnd.FromEndState(EndState, AllPlayerInfo) : null;
    IReadOnlyList<ArchivedPlayerResult> IArchivedGameData.PlayerResults => AllPlayerInfo.OrderBy(p => p.PlayerId).Select(p => ArchivedPlayerResult.FromPlayer(p, ColorOf(p))).ToArray();
    IReadOnlyList<ArchivedMovementPhase> IArchivedGameData.MovementPhases => ModSingleton<Statistics.MovementRecorder>.Instance?.Phases ?? [];
    IReadOnlyList<ArchivedGameEventRecord> IArchivedGameData.Events => GameStatistics.Sealed.Select(ArchivedGameEventRecord.FromEvent).ToArray();
    IReadOnlyList<ArchivedMapObject> IArchivedGameData.MapObjects => ModSingleton<Statistics.MapObjectRecorder>.Instance?.ToArchive() ?? [];
    IReadOnlyList<ArchivedVoteResult> IArchivedGameData.VoteResults => GameStatistics.VoteResults;

    /// <summary>プレイヤーの見た目の色。配色は設定で変わるので、値そのものを写し取る。</summary>
    static private ArchivedColor ColorOf(GamePlayer player)
    {
        var colorId = player.DefaultOutfit.outfit.ColorId;
        if (colorId < 0 || colorId >= DynamicPalette.PlayerColors.Length) return new(VColor.White, VColor.White, VColor.White);
        return new(DynamicPalette.PlayerColors[colorId], DynamicPalette.ShadowColors[colorId], DynamicPalette.VisorColors[colorId]);
    }
    ArchivedColor IArchivedGame.GetColor(byte colorId) => new(DynamicPalette.PlayerColors[colorId], DynamicPalette.ShadowColors[colorId], DynamicPalette.VisorColors[colorId]);

    static private SpriteLoader vcConnectSprite = SpriteLoader.FromResource("Nebula.Resources.Buttons.VCReconnectButton.png", 100f);
    public NebulaGameManager()
    {
        allModPlayers = [];
        allPlayerlikes = [];
        instance = this;
        HudGrid = HudManager.Instance.gameObject.AddComponent<HudGrid>();

        ModSingleton<VanillaTranslationCache>.Instance = new();
        RuntimeAsset = new();

#if ANDROID
        //仮想スティックの占める領域に合わせて、1行目・2行目のボタン類を内側にずらす
        //スティックが大きくなるにつれて、占める範囲は1行1列分から1.6行1.6列分まで連続的に広がる
        //2行目にも侵出する場合は、2行目も1行目と同じだけ内側にずらす
        Func<bool> leftActive = () => HudManager.Instance.joystickR != null;
        Func<bool> rightActive = () => HudManager.Instance.joystickR != null && !LobbyBehaviour.Instance;
        var joystickIndents = new (HudLineIndent row0, HudLineIndent row1)[]
        {
            (HudGrid.AddLineIndent(true, 0, 1, 1f, leftActive), HudGrid.AddLineIndent(true, 1, 1, 0f, leftActive)),
            (HudGrid.AddLineIndent(false, 0, 1, 1f, rightActive), HudGrid.AddLineIndent(false, 1, 1, 0f, rightActive)),
        };

        GameOperatorManager.Instance?.Subscribe<UpdateEvent>(e =>
        {
            float p = Nebula.Patches.VirtualJoystickLayout.AreaProgress;
            const float MaxExtent = 1.6f;
            float extent = 1f + (MaxExtent - 1f) * p;   //占める行数・列数 (1～1.6)
            float width = extent;                       //1行目のずれ
            float row1Indent = extent > 1.001f ? width : 0f; //2行目に侵出していれば2行目も同じだけずらす
            foreach (var (row0, row1) in joystickIndents)
            {
                row0.Indent = width;
                row1.Indent = row1Indent;
            }
        }, this);
#endif

        localPlayerCache = new(() => GetPlayer(PlayerControl.LocalPlayer.AsBoolFast() ? PlayerControl.LocalPlayer.PlayerId : (byte)255)!);

        SendHandshakeRequest();
    }

    void SendHandshakeRequest() {
        IEnumerator CoHandshake()
        {
            while (!PlayerControl.LocalPlayer.AsBoolFast()) yield return Effects.Wait(0.2f);
            var localPlayer = PlayerControl.LocalPlayer;
            PlayerControl hostPlayer = null!;
            do
            {
                hostPlayer = PlayerControl.AllPlayerControls.Find((Il2CppSystem.Predicate<PlayerControl>)(p => p.AmHost()));
                if (hostPlayer.AsBoolFast()) break;
                yield return null; //ホストが見つかるまで1フレームずつ待つ（メインスレッドを止めない）
            } while (true);

            Certification.RequireHandshake();
        }
        CoHandshake().StartOnScene();
    }

    public void Abandon()
    {
#if PC
        RuntimeAsset.Abandon();
        LobbySlideManager.Abandon();
#endif
        GameEntityManager.Abandon();

        instance = null;
    }

    void Virial.Game.Game.RegisterEntity(IGameComponent entity, ILifespan lifespan, Action? onSubscribed = null) => GameEntityManager.Subscribe(entity, lifespan, onSubscribed);
    

    public GamePlayer RegisterPlayer(PlayerControl player)
    {
        if(allModPlayers.ContainsKey(player.PlayerId)) return allModPlayers[player.PlayerId];

        Debug.Log("Registered: " + player.name);
        var info = DIManager.Instance.Instantiate<GamePlayer>(p => p.Unbox().SetPlayer(player))!;
        allModPlayers.Add(player.PlayerId, info);
        allPlayerlikes.Add(player.PlayerId, info);

        if (player.AmHost() && (GeneralConfigurations.AssignOpToHostOption) || GeneralConfigurations.CurrentGameMode == GameModes.FreePlay) info.Unbox().PermissionHolder.AddPermission(Permissions.OpPermission);

        return info;
    }

    public void RegisterFakePlayer(IFakePlayer player)
    {
        allPlayerlikes[player.PlayerlikeId] = player;
    }

    public void RpcPreSpawn(byte playerId,Vector2 spawnPos)
    {
        CombinedRemoteProcess.CombinedRPC.Invoke(
            false,
            GameStatistics.RpcPoolPosition.GetInvoker(new(GameStatisticsGatherTag.Spawn, playerId, spawnPos)),
            Modules.Synchronizer.RpcSync.GetInvoker(new(SynchronizeTag.PreSpawnMinigame, PlayerControl.LocalPlayer.PlayerId))
            );
    }

    /// <param name="preWinnerReason">
    /// <paramref name="winnersMask"/> のプレイヤーに与える勝利の理由。判定イベントを通らないためここで渡す。
    /// </param>
    internal void InvokeEndGame(Virial.Game.GameEnd? endCondition, GameEndReason endReason, int winnersMask = 0, CommunicableTextTag? preWinnerReason = null, float transitionDelay = 0f)
    {
        if(endCondition == null) return;
        if (GameState != NebulaGameStates.Initialized) return;

        List<(byte endId, int winnersRawPattern, ulong ExtraWinMask, GameEndReason Reason, GameEndDetail Detail)> endInfoList = [];
        EndCriteriaMetBaseEvent finallyEnd = GameOperatorManager.Instance!.Run<EndCriteriaMetEvent>(new EndCriteriaMetEvent(endCondition, endReason, winnersMask, CheckWinners));
        endInfoList.Add((finallyEnd.OriginalGameEnd.Id, (int)finallyEnd.OriginalWinners.AsRawPattern, finallyEnd.OriginalExtraWinMask, finallyEnd.OriginalEndReason, finallyEnd.OriginalDetail));
        int trial = 0;
        while(true)
        {
            if (!finallyEnd.Overwritten) break;
            endInfoList.Add((finallyEnd.OverwrittenGameEnd.Id, (int)finallyEnd.OverwrittenWinners.AsRawPattern, finallyEnd.OverwrittenExtraWinMask, finallyEnd.OverwrittenEndReason, finallyEnd.OverwrittenDetail));
            if (trial >= 8) break;

            finallyEnd = GameOperatorManager.Instance!.Run<EndCriteriaOverwrittenEvent>(new(finallyEnd.OverwrittenGameEnd, finallyEnd.OverwrittenEndReason, finallyEnd.OverwrittenExtraWinMask, finallyEnd.OverwrittenWinners, finallyEnd.OverwrittenDetail, CheckWinners));
            trial++;
        }
        NebulaGameEnd.RpcSendGameEnd(endInfoList, transitionDelay);

        (BitMask<GamePlayer> winnersRawMask, ulong extraWinRawMask, GameEndDetail detail) CheckWinners(int prewinnersMask, Virial.Game.GameEnd gameEnd, GameEndReason reason, BitMask<GamePlayer>? lastWinners)
        {
            GameEndDetail detail = new();
            lastWinners ??= new EmptyMask<GamePlayer>();

            int winnersRawMask = prewinnersMask;
            int blockedRawMask = 0;

            if (gameEnd.AllowWin)
            {
                //勝者が先に決まっている分は判定イベントを通らないので、ここで理由を与える
                if (preWinnerReason != null)
                    foreach (var p in allModPlayers.Values) if ((prewinnersMask & (1 << p.PlayerId)) != 0) detail.AddReason(p.PlayerId, preWinnerReason);

                //勝利者を洗い出す
                foreach (var p in allModPlayers.Values) winnersRawMask |= GameEntityManager.Run(new PlayerCheckWinEvent(p, gameEnd, lastWinners, detail)).IsWin ? (1 << p.PlayerId) : 0;
                detail.EndPhase(NebulaGameEnd.PhaseCheckWin, BitMasks.AsPlayer((uint)winnersRawMask));

                //勝利のブロックチェック
                FunctionalMask<GamePlayer> winnerMask = new(p => (winnersRawMask & (1 << (p?.PlayerId ?? 24))) != 0);

                foreach (var p in allModPlayers.Values) blockedRawMask |= GameEntityManager.Run(new PlayerBlockWinEvent(p, winnerMask, gameEnd, lastWinners, detail)).IsBlocked ? 1 << p.PlayerId : 0;

                //ブロックチェックの結果を統合
                winnersRawMask &= ~blockedRawMask;
                detail.EndPhase(NebulaGameEnd.PhaseBlockWin, BitMasks.AsPlayer((uint)winnersRawMask));

                //追加勝利の判定
                EditableBitMask<Virial.Game.ExtraWin> extraWinMask = new HashSetMask<Virial.Game.ExtraWin>();
                for (int phase = 0; phase < (int)ExtraWinCheckPhase.PhaseMax; phase++)
                {
                    int extraMask = 0;
                    foreach (var p in allModPlayers.Values) extraMask |= GameEntityManager.Run(new PlayerCheckExtraWinEvent(p, winnerMask, extraWinMask, gameEnd, (ExtraWinCheckPhase)phase, lastWinners, detail)).IsExtraWin ? 1 << p.PlayerId : 0;

                    //追加勝利の結果を統合
                    winnersRawMask |= extraMask;
                    detail.EndPhase(NebulaGameEnd.PhaseExtraWin[phase], BitMasks.AsPlayer((uint)winnersRawMask));
                }

                //追加勝利の理由を拾い出す
                ulong extraWinRawMask = 0;
                foreach (var exWin in ExtraWin.AllExtraWins) if (extraWinMask.Test(exWin)) extraWinRawMask |= exWin.ExtraWinMask;

                return (BitMasks.AsPlayer((uint)winnersRawMask), extraWinRawMask, detail);
            }
            else
            {
                return (new EmptyMask<GamePlayer>(), 0, detail);
            }
        }
    }

    public void OnMeetingStart()
    {

        if (GamePlayer.LocalPlayer?.IsDead ?? false) ChangeToSpectator();

        foreach (var p in allModPlayers) p.Value.Unbox().OnMeetingStart();

        var meetingProps = GameEntityManager.Run(new MeetingStartEvent());
        MeetingHudExtension.CanVote = meetingProps.CanVote;

        Scheduler.Execute(RPCScheduler.RPCTrigger.PreMeeting);
    }

    public void OnMeetingEnd(GamePlayer[]? players)
    {
        if (GamePlayer.LocalPlayer?.IsDead ?? false) ChangeToSpectator();

        foreach (var p in PlayerControl.AllPlayerControls.GetFastEnumerator()) p.onLadder = false;

        ConsoleRestriction?.OnMeetingEnd();
        Scheduler.Execute(RPCScheduler.RPCTrigger.AfterMeeting);
    }

    public void OnFollowerCameraUpdate()
    {
        if(HudManager.InstanceExists) WideCamera.Update();
    }

    public void OnLateUpdate()
    {
        GameEntityManager.Run(GameLateUpdateEvent.Get(this));
    }

    public void OnUpdate() {
        var deltaTime = Time.deltaTime;

        CurrentTime += deltaTime;

        //WideCamera.Update();
        GameEntityManager.Update();

        GameEntityManager.Run(GameHudUpdateEvent.Get(this, deltaTime, CurrentTime, Time.time));

        var localPlayer = AmongUsLLImpl.LocalPlayer;
        if (!localPlayer.AsBoolFast()) return;
        //バニラボタンの更新
        var localModInfo = GamePlayer.LocalPlayer?.Unbox();
        if (localModInfo != null)
        {

            //ベントボタン
            var inVent = localPlayer.inVent;
            var ventTimer = inVent ? localModInfo.Role?.VentDuration : localModInfo.Role?.VentCoolDown;
            string ventText = "";
            float ventPercentage = 0f;
            if (ventTimer != null && ventTimer.IsProgressing)
            {
                ventText = Mathn.CeilToInt(ventTimer.CurrentTime).ToString();
                ventPercentage = ventTimer.Percentage;
            }
            //退出処理中はVent.currentVentが先にnullになるため、何もしない
            if (ventTimer != null && !ventTimer.IsProgressing && inVent && Vent.currentVent.AsBoolFast())
            {
                Vent.currentVent.SetButtons(false);
                var exitVent = Vent.currentVent.GetValidVent();
                if(exitVent != null) localPlayer.MyPhysics.RpcExitVent(exitVent.Id);
            }

            var ventButton = AmongUsLLImpl.HudManagerInstance.ImpostorVentButton;
            ventButton.SetCooldownFill(ventPercentage);
            CooldownHelpers.SetCooldownNormalizedUvs(ventButton.graphic);
            ventButton.cooldownTimerText.text = ventText;
            ventButton.cooldownTimerText.color = (inVent ? VColor.Green : VColor.White).ToUnityColor();
            
            //サボタージュボタン


            //ローカルモジュール
            AttributeShower.Update(localModInfo);

            TBCLFields.Update();
        }

    }

    public void OnFixedAlwaysUpdate(float deltaTime)
    {
        GameEntityManager.Run(UpdateEvent.Get(deltaTime));

        //ベントのターゲットを修正する
        var localModInfo = LocalPlayer;
        if (localModInfo != null)
        {
            var ventButton = HudManager.Instance.ImpostorVentButton;
            if (localModInfo.Role?.PreventUsingVent ?? false) ventButton.SetTarget(null);

            //無効なベントをターゲットしている場合は対象から外す。
            UtilityInvalidationSystem.Instance.CurrentInvalidVent = null;
            if (ventButton.currentTarget.AsBoolFast(out var target) && target.TryGetComponent<InvalidVent>(out var invalidVent))
            {
                UtilityInvalidationSystem.Instance.CurrentInvalidVent = invalidVent;
                ventButton.SetTarget(null);
            }
        }

    }

    /// <summary>間を置いた更新を、最後に呼び出した時刻。</summary>
    private float lastInfrequentUpdate = 0f;

    public void OnFixedUpdate(float deltaTime) {
        GameEntityManager.Run(GameUpdateEvent.Get(this, deltaTime, CurrentTime, Time.time), shouldNotCheckGameEnd: false);

        RunInfrequentUpdate();

        if (AmongUsClient.Instance.GameState == InnerNet.InnerNetClient.GameStates.Started)
        {
            var killButton = HudManager.Instance.KillButton;
            if (killButton.gameObject.active)
            {
                var info = GamePlayer.LocalPlayer;
                if (info != null && (info.IsDived || info.IsBlown || info.VanillaPlayer.inVent))
                {
                    killButton.SetTarget(null);
                }
                else if (info != null)
                {
                    KillButtonTracker ??= ObjectTrackers.ForPlayerlike(NebulaAPI.CurrentGame!, null, info, (p) => (info.AllAbilities.Any(a => a.KillIgnoreTeam) ? ObjectTrackers.PlayerlikeStandardPredicate(p) : ObjectTrackers.PlayerlikeLocalKillablePredicate(p)) && killButton.gameObject.active, Palette.ImpostorRed, Roles.Impostor.Impostor.CanKillHidingPlayerOption);
                    bool hasAnyTarget = KillButtonTracker.CurrentTarget != null;
                    
                    if (hasAnyTarget)
                        killButton.SetEnabled();
                    else
                        killButton.SetDisabled();
                    //HudManager.Instance.KillButton.SetTarget(KillButtonTracker.CurrentTarget?.VanillaPlayer);
                }
                else
                {
                    killButton.SetTarget(null);
                }
            }
        }
    }
    public void OnGameStart()
    {
        StartedAtUtc = DateTime.UtcNow;

        WideCamera.OnGameStart();
        new GameMapImpl();

#if PC
        //マップの取得
        RuntimeAsset.MinimapPrefab = AmongUsLLImpl.ShipStatusInstance.MapPrefab;
        RuntimeAsset.MinimapPrefab.gameObject.MarkDontUnload();
        RuntimeAsset.MapScale = AmongUsLLImpl.ShipStatusInstance.MapScale;

#endif

        foreach (var p in allModPlayers) p.Value.Unbox().OnGameStart();
        GameEntityManager.Run(new GameStartEvent(this), true);

        HudManager.Instance.UpdateHudContent();
        ConsoleRestriction?.OnGameStart();

        //統計の更新
        new StaticAchievementToken("stats.gamePlay");
        new StaticAchievementToken("stats.role." + LocalPlayer.Role.Role.InternalName + ".assigned");
        LocalPlayer.Modifiers.Do(m => new StaticAchievementToken("stats.modifier." + m.Modifier.InternalName + ".assigned"));
    }

    public void OnGameEnd()
    {
        EndedAtUtc = DateTime.UtcNow;

        GameStatistics.RecordEvent(new GameStatistics.Event(GameStatistics.EventVariation.GameEnd, null, 0) { RelatedTag = EventDetail.GameEnd });

        //幽霊役職の割り当てはここで確認する
       if(LocalPlayer.GhostRole != null)new StaticAchievementToken("stats.ghostRole." + LocalPlayer.GhostRole.Role.InternalName + ".assigned");

        //実績

        //自身が勝利している場合
        bool wasWon = EndState!.Winners.Test(GamePlayer.LocalPlayer);
        if (wasWon) {
            //生存しているマッドメイト除くクルー陣営
            var aliveCrewmate = allModPlayers.Values.Where(p => !p.IsDead && p.IsTrueCrewmate);
            int aliveCrewmateCount = aliveCrewmate?.Count() ?? 0;
            if (EndState!.EndReason == GameEndReason.Task)
            {
                if(allModPlayers.Values.All(p => !p.IsDead)) new StaticAchievementToken("challenge.crewmate");
                if (aliveCrewmateCount == 0 && LocalPlayer?.Role.Role.Category == RoleCategory.CrewmateRole) new StaticAchievementToken("noCrewmate");
            }
            if(EndState!.EndCondition == NebulaGameEnd.CrewmateWin && aliveCrewmateCount == 1 && aliveCrewmate!.First().AmOwner) new StaticAchievementToken("challenge.lastCrewmate");
            
            if(Helpers.CurrentMonth == 2 && !LocalPlayer!.IsDead && EndState!.EndCondition == NebulaGameEnd.CrewmateWin && EndState!.EndReason == GameEndReason.Situation && GamePlayer.LocalPlayer.Tasks.IsCompletedCurrentTasks) new StaticAchievementToken("setsubun");

            static bool MetChallengeCond((int impostors, bool allImpostorsAlive) val) => val.impostors >= 2 && val.allImpostorsAlive;
            static (int impostors, bool allImpostorsAlive) AggregateFunc((int impostors, bool allImpostorsAlive) val, GamePlayer player) => (val.impostors + (player.IsImpostor ? 1 : 0), val.allImpostorsAlive && (!player.IsImpostor || !player.IsDead));
            if (EndState!.EndReason == GameEndReason.Situation && EndState!.EndCondition == NebulaGameEnd.ImpostorWin &&
                /* 自陣営2人以上で仲間が全員生存 */
    MetChallengeCond(allModPlayers.Values.Aggregate((0, true), AggregateFunc)) &&
                /*キル数2以上*/ allModPlayers.Values.Count(p => p.MyKiller?.AmOwner ?? false) >= 2 &&
                /*最後の死亡者をキルしている*/ (allModPlayers.Values.MaxBy(p => (float)p.DeathTime)?.MyKiller?.AmOwner ?? false))
                new StaticAchievementToken("challenge.impostor");

            //各役職・終了条件の勝利回数に加算
            new StaticAchievementToken("stats.role." + LocalPlayer!.Role.Role.InternalName + ".won");
            LocalPlayer.Modifiers.Do(m => new StaticAchievementToken("stats.modifier." + m.Modifier.InternalName + ".won"));
            if (LocalPlayer.GhostRole != null) new StaticAchievementToken("stats.ghostRole." + LocalPlayer.GhostRole.Role.InternalName + ".won");
        }

        new StaticAchievementToken($"stats.end.{(wasWon ? "win" : "lose")}.{(EndState.EndCondition.ImmutableId ?? "-")}");


        if (Helpers.CurrentMonth == 9 && NebulaGameManager.Instance!.RoleHistory.Count(h => !h.IsModifier && h.PlayerId == GamePlayer.LocalPlayer.PlayerId) >= 6) new StaticAchievementToken("autumnSky");
    }

    public GamePlayer? GetPlayer(byte playerId)
    {
        return allModPlayers.TryGetValue(playerId, out var v) ? v : null;
    }

    public IPlayerlike? GetPlayerlike(int playerlikeId)
    {
        return allPlayerlikes.TryGetValue(playerlikeId, out var v) ? v : null;
    }

    public void CheckGameState(bool asNormalGame = true)
    {
        switch (GameState)
        {
            case NebulaGameStates.NotStarted:
                if (PlayerControl.AllPlayerControls.Count == allModPlayers.Count)
                {
#if PC
                    LobbySlideManager.Abandon();
#endif
                    if (asNormalGame)
                    {
                        DestroyableSingleton<HudManager>.Instance.StartCoroutine(DestroyableSingleton<HudManager>.Instance.CoShowIntro());
                        DestroyableSingleton<HudManager>.Instance.HideGameLoader();
                    }
                    GameState = NebulaGameStates.Initialized;
                }
                break;
        }
    }

    internal void SetGameModeModule() => (this as Virial.Game.Game).SetGameMode(GeneralConfigurations.CurrentGameMode.InstantiateModule());
    

    IPreStartProcess? preStartProcess = null;

    public void StartPreStartProcess(IPreStartProcess process)
    {
        if(GameState == NebulaGameStates.NotStarted)
        {
#if PC
            LobbySlideManager.Abandon();
#endif
            DestroyableSingleton<HudManager>.Instance.HideGameLoader();

            //プレゲームプロセスの開始
            if (preStartProcess == null)
            {
                preStartProcess = process;
                if(process == null) return;
                preStartProcess.Start(this);
            }
        }
    }

    public IEnumerator CoWaitAndEndGame()
    {
        if (GameState != NebulaGameStates.Finished) GameState = NebulaGameStates.WaitGameResult;

        while (ExileController.Instance.AsBoolFast() && !Minigame.Instance.AsBoolFast()) yield return null;
        while ((HudManager.Instance.shhhEmblem.isActiveAndEnabled || IntroCutscene.Instance.AsBoolFast()) && !Minigame.Instance.AsBoolFast()) yield return null;
        float transitionDelay = EndState?.TransitionDelay ?? 0f;
        if (transitionDelay > 0f) yield return new WaitForSeconds(transitionDelay);
        yield return DestroyableSingleton<HudManager>.Instance.CoFadeFullScreen(Color.clear, Color.black, 0.5f, false);
        if (AmongUsLLImpl.AmongUsClientInstance.AmHost) AmongUsLLImpl.GameManagerInstance.RpcEndGame(EndState?.EndCondition == NebulaGameEnd.CrewmateWin ? GameOverReason.CrewmatesByTask : GameOverReason.ImpostorsByKill, false);

        while (GameState != NebulaGameStates.Finished) yield return null;

        SceneManager.LoadScene("EndGame");
        yield break;
    }

    public void ReceiveVanillaGameResult()
    {
        GameState = NebulaGameStates.Finished;
    }

    private bool calledToGameEnd = false;
    /// <summary>
    /// ゲーム終了の処理を開始します。
    /// NoSの終了RPCとバニラの終了の両方から呼ばれうるため、1回のゲームで1回だけ実行します。
    /// </summary>
    public void ToGameEnd()
    {
        if (calledToGameEnd) return;
        calledToGameEnd = true;

        var minigame = Minigame.Instance;
        if (minigame.AsBoolFast())
        {
            try
            {
                minigame.Close();
                minigame.Close();
            }
            catch
            {
            }
        }

        NebulaManager.Instance.StartCoroutine(CoWaitAndEndGame().WrapToIl2Cpp());
    }

    public IEnumerable<GamePlayer> AllPlayerInfo => allModPlayers.Values;
    public IEnumerable<IPlayerlike> AllPlayerlike => allPlayerlikes.Values;
    public int AllPlayersNum => allModPlayers.Count;

    public void AllAssignableAction(Action<RuntimeAssignable> action)
    {
        foreach (var p in AllPlayerInfo) p.Unbox().AssignableAction(action);
    }

    /// <param name="preWinnerReason"><paramref name="winnersMask"/> のプレイヤーに与える勝利の理由。</param>
    /// <param name="transitionDelay">ゲーム終了の画面遷移を遅らせる秒数。</param>
    public void RpcInvokeSpecialWin(Virial.Game.GameEnd endCondition, int winnersMask, CommunicableTextTag? preWinnerReason = null, float transitionDelay = 0f)
    {
        RpcInvokeSpecialTrigger.Invoke((endCondition.Id, winnersMask, preWinnerReason?.Id ?? -1, transitionDelay));
    }

    private static readonly RemoteProcess<(int id, int winnersMask, int reasonId, float transitionDelay)> RpcInvokeSpecialTrigger = new("SpecialTrigger", (message, _) => {
        if (NebulaAPI.CurrentGame?.GameMode?.AllowSpecialGameEnd ?? false)
        {
            GameEnd.TryGet((byte)message.id, out var end);
            Instance!.CriteriaManager.Trigger(end!, GameEndReason.Special, BitMasks.AsPlayer((uint)message.winnersMask),
                message.reasonId >= 0 ? TranslatableTag.ValueOf(message.reasonId) : null, message.transitionDelay);
        }
    });

    public void RpcInvokeForciblyWin(GameEnd endCondition, int winnersMask)
    {
        RpcSpecialWin.Invoke(new(endCondition.Id, winnersMask));
    }

    public bool TryGetProperty(string id,out INebulaProperty? property)
    {
        foreach (var p in allModPlayers.Values) if (p.Unbox().TryGetProperty(id, out property)) return true;

        property = null;
        return false;
    }

    static RemoteProcess<(byte id, int winnersMask)> RpcSpecialWin = new(
        "SpecialWin",
        (message, _) =>
        {
            if (!AmongUsClient.Instance.AmHost) return;
            GameEnd.TryGet(message.id, out var end);
            NebulaGameManager.Instance?.InvokeEndGame(end, GameEndReason.Special, message.winnersMask);
        }
        );

    public readonly static RemoteProcess<bool> RpcStartGame = new(
        "StartGame",
        (asNormal, _) =>
        {
            NebulaGameManager.Instance?.CheckGameState(asNormal);
            NebulaGameManager.Instance?.AllAssignableAction(r=> {
                r.ActivateAssignable();
            });
        }

        );

    public GamePlayer? LastDead
    {
        get
        {
            var dead = allModPlayers.Values.MaxBy(p => (float)p.DeathTime);
            if ((float)dead?.DeathTime > 0f) return dead;
            return null;
        }
    }

    // Virial.Game.Game
    Virial.Game.Player? Virial.Game.Game.GetPlayer(byte playerId)=>GetPlayer(playerId);

    IEnumerable<Virial.Game.Player> Virial.Game.Game.GetAllPlayers() => AllPlayerInfo;
    IReadOnlyList<Virial.Game.Player> Virial.Game.Game.GetAllOrderedPlayers()
    {
        if(allOrderedPlayers == null || allOrderedPlayers.Length != AllPlayerInfo.Count()) allOrderedPlayers = allModPlayers.Values.OrderBy(p => p.PlayerId).ToArray();
        return allOrderedPlayers;
    }
    IEnumerable<IPlayerlike> Virial.Game.Game.GetAllPlayerlikes() => allPlayerlikes.Values;

    void Virial.Game.Game.TriggerGameEnd(GameEnd gameEnd, GameEndReason reason, EditableBitMask<GamePlayer>? additionalWinners) => CriteriaManager.Trigger(gameEnd, reason, additionalWinners);
    void Virial.Game.Game.RequestGameEnd(GameEnd gameEnd, BitMask<GamePlayer> winners, CommunicableTextTag? preWinnerReason, float transitionDelay) => RpcInvokeSpecialWin(gameEnd, AllPlayerInfo.Where(p => winners.Test(p)).Aggregate(0, (v, p) => v | (1 << p.PlayerId)), preWinnerReason, transitionDelay);

    private Cache<GamePlayer> localPlayerCache;
    public GamePlayer LocalPlayer => localPlayerCache.Get();
    KillButtonLikeHandler Virial.Game.Game.KillButtonLikeHandler => killButtonLikeHandler;

    bool Virial.ILifespan.IsDeadObject => NebulaGameManager.Instance != this;
    EmergencyMeeting? Virial.Game.Game.CurrentMeeting => ModSingleton<EmergencyMeeting>.Instance;
    GameMap? Virial.Game.Game.CurrentMap => ModSingleton<GameMap>.Instance;

    public readonly static RemoteProcess<GamePlayer> RpcTryAssignGhostRole = new(
        "TryAssignGhostRole",
        (message, _) =>
        {
            if (message.AttemptedGhostAssignment) return;

            if (AmongUsLLImpl.AmongUsClientInstance.AmHost)
            {
                var role = Instance?.RoleAllocator?.AssignToGhost(message);
                if (role != null) message.Unbox().RpcInvokerSetGhostRole(role, null).InvokeSingle();
            }
            message.AttemptedGhostAssignment = true;
        }
        );

    //添える数値は有無を別の値で持つ。特定の値を「無し」の合図に使うと、その値自体を載せられなくなる。
    private readonly static RemoteProcess<(GamePlayer player, UnityEngine.Vector2 position, string id, int argument, bool hasArgument)> RpcGameAction = new(
        "GameAction",
        (message, _) =>
        {
            if (GameActionType.TryGetActionType(message.id, out var actionType))
            {
                var ev = new PlayerDoGameActionEvent(message.player, actionType, message.position, message.hasArgument ? message.argument : null);
                GameOperatorManager.Instance?.Run(ev);
            }
        }
        );

    /// <summary>
    /// プレイヤーが何かを行ったことを全クライアントへ知らせる。
    /// </summary>
    /// <param name="player">行った本人。</param>
    /// <param name="argument">
    /// 行動に添える数値。後から個別に指し示したいものがあるとき、その識別子を載せる。
    /// </param>
    public void RpcDoGameAction(GamePlayer player, UnityEngine.Vector2 position, GameActionType actionType, int? argument = null) =>
        RpcGameAction.Invoke((player, position, actionType.Id, argument ?? 0, argument.HasValue));

    private void RunInfrequentUpdate()
    {
        var elapsed = CurrentTime - lastInfrequentUpdate;
        if (elapsed < GameInfrequentUpdateEvent.Interval) return;

        lastInfrequentUpdate += GameInfrequentUpdateEvent.Interval;
        if (CurrentTime - lastInfrequentUpdate > GameInfrequentUpdateEvent.Interval) lastInfrequentUpdate = CurrentTime;

        GameEntityManager.Run(GameInfrequentUpdateEvent.Get(this, elapsed, CurrentTime, Time.time));
    }

    public bool HavePassed(float since, float duration) => since + duration < CurrentTime;

    internal void RemovePlayerlike(IPlayerlike player) => allPlayerlikes.Remove(player.PlayerlikeId);

    private List<KeyInputMapper> inputMappers = [];
    public Virial.Compat.VirtualKeyInput MapInput(Virial.Compat.VirtualKeyInput input)
    {
        Virial.Compat.VirtualKeyInput Postfix(Virial.Compat.VirtualKeyInput input)
        {
            if (input == Virial.Compat.VirtualKeyInput.FixedAbility) return Virial.Compat.VirtualKeyInput.Ability;
            return input;
        }
        for (int i = inputMappers.Count - 1; i >= 0; i--)
        {
            if (inputMappers[i].lifespan.IsDeadObject) continue;
            return Postfix(inputMappers[i].mapper.Invoke(input));
        }
        return Postfix(input);
    }

    public void RegisterInputMapper(Func<Virial.Compat.VirtualKeyInput, Virial.Compat.VirtualKeyInput> mapper, ILifespan lifespan)
    {
        inputMappers.Add(new(mapper, lifespan));
    }

    public void PushSystemMessage(string text, bool chatOnly = false)
    {
        if (!HudManager.InstanceExists) return;
        systemMessageShower ??= new(HudManager.Instance);
        systemMessageShower.ShowMessage(text, chatOnly);
    }

    float Virial.Game.Game.CurrentRawTime => this.CurrentTime;
    Virial.Utilities.TimeMoment Virial.Game.Game.CurrentTime => new(this.CurrentTime);

    float Virial.Game.Game.ScreenRate => WideCamera.CurrentRate;
    float Virial.Game.Game.ScreenGoalRate => WideCamera.TargetRate;
}

internal record KeyInputMapper(Func<Virial.Compat.VirtualKeyInput, Virial.Compat.VirtualKeyInput> mapper, ILifespan lifespan);
internal static class NebulaGameManagerExpansion
{
    static internal GamePlayer? GetModInfo(this PlayerControl? player)
    {
        if (!player.AsBoolFast()) return null;
        return NebulaGameManager.Instance?.GetPlayer(player!.PlayerId);
    }
}

