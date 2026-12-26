using Virial.Components;
using Virial.DI;

namespace Virial.Game;

/// <summary>
/// 現在プレイ中のゲームを表します。
/// </summary>
public interface Game : IModuleContainer, ILifespan, IArchivedGame
{
    IGameModeModule? GameMode { get; }

    GameParameters GameParameter { get; }

    /// <summary>
    /// プレイヤーを取得します。
    /// </summary>
    /// <param name="playerId">プレイヤーのID</param>
    /// <returns>IDが一致するプレイヤー 存在しない場合はnull</returns>
    Player? GetPlayer(byte playerId);

    /// <summary>
    /// プレイヤーのような対象を取得します。
    /// </summary>
    /// <param name="playerlikeId">プレイヤーのような対象のID</param>
    /// <returns>IDが一致するプレイヤー 存在しない場合はnull</returns>
    IPlayerlike? GetPlayerlike(int playerlikeId);

    /// <summary>
    /// 自身が操作するプレイヤー。
    /// 即ちこのプレイヤーの<see cref="Player.AmOwner"/>がtrueであることを意味します。
    /// </summary>
    Player LocalPlayer { get; }

    EmergencyMeeting? CurrentMeeting { get; }
    GameMap? CurrentMap { get; }

    /// <summary>
    /// ゲーム中の全プレイヤーを取得します。
    /// </summary>
    /// <returns>ゲーム中の全プレイヤー</returns>
    IEnumerable<Player> GetAllPlayers();
    IReadOnlyList<Player> GetAllOrderedPlayers();

    IEnumerable<IPlayerlike> GetAllPlayerlikes();

    KillButtonLikeHandler KillButtonLikeHandler { get; }

    internal void RegisterEntity(IGameComponent entity, ILifespan lifespan, Action? onSubscribed = null);

    /// <summary>
    /// ゲーム終了をトリガーします。
    /// この操作はホストのみ有効です。
    /// </summary>
    /// <param name="gameEnd"></param>
    /// <param name="reason"></param>
    /// <param name="additionalWinners"></param>
    void TriggerGameEnd(GameEnd gameEnd, Virial.Game.GameEndReason reason, EditableBitMask<Virial.Game.Player>? additionalWinners = null);

    /// <summary>
    /// ゲーム終了のトリガーをホストに依頼します。
    /// 終了理由は<see cref="GameEndReason.Special"/>として扱われます。
    /// </summary>
    /// <param name="gameEnd"></param>
    /// <param name="additionalWinners"></param>
    /// <param name="preWinnerReason">
    /// <paramref name="additionalWinners"/> に与える勝利の理由。
    /// 勝者を先に決めてしまう終了では判定イベントを通らないため、ここで渡します。
    /// </param>
    /// <param name="transitionDelay">ゲーム終了の画面遷移を遅らせる秒数。</param>
    void RequestGameEnd(GameEnd gameEnd, BitMask<Virial.Game.Player> additionalWinners, Virial.Text.CommunicableTextTag? preWinnerReason = null, float transitionDelay = 0f);
    
    internal void SetGameMode(IGameModeModule gameModeModule);

    internal float CurrentRawTime { get; }

    /// <summary>
    /// 現在の時間を取得します。
    /// </summary>
    Virial.Utilities.TimeMoment CurrentTime { get; }

    /// <summary>
    /// 表示範囲の現在の倍率を取得します。
    /// </summary>
    float ScreenRate { get; }

    /// <summary>
    /// 表示範囲の現在の目標倍率を取得します。
    /// </summary>
    float ScreenGoalRate { get; }
}
