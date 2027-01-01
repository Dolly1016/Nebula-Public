using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Runtime.CompilerServices;
using Virial.Assignable;
using Virial.Attributes;
using Virial.Command;
using Virial.DI;
using Virial.Helpers;
using Virial.Media;
using Virial.Text;
using Virial.Utilities;

namespace Virial.Game;

public enum KillResult
{
    /// <summary>
    /// キルの成功を表します。
    /// </summary>
    Kill,
    /// <summary>
    /// キルが防がれたことを表します。
    /// </summary>
    Guard,
    /// <summary>
    /// エフェクト付きでキルが防がれたことを表します。
    /// </summary>
    ObviousGuard,
    /// <summary>
    /// 条件に適わず、キル要求が却下されたことを表します。
    /// </summary>
    Rejected,
}

/// <summary>
/// 効果の良し悪しを表します。
/// </summary>
public enum PlayerAttributeValence
{
    /// <summary>
    /// 正の効果です。
    /// </summary>
    Positive,
    /// <summary>
    /// 負の効果です。
    /// </summary>
    Negative,
    /// <summary>
    /// 良くも悪くもない効果です。
    /// </summary>
    Neutral,
    /// <summary>
    /// 倍率が1より大きいときに正の効果、1より小さいときに負の効果です。
    /// </summary>
    FollowRatio,
    /// <summary>
    /// 倍率が1より小さいときに正の効果、1より大きいときに負の効果です。
    /// </summary>
    InvertRatio,
}

public interface IPlayerAttribute
{
    internal int Id { get; }
    internal string Name { get; }
    internal string UIName { get; }
    
    /// <summary>
    /// 分類上の属性を取得します。
    /// </summary>
    IPlayerAttribute CategorizedAttribute { get; }

    /// <summary>
    /// 効果の良し悪しを取得します。
    /// </summary>
    PlayerAttributeValence Valence { get; }

    /// <summary>
    /// この属性のアイコンを指定します。
    /// </summary>
    Media.Image Image { get; }

    /// <summary>
    /// プレイヤーが属性を認識できるかどうか調べます。
    /// </summary>
    /// <param name="player"></param>
    /// <returns></returns>
    bool CanCognize(Player player);
}

public static class PlayerAttributes
{
    /// <summary>
    /// 加速効果を表します。速度倍率のパラメータがあります。
    /// </summary>
    static public IPlayerAttribute Accel { get; internal set; }

    /// <summary>
    /// 減速効果を表します。速度倍率のパラメータがあります。
    /// </summary>
    static public IPlayerAttribute Decel { get; internal set; }

    /// <summary>
    /// 速度反転効果を表します。速度倍率のパラメータがあります。
    /// </summary>
    static public IPlayerAttribute Drunk { get; internal set; }

    /// <summary>
    /// サイズ変更効果を表します。サイズ倍率のパラメータがあります。
    /// </summary>
    static public IPlayerAttribute Size { get; internal set; }

    /// <summary>
    /// 透明化効果を表します。
    /// </summary>
    static public IPlayerAttribute Invisible { get; internal set; }

    /// <summary>
    /// Bloodyの血の足跡効果を表します。
    /// </summary>
    static public IPlayerAttribute CurseOfBloody { get; internal set; }

    /// <summary>
    /// パーク「痕跡」の足跡効果を表します。
    /// </summary>
    static public IPlayerAttribute Footprint { get; internal set; }

    /// <summary>
    /// Effacerのインポスターにだけ見える透明化効果を表します。
    /// </summary>
    static public IPlayerAttribute InvisibleElseImpostor { get; internal set; }

    /// <summary>
    /// 即座に変化する透明化効果を表します。
    /// ドリルの演出で使用しています。
    /// </summary>
    static public IPlayerAttribute InternalInvisible { get; internal set; }


    /// <summary>
    /// Alienの情報端末からの無縁化効果を表します。
    /// </summary>
    static public IPlayerAttribute Isolation { get; internal set; }

    /// <summary>
    /// アドミン端末からの無縁化効果を表します。
    /// </summary>
    static public IPlayerAttribute IsolationAdmin { get; internal set; }

    /// <summary>
    /// バイタル端末からの無縁化効果を表します。
    /// </summary>
    static public IPlayerAttribute IsolationVitals { get; internal set; }

    /// <summary>
    /// Buskerの偽装死を隠蔽する効果を表します。効果は偽装死に限らず適用されます。
    /// </summary>
    static public IPlayerAttribute BuskerEffect { get; internal set; }

    /// <summary>
    /// 左右反転効果を表します。
    /// </summary>

    static public IPlayerAttribute FlipX { get; internal set; }

    /// <summary>
    /// 上下反転効果を表します。
    /// </summary>
    static public IPlayerAttribute FlipY { get; internal set; }

    /// <summary>
    /// 左右上下反転効果を表します。実際の効果は180度回転です。
    /// </summary>
    static public IPlayerAttribute FlipXY { get; internal set; }

    /// <summary>
    /// 表示範囲拡大/縮小効果を表します。
    /// </summary>
    static public IPlayerAttribute ScreenSize { get; internal set; }

    /// <summary>
    /// 視界拡大/縮小効果を表します。
    /// </summary>
    static public IPlayerAttribute Eyesight { get; internal set; }

    /// <summary>
    /// モザイク効果を表します。
    /// </summary>
    static public IPlayerAttribute Roughening { get; internal set; }

    /// <summary>
    /// Thuriferの感染状態を表します。
    /// </summary>
    static public IPlayerAttribute Thurifer { get; internal set; }

    /// <summary>
    /// クールダウンの進行速度上昇効果を表します。
    /// </summary>
    static public IPlayerAttribute CooldownSpeed { get; internal set; }

    /// <summary>
    /// 壁越しでも姿が見えるようになる効果を表します。
    /// 通常、視点主との間に壁を挟むプレイヤーは見えなくなりますが、この効果を持つ間はその判定を無視します。
    /// </summary>
    static public IPlayerAttribute VisibleThroughWall { get; internal set; }

    /// <summary>
    /// 姿はそのままに、頭上の名前表示だけを隠す効果を表します。
    /// 名前表示には役職名も含まれます。
    /// </summary>
    static public IPlayerAttribute HiddenName { get; internal set; }

    /// <summary>
    /// 通報および緊急会議の開始を抑制します。
    /// </summary>
    static public IPlayerAttribute Suppressed { get; internal set; }

    /// <summary>
    /// プレイヤーの表示色にRGBを乗じる効果を表します。色は徐々に変化します。
    /// </summary>
    static public IPlayerAttribute ColorMultiplier { get; internal set; }

    /// <summary>
    /// プレイヤーの表示色にRGBを乗じる効果を表します。色は即座に変化します。
    /// </summary>
    static public IPlayerAttribute ColorMultiplierImmediately { get; internal set; }
}

public class Outfit
{
    internal NetworkedPlayerInfo.PlayerOutfit outfit { get; private set; }
    internal OutfitTag[] tags { get; private set; }

    internal Outfit(NetworkedPlayerInfo.PlayerOutfit outfit, OutfitTag[] tags, bool clone = false)
    {
        if (clone)
        {
            this.outfit = new();
            this.outfit.HatId = outfit.HatId;
            this.outfit.VisorId = outfit.VisorId;
            this.outfit.SkinId = outfit.SkinId;
            this.outfit.ColorId = outfit.ColorId;
            this.outfit.PetId = outfit.PetId;
            this.outfit.PlayerName = outfit.PlayerName;
            this.outfit.NamePlateId = outfit.NamePlateId;
        }
        else
        {
            this.outfit = outfit;
        }

        this.tags = tags;
    }

    public override bool Equals(object? obj)
    {
        NetworkedPlayerInfo.PlayerOutfit? outfit = null;
        if (obj is Outfit o) outfit = o.outfit;
        else if (obj is NetworkedPlayerInfo.PlayerOutfit po) outfit = po;

        if(outfit != null){
            return 
                outfit.HatId == this.outfit.HatId &&
                outfit.SkinId == this.outfit.SkinId &&
                outfit.VisorId == this.outfit.VisorId &&
                outfit.ColorId == this.outfit.ColorId;
        }
        return false;
    }

    internal bool IsSame(NetworkedPlayerInfo.PlayerOutfit outfit)
    {
        return
                outfit.HatId == this.outfit.HatId &&
                outfit.SkinId == this.outfit.SkinId &&
                outfit.VisorId == this.outfit.VisorId &&
                outfit.ColorId == this.outfit.ColorId;
    }
}

public static class OutfitPriority
{
    public const int Default = 0;
    public const int Confused = 20;
    public const int OriginalThrethold = 35;
    public const int Paint = 40;
    public const int Morph = 50;
    public const int FakeSpecialOutfit = 70;
    public const int TransformedThrethold = 75;
    public const int MushroomMixup = 90;
    public const int Camouflage = 100;
}
public record OutfitTag {
    public Virial.Media.Image TagImage { get;private init; }
    private string TranslationKey { get; init; }
    public string DisplayName => NebulaAPI.Language.Translate("outfit.tag." + TranslationKey);
    public int Id { get; private init; }

    internal Predicate<NetworkedPlayerInfo.PlayerOutfit> Checker { get; private init; }

    internal OutfitTag(Virial.Media.Image tagImage, string translationKey, Predicate<NetworkedPlayerInfo.PlayerOutfit> checker)
    {
        TagImage = tagImage;
        TranslationKey = translationKey;
        Id = NebulaAPI.Hasher.GetIntegerHash(translationKey);
        Checker = checker;
        AllTags[Id] = this;
    }


    private static Dictionary<int, OutfitTag> AllTags = new();
    public static OutfitTag GetTagById(int id) => AllTags[id];
    public static IEnumerable<OutfitTag> GetAllTags() => AllTags.Values;
}
public class OutfitDefinition
{
    public record OutfitId(int ownerId, int outfitId)
    {
        static public OutfitId PlayersDefault(int playerId) => new(playerId, 0);
    }
    public OutfitId Id { get; private init; }
    public OutfitTag[] OutfitTags { get; private init; }
    internal NetworkedPlayerInfo.PlayerOutfit outfit { get; private init; }
    public string? HatArgument { get; internal set; } = null;
    public string? VisorArgument { get; internal set; } = null;
    /// <summary>
    /// trueの場合、キラーにはこの見た目の名前の代わりに、1つ下の優先度の見た目の名前が見えます。
    /// </summary>
    public bool CanSeeNameForKiller { get; init; } = false;

    internal OutfitDefinition(OutfitId id, NetworkedPlayerInfo.PlayerOutfit outfit, OutfitTag[] outfitTags)
    {
        this.Id = id;
        this.outfit = outfit;
        this.OutfitTags = outfitTags;
    }

    internal OutfitDefinition(OutfitId id, Outfit outfit)
    {
        this.Id = id;
        OutfitTags = outfit.tags;
        this.outfit = outfit.outfit;
    }

    public OutfitDefinition(OutfitDefinition original, bool keepOutfitId, string? overriddenHat = null, string? overriddenVisor = null, string? overriddenSkin = null, string? overriddenPet = null, int? overriddenColor = null, string? overriddenNameplate = null)
    {
        this.outfit = new NetworkedPlayerInfo.PlayerOutfit();
        outfit.HatId = overriddenHat ?? original.outfit.HatId;
        outfit.VisorId = overriddenHat ?? original.outfit.VisorId;
        outfit.SkinId = overriddenHat ?? original.outfit.SkinId;
        outfit.PetId = overriddenHat ?? original.outfit.PetId;
        outfit.ColorId = overriddenColor ?? original.outfit.ColorId;
        outfit.NamePlateId = overriddenNameplate ?? original.outfit.NamePlateId;
        OutfitTags = [];
        CanSeeNameForKiller = original.CanSeeNameForKiller;
        Id = keepOutfitId ? original.Id : new(-1, -1);
    }
}

public class OutfitCandidate
{
    /// <summary>
    /// 見た目に関する情報が含まれます。
    /// </summary>
    public OutfitDefinition Outfit { get; private set; }
    /// <summary>
    /// 見た目の一括操作のために使用するタグです。
    /// </summary>
    public string Tag { get; private set; }
    /// <summary>
    /// 見た目の優先度です。この数字が高いほど優先して表示されます。
    /// </summary>
    public int Priority { get; private set; }
    /// <summary>
    /// 自覚できる見た目の場合true。
    /// </summary>
    public bool SelfAware { get; private set; }
    /// <summary>
    /// この見た目が反映されないプレイヤーのマスクです。
    /// </summary>
    public BitMask<Virial.Game.Player>? IgnoreMask { get; private set; }
    public OutfitCandidate(OutfitDefinition definition, string tag, int priority, bool selfAware, BitMask<Player>? ignoreMask = null)
    {
        this.Outfit = definition;
        Tag = tag;
        Priority = priority;
        SelfAware = selfAware;
        IgnoreMask = ignoreMask;
    }
}

public record PlayerDiving();

[Flags]
public enum KillParameter
{
    WithBlink = 0x01,
    WithOverlay = 0x02,
    WithAssigningGhostRole = 0x04,
    WithKillSEWidely = 0x08,
    WithDeadBody = 0x10,
    WithViperDeadBody = 0x20, //WithDeadBodyがない限り無視されます。
    WithoutSelfSE = 0x40,
    RemoteKill = WithOverlay | WithAssigningGhostRole | WithDeadBody,
    NormalKill = WithBlink | RemoteKill,
    MeetingKill = WithOverlay | WithAssigningGhostRole | WithKillSEWidely
}

public record PlayerDeathPosition(Virial.Compat.Vector2 StartPos, Virial.Compat.Vector2 GoalPos)
{
    public Virial.Compat.Vector2 GetNearestPos(Virial.Compat.Vector2 pos) => StartPos.Distance(pos) < GoalPos.Distance(pos) ? StartPos : GoalPos;
}

public interface Player : ICommandExecutor, IArchivedPlayer, IPlayerlike
{
    public abstract record ExtraDeadInfo(CommunicableTextTag State)
    {
        public abstract string ToStateText();
    }

    // Internal

    internal PlayerControl VanillaPlayer { get; }
    internal PlayerPhysics VanillaPhysics { get; }

    // PlayerAPI
    PlayerDiving? CurrentDiving { get; }
    bool IPlayerlike.IsDived => CurrentDiving != null;

    /// <summary>
    /// 死亡時刻をゲーム開始からの経過時間で返します。
    /// </summary>
    TimeMoment? DeathTime { get; }

    /// <summary>
    /// 切断されているとき、Trueを返します。切断されている場合は死亡しているものとして扱われます。
    /// </summary>
    bool IsDisconnected { get; }

    /// <summary>
    /// 自身がこのゲームのホストである場合、Trueを返します。
    /// </summary>
    bool AmHost { get; }

    /// <summary>
    /// 梯子を使うなどの理由で操作不能な状態になっていない場合、Trueを返します。
    /// </summary>
    bool CanMove { get; }

    /// <summary>
    /// プレイヤーの現在の状態を表すタグです。
    /// </summary>
    CommunicableTextTag PlayerState { get; }
    /// <summary>
    /// プレイヤーの死因についての詳細です。死因とPlayerStateが一致しない場合は無視すべきです。
    /// </summary>
    ExtraDeadInfo? PlayerStateExtraInfo { get; set; }

    /// <summary>
    /// 陣営の基本的なキルクールダウンです。
    /// </summary>
    float TeamKillCooldown => Role.Role.Team.KillCooldown;

    internal TMPro.TextMeshPro RoleText { get; }

    /// <summary>
    /// 現在の死亡地点です。
    /// </summary>
    PlayerDeathPosition? DeathPosition { get; set; }

    // HoldingAPI

    /// <summary>
    /// いま掴んでいるプレイヤーを返します。
    /// </summary>
    Player? HoldingPlayer { get; }
    bool HoldingAnyPlayer { get; }

    /// <summary>
    /// いま掴んでいる死体を返します。
    /// </summary>
    Virial.Game.DeadBody? HoldingDeadBody { get; }
    bool HoldingAnyDeadBody { get; }

    /// <summary>
    /// 死体を掴みます。
    /// </summary>
    /// <param name="deadBody"></param>
    void HoldDeadBody(Virial.Game.DeadBody? deadBody);

    /// <summary>
    /// 掴んでいる死体を放します。
    /// このAPIはRPCを送信します。
    /// </summary>
    void ReleaseDeadBody();

    /// <summary>
    /// プレイヤーを掴みます。
    /// このAPIはRPCを送信します。
    /// </summary>
    /// <param name="player"></param>
    void HoldPlayer(Player? player);

    /// <summary>
    /// 掴んでいるプレイヤーを放します。
    /// このAPIはRPCを送信します。
    /// </summary>
    void ReleaseHoldingPlayer();

    /// <summary>
    /// 役職の関係性でキルできるかどうかをチェックします。
    /// </summary>
    /// <param name="player"></param>
    /// <returns></returns>
    bool CanKill(Player player);


    // MurderAPI

    /// <summary>
    /// プレイヤーをキルします。会議中の場合は<paramref name="killParams"/>の死体を残す設定は無視され、強制的に死体を残さないキルを起こします。
    /// このAPIはRPCを送信します。
    /// </summary>
    /// <param name="player">キル対象のプレイヤー。</param>
    /// <param name="playerState">キル後のプレイヤー状態。</param>
    /// <param name="eventDetail">キルイベントの詳細。</param>
    /// <param name="killParams">キルのパラメータ。</param>
    /// <param name="killCondition">キルが通る条件。</param>
    /// <param name="callBack">キル時に呼び出されるコールバック。</param>
    /// <returns></returns>
    void MurderPlayer(IPlayerlike player, CommunicableTextTag playerState, CommunicableTextTag? eventDetail, KillParameter killParams, KillCondition killCondition, Action<KillResult>? callBack = null);
    /// <summary>
    /// プレイヤーをキルします。会議中の場合は<paramref name="killParams"/>の死体を残す設定は無視され、強制的に死体を残さないキルを起こします。
    /// このAPIはRPCを送信します。
    /// </summary>
    /// <param name="player">キル対象のプレイヤー。</param>
    /// <param name="playerState">キル後のプレイヤー状態。</param>
    /// <param name="eventDetail">キルイベントの詳細。</param>
    /// <param name="killParams">キルのパラメータ。</param>
    /// <param name="callBack">キル時に呼び出されるコールバック。</param>
    void MurderPlayer(IPlayerlike player, CommunicableTextTag playerState, CommunicableTextTag? eventDetail, KillParameter killParams, Action<KillResult>? callBack = null)
        => MurderPlayer(player, playerState, eventDetail, killParams, KillCondition.NormalKill, callBack);
    /// <summary>
    /// 自殺します。
    /// このAPIはRPCを送信します。
    /// </summary>
    /// <param name="playerState">自殺後のプレイヤー状態。</param>
    /// <param name="eventDetail">自殺イベントの詳細。</param>
    /// <param name="killParams">キルのパラメータ。</param>
    /// <param name="callBack">自殺時に呼び出されるコールバック。</param>
    void Suicide(CommunicableTextTag playerState, CommunicableTextTag? eventDetail, KillParameter killParams, Action<KillResult>? callBack = null);
    /// <summary>
    /// 復活します。
    /// このAPIはRPCを送信します。
    /// </summary>
    /// <param name="healer">復活者。</param>
    /// <param name="position">復活位置。</param>
    /// <param name="eraseDeadBody">死体を消去したうえで復活する場合、true。</param>
    /// <param name="recordEvent">復活イベントをゲーム履歴に残す場合、true。</param>
    void Revive(Player? healer, Virial.Compat.Vector2 position, bool eraseDeadBody, bool recordEvent = true);
    /// <summary>
    /// 自身をキルした相手を返します。
    /// </summary>
    Player? MyKiller { get; }

    // ReportAPI
    void ReportDeadBody(Player deadBody, bool canInvokeInSabo = true, bool consumeEmergencyButton = false);
    /// <summary>
    /// 緊急会議を要求します。
    /// </summary>
    /// <param name="canInvokeInSabo">サボタージュ中でも会議を開けるかどうか。</param>
    /// <param name="consumeEmergencyButton">緊急ボタンの使用回数を消費するかどうか。</param>
    /// <param name="showReporterBody">会議のカットインに通報者の身体を表示するかどうか。falseの場合、ボタンを押す手だけが表示されます。</param>
    /// <param name="ignoreReporterDeath">通報者が死亡していても会議を開くかどうか。</param>
    void RequestEmergencyMeeting(bool canInvokeInSabo = false, bool consumeEmergencyButton = true, bool showReporterBody = true, bool ignoreReporterDeath = false);
    /// <summary>
    /// 既存のアドオンとの互換性のために残しているオーバーロードです。
    /// </summary>
    void RequestEmergencyMeeting(bool canInvokeInSabo, bool consumeEmergencyButton) => RequestEmergencyMeeting(canInvokeInSabo, consumeEmergencyButton, true);


    // AttributeAPI

    /// <summary>
    /// アトリビュートを付与します。
    /// このAPIはRPCを送信します。
    /// </summary>
    /// <param name="attribute">付与するアトリビュート</param>
    /// <param name="duration">効果時間</param>
    /// <param name="canPassMeeting">会議を超えて効果が持続する場合、<c>true</c></param>
    /// <param name="priority">優先度</param>
    /// <param name="duplicateTag">重複チェック用タグ</param>
    void GainAttribute(IPlayerAttribute attribute, float duration, bool canPassMeeting, int priority, string? duplicateTag = null);
    /// <summary>
    /// 係数付きアトリビュートを付与します。
    /// </summary>
    /// <remarks>
    /// v2.0.1.0で追加。<br />
    /// </remarks>
    /// <param name="attribute">付与するアトリビュート。</param>
    /// <param name="duration">効果時間。</param>
    /// <param name="ratio">係数。</param>
    /// <param name="canPassMeeting">会議を超えて効果が持続する場合、<c>true</c>。</param>
    /// <param name="priority">優先度。</param>
    /// <param name="duplicateTag">重複チェック用タグ。</param>
    void GainAttribute(IPlayerAttribute attribute, float duration, float ratio, bool canPassMeeting, int priority, string? duplicateTag = null);
    /// <summary>
    /// サイズアトリビュートを付与します。
    /// このAPIはRPCを送信します。
    /// </summary>
    /// <remarks>
    /// v2.0.1.0で追加。<br />
    /// </remarks>
    /// <param name="size">プレイヤーの大きさ。</param>
    /// <param name="duration">効果時間。</param>
    /// <param name="canPassMeeting">会議を超えて効果が持続する場合、<c>true</c>。</param>
    /// <param name="priority">優先度。</param>
    /// <param name="duplicateTag">重複チェック用タグ。</param>
    void GainSizeAttribute(Compat.Vector2 size, float duration, bool canPassMeeting, int priority, string? duplicateTag = null);

    /// <summary>
    /// 表示色の乗算アトリビュートを付与します。
    /// このAPIはRPCを送信します。
    /// </summary>
    /// <param name="color">表示色に乗じる色。透明度は無視されます。</param>
    /// <param name="duration">効果時間。</param>
    /// <param name="canPassMeeting">会議を超えて効果が持続する場合、<c>true</c>。</param>
    /// <param name="priority">優先度。</param>
    /// <param name="duplicateTag">重複チェック用タグ。</param>
    /// <param name="immediately">色を即座に変化させる場合、<c>true</c>。<c>false</c>の場合は徐々に変化します。</param>
    void GainColorAttribute(Color color, float duration, bool canPassMeeting, int priority, string? duplicateTag = null, bool immediately = false);

    /// <summary>
    /// 加減速アトリビュートを付与します。
    /// このAPIはRPCを送信します。
    /// </summary>
    /// <remarks>
    /// v2.0.1.0でGainAttributeから名前変更。<br />
    /// </remarks>
    /// <param name="speedRate">加減速の倍率。</param>
    /// <param name="duration">効果時間。</param>
    /// <param name="canPassMeeting">会議を超えて効果が持続するかどうか。</param>
    /// <param name="priority">優先度。</param>
    /// <param name="duplicateTag">重複チェック用タグ。</param>
    void GainSpeedAttribute(float speedRate, float duration, bool canPassMeeting, int priority, string? duplicateTag = null);
    
    /// <summary>
    /// アトリビュートを獲得しているかどうか調べます。
    /// </summary>
    /// <param name="attribute">調べる対象のアトリビュート。</param>
    /// <returns></returns>
    bool HasAttribute(IPlayerAttribute attribute);

    /// <summary>
    /// アトリビュートを削除します。
    /// </summary>
    /// <param name="duplicateTag"></param>
    void RemoveAttributeByTag(string duplicateTag);

    /// <summary>
    /// アトリビュートを削除します。
    /// </summary>
    void RemoveAttribute(IPlayerAttribute attribute);

    /// <summary>
    /// 現在有効化されているアトリビュートを列挙します。
    /// </summary>
    /// <returns></returns>
    IEnumerable<(IPlayerAttribute attribute, float percentage)> GetAttributes();

    /// <summary>
    /// 現在のプレイヤーサイズを取得します。
    /// </summary>
    Virial.Compat.Vector2 Size { get; }




    
    /// <summary>
    /// 自身の視点で、このプレイヤーの名前に付く装飾と色を取得します。
    /// 会議中や頭上に表示される名前と同じ規則に従います。
    /// </summary>
    /// <param name="originalText">装飾する前のテキスト。</param>
    /// <returns>装飾済みのテキストと、その色。色の指定がない場合は白を返します。</returns>
    (string text, Virial.Color color) GetDecoratedName(string originalText);

    /// <summary>
    /// 現在割り当てられている役職です。
    /// </summary>
    RuntimeRole Role { get; }
    /// <summary>
    /// 現在割り当てられている幽霊役職です。
    /// </summary>
    RuntimeGhostRole? GhostRole { get; }
    /// <summary>
    /// 現在割り当てられているモディファイアです。
    /// </summary>
    IEnumerable<RuntimeModifier> Modifiers { get; }
    /// <summary>
    /// 現在割り当てられている役職実体を全て返します。
    /// </summary>
    /// <returns></returns>
    IEnumerable<RuntimeAssignable> AllAssigned();
    /// <summary>
    /// 指定したモディファイアを取得します。
    /// </summary>
    /// <typeparam name="Modifier">モディファイアの型。</typeparam>
    /// <param name="modifier">モディファイアが割り当てられている場合、割り当てられているモディファイア。</param>
    /// <returns>モディファイアが割り当てられている場合、true。</returns>
    bool TryGetModifier<Modifier>([MaybeNullWhen(false)] out Modifier modifier) where Modifier : class, RuntimeModifier;
    /// <summary>
    /// 指定したモディファイアをすべて取得します。
    /// </summary>
    /// <typeparam name="Modifier">モディファイアの型。</typeparam>
    /// <returns>モディファイア</returns>
    IEnumerable<Modifier> GetModifiers<Modifier>() where Modifier : class, RuntimeModifier;

    /// <summary>
    /// 役職を変更します。
    /// このAPIはRPCを送信します。
    /// </summary>
    /// <remarks>
    /// v3.1.0で追加。<br />
    /// </remarks>
    /// <param name="role">変更する役職。</param>
    /// <param name="arguments">役職のパラメータ。</param>
    void SetRole(DefinedRole role, int[]? arguments = null, RoleAssignType assignType = RoleAssignType.Standard);
    /// <summary>
    /// 幽霊役職を変更します。
    /// このAPIはRPCを送信します。
    /// </summary>
    /// <remarks>
    /// v3.1.0で追加。<br />
    /// </remarks>
    /// <param name="role">変更する幽霊役職。</param>
    /// <param name="arguments">幽霊役職のパラメータ。</param>
    void SetGhostRole(DefinedGhostRole role, int[]? arguments = null, RoleAssignType assignType = RoleAssignType.Standard);
    /// <summary>
    /// モディファイアを追加します。
    /// </summary>
    /// <remarks>
    /// v3.1.0で追加。<br />
    /// </remarks>
    /// <param name="modifier">追加するモディファイア。</param>
    /// <param name="arguments">モディファイアのパラメータ。</param>
    void AddModifier(DefinedModifier modifier, int[]? arguments = null, RoleAssignType assignType = RoleAssignType.Standard);
    /// <summary>
    /// モディファイアを削除します。
    /// 該当するモディファイアをすべて削除します。
    /// </summary>
    /// <remarks>
    /// v3.1.0で追加。<br />
    /// </remarks>
    /// <param name="modifier">削除するモディファイア。</param>
    void RemoveModifier(DefinedModifier modifier);

    /// <summary>
    /// 自身の視点でのみモディファイアを削除します。
    /// 同一のモディファイアを複数所持しうる場合に使用してください。
    /// 全クライアントでこのAPIを同様に呼び出す必要があります。
    /// </summary>
    /// <remarks>
    /// v3.1.0で追加。<br />
    /// </remarks>
    /// <param name="modifier">削除するモディファイア。</param>
    void RemoveModifierLocal(RuntimeModifier modifier);

    /// <summary>
    /// 幽霊役職を割り当て済みの場合、trueを返します。
    /// </summary>
    bool AttemptedGhostAssignment { get; internal set; }

    /// <summary>
    /// 全ての能力を返します。
    /// </summary>
    IEnumerable<IPlayerAbility> AllAbilities => AllAssigned().Select(a => a.MyAbilities).Smooth()!.Concat(NonAssignableAbilities);

    /// <summary>
    /// アビリティを付与します。
    /// クライアント間で同プレイヤーのアビリティ付与状況は同期されません。
    /// </summary>
    /// <param name="ability">付与するアビリティ</param>
    /// <returns>アビリティを付与された場合、true。紐づいたプレイヤーが異なるなど受理できない場合、false。</returns>
    bool AttachAbility(IPlayerAbility ability);

    /// <summary>
    /// 役職等に関連しない、付与されたアビリティを返します。
    /// </summary>
    IEnumerable<IPlayerAbility> NonAssignableAbilities { get; }

    /// <summary>
    /// 能力を取得します。
    /// </summary>
    /// <typeparam name="Ability"></typeparam>
    /// <param name="ability"></param>
    /// <returns></returns>
    bool TryGetAbility<Ability>([MaybeNullWhen(false)]out Ability ability) where Ability : class, IPlayerAbility
    {
        bool result = AllAbilities.Find(ability => ability is Ability, out var pAbility);
        if (pAbility == null)
            ability = null;
        else
            ability = pAbility as Ability;
        return result;
    }

    /// <summary>
    /// 役職を取得します。
    /// </summary>
    /// <typeparam name="Role"></typeparam>
    /// <param name="role"></param>
    /// <returns></returns>
    bool TryGetRole<Role>([MaybeNullWhen(false)] out Role role) where Role : class, RuntimeRole
    {
        if (this.Role is Role r)
        {
            role = r;
            return true;
        }
        else
        {
            role = null;
            return false;
        }
    }
    


    /// <summary>
    /// インポスター陣営の場合、trueを返します。
    /// </summary>
    bool IsImpostor => Role.Role.Category is RoleCategory.ImpostorRole;
    bool IsImpostorlike => IsImpostor || Role.Role.IsImpostorlike;
    /// <summary>
    /// クルーメイト陣営の場合、trueを返します。マッドメイトであってもtrueを返します。
    /// </summary>
    bool IsCrewmate => Role.Role.Category is RoleCategory.CrewmateRole;
    /// <summary>
    /// マッドメイトの場合、trueを返します。
    /// </summary>
    bool IsMadmate => Role.Role.IsMadmate || Modifiers.Any(m => m.Modifier.IsMadmate);
    /// <summary>
    /// クルー陣営かつマッドメイトでないクルーメイトであればtrueを返します。
    /// <c>IsCrewmate &amp;&amp; !IsMadmate</c>と等価です。
    /// </summary>
    bool IsTrueCrewmate => IsCrewmate && !IsMadmate;
    /// <summary>
    /// キル役職の場合、trueを返します。
    /// </summary>
    bool IsKiller => Role.Role.IsKiller;
    /// <summary>
    /// 第三陣営の場合、trueを返します。
    /// </summary>
    bool IsNeutral => Role.Role.Category is RoleCategory.NeutralRole;


    /// <summary>
    /// プレイヤーの見た目を取得します。
    /// </summary>
    /// <param name="maxPriority">見た目の優先度の最大値</param>
    /// <returns></returns>
    OutfitDefinition GetOutfit(int maxPriority);

    /// <summary>
    /// プレイヤーの見た目を取得します。
    /// </summary>
    /// <param name="maxPriority">見た目の優先度の最大値</param>
    /// <param name="minPriority">見た目の優先度の最小値</param>
    /// <returns></returns>
    OutfitDefinition? GetOutfit(int? maxPriority, int minPriority);

    void AddOutfit(OutfitCandidate outfit);
    void RemoveOutfitByTag(string tag);

    /// <summary>
    /// プレイヤーの本来の見た目を取得します。
    /// </summary>
    OutfitDefinition DefaultOutfit { get; }

    Virial.Game.OutfitDefinition IArchivedPlayer.DefaultOutfit => DefaultOutfit;


    /// <summary>
    /// プレイヤーのタスク進捗を取得します。
    /// </summary>
    PlayerTasks Tasks => GetModule<PlayerTasks>()!;


    /// <summary>
    /// フェイクタスクを実際に実行できるか否かを取得します。
    /// </summary>
    bool CanDoFakeTask { get; }

    bool CanInvokeSabotage => AllAbilities.Any(a => a.CanInvokeSabotage) || (IsImpostor && !AllAbilities.Any(a => a.BlockSabotage));

    /// <summary>
    /// キルボタンを表示すべきか否かを取得します。
    /// </summary>
    bool ShowKillButton => (Role?.HasVanillaKillButton ?? false) && AllowToShowKillButtonByAbilities;

    /// <summary>
    /// 能力がキルボタンの表示を許可しているかを返します。
    /// </summary>
    bool AllowToShowKillButtonByAbilities => AllAssigned().All(assigned => assigned.MyAbilities.All(ability => !(ability?.HideKillButton ?? false)));

    /// <summary>
    /// 視界が壁を無視する場合、trueを返します。
    /// </summary>
    bool EyesightIgnoreWalls => (Role?.EyesightIgnoreWalls ?? false) || AllAbilities.Any(a => a.EyesightIgnoreWalls);

    /// <summary>
    /// 自身が操作するプレイヤーを取得します。
    /// </summary>
    public static Player? LocalPlayer => NebulaAPI.instance.CurrentGame?.LocalPlayer;
    /// <summary>
    /// 全プレイヤーを取得します。
    /// </summary>
    public static IEnumerable<Player> AllPlayers => NebulaAPI.instance.CurrentGame?.GetAllPlayers() ?? [];
    /// <summary>
    /// 全プレイヤーをPlayerIdの順で取得します。
    /// </summary>
    public static IReadOnlyList<Player> AllOrderedPlayers => NebulaAPI.instance.CurrentGame?.GetAllOrderedPlayers() ?? [];

    /// <summary>
    /// 自分自身が通常のクルーメイトだと自認している場合、trueを返します。
    /// </summary>
    bool FeelBeTrueCrewmate { get; set; }

    /// <summary>
    /// プレイヤーを取得します。
    /// </summary>
    /// <param name="playerId">プレイヤーID</param>
    /// <returns></returns>
    public static Player? GetPlayer(byte playerId) => NebulaAPI.instance.CurrentGame?.GetPlayer(playerId);

    /// <summary>
    /// 与えられたプレイヤーが仲間である場合、trueを返します。
    /// 主に称号の獲得条件で仲間かどうか調べるときに使用します。
    /// </summary>
    /// <param name="player"></param>
    /// <returns></returns>
    bool IsSameSideOf(Player player);
}
