using Virial.Events.Player;

namespace Virial.Events.Game.Meeting;

/// <summary>
/// 投票した後で、その票が取り消されて未投票の状態に戻ったときに呼び出されます。
/// 会議全体の投票がやり直しになった場合や、投票先のプレイヤーが切断した場合が該当します。
/// </summary>
/// <remarks>
/// 自身の票についてのみ呼び出されます。票を投じていない場合は呼び出されません。
/// </remarks>
public class PlayerVoteResetLocalEvent : AbstractPlayerEvent
{
    public Virial.Game.Player Voter => Player;

    internal PlayerVoteResetLocalEvent(Virial.Game.Player voter) : base(voter)
    {
    }
}
