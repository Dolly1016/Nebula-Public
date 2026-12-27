using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Virial.Assignable;

[Flags]
public enum RoleAssignType
{
    Standard = 0x00,
    WithoutRecording = 0x01
}

public record AssignmentCandidate(int Id, byte PlayerId, DefinedRole Role);

/// <summary>
/// 役職の割り当てに使用する乱数です。
/// </summary>
public static class AssignmentRandom
{
    /// <summary>
    /// 役職の割り当ての抽選で共有する乱数生成器です。メインスレッドから使用してください。
    /// </summary>
    static public System.Random Instance { get; } = new();
}

/// <summary>
/// 役職の割り当て器です。
/// ゲーム開始時に生成され、ゲーム終了まで同じ割り当て器が使用されます。
/// </summary>
public interface IRoleAllocator
{
    /// <summary>
    /// 役職を割り当てます。誰がインポスターになるべきかのみ決定しています。
    /// </summary>
    /// <param name="impostors"></param>
    /// <param name="others"></param>
    void Assign(List<byte> impostors, List<byte> others);

    IRoleDraftAllocator? GetDraftAllocator() => null;

    /// <summary>
    /// 幽霊役職の割り当てを試行します。
    /// </summary>
    /// <param name="player"></param>
    /// <returns></returns>
    DefinedGhostRole? AssignToGhost(Virial.Game.Player player) => null;
}

/// <summary>
/// ドラフト形式で役職を割り当てます。
/// </summary>
public interface IRoleDraftAllocator
{

}

/// <summary>
/// 役職の割り当てテーブルです。
/// ホストが割り当てを確定すると全プレイヤーに役職が配られ、ゲームが開始します。
/// </summary>
public interface IRoleTable
{
    /// <summary>
    /// 陣営別の割り当てを取得します。
    /// </summary>
    /// <param name="category"></param>
    /// <returns></returns>
    IEnumerable<(byte playerId, DefinedRole role)> GetPlayers(RoleCategory category);

    /// <summary>
    /// 役職ごとに割り当てを取得します。
    /// </summary>
    /// <returns></returns>
    IEnumerable<byte> GetPlayers(DefinedRole role);

    /// <summary>
    /// 全プレイヤーの割り当てを取得します。
    /// </summary>
    /// <returns></returns>
    IEnumerable<(byte playerId, DefinedRole role)> GetAllPlayers();

    /// <summary>
    /// プレイヤーに役職を割り当てます。
    /// </summary>
    /// <param name="player"></param>
    /// <param name="role"></param>
    /// <param name="arguments"></param>

    void SetRole(byte player, DefinedRole role, int[]? arguments = null);

    /// <summary>
    /// プレイヤーにモディファイアを割り当てます。
    /// </summary>
    /// <param name="player"></param>
    /// <param name="role"></param>
    /// <param name="arguments"></param>
    void SetModifier(byte player, DefinedModifier role, int[]? arguments = null);

    /// <summary>
    /// 既存の割り当てを編集します。
    /// </summary>
    /// <param name="player"></param>
    /// <param name="editor"></param>
    void EditRole(byte player, Func<(DefinedRole role, int[] argument), (DefinedRole role, int[]? argument)> editor);

    /// <summary>
    /// 割り当てを確定します。
    /// </summary>
    internal void Determine();
}
