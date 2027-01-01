using Nebula.Modules.Cosmetics;
using Nebula.Modules.Logging;
using Nebula.Patches;
using Nebula.Roles.Assignment;
using Nebula.Roles.Complex;
using Virial.Assignable;
using Virial.Game;

namespace Nebula.Modules;

internal record AvoidedAssignment(byte PlayerId, string ColoredName, DefinedRole Role, int[] Arguments, (DefinedModifier modifier, int[] arguments)[] Modifiers);

internal record AvoidedFuture(string AvoiderName, AvoidedAssignment[] Assignments);

[NebulaRPCHolder]
internal static class FutureAvoidance
{
    public class RerollSection : IDisposable
    {
        public RerollSection() => currentSection ??= this;

        public void Dispose()
        {
            if (currentSection == this) currentSection = null;
        }
    }

    static private RerollSection? currentSection = null;
    static public bool IsRerolling => currentSection != null;

    private const int MaxHistory = 20;

    static private readonly List<AvoidedFuture> history = [];
    static public IReadOnlyList<AvoidedFuture> History => history;
    static public int IndexOf(AvoidedFuture future) => history.IndexOf(future);

    static public void Reset() => history.Clear();

    static public void Request()
    {
        if (GeneralConfigurations.CurrentGameMode != GameModes.Standard)
        {
            DebugScreen.Push(Language.Translate("ui.futureAvoidance.unavailable"), 3f);
            return;
        }
        RpcRequest.Invoke(PlayerControl.LocalPlayer.PlayerId);
    }

    static private readonly RemoteProcess<byte> RpcRequest = new("RequestAvoidFuture", (playerId, _) =>
    {
        if (!AmongUsClient.Instance.AmHost || !LobbyBehaviour.Instance) return;
        if (GeneralConfigurations.CurrentGameMode != GameModes.Standard) return;

        RoleTable? table = null;
        try
        {
            InitializeRolePatch.DecideImpostors(out var impostors, out var others);
            using (new RerollSection()) table = new StandardRoleAllocator().Calculate(impostors, others);
        }
        catch (Exception e)
        {
            //人数が足りず、配役を組めない場合
            NebulaLogger.Instance.Message("Failed to calculate the assignment in the lobby.\n" + e.ToString());
        }

        RpcAvoid.Invoke((playerId,
            table?.roles.Select(r => (r.playerId, r.role, r.arguments)).ToArray() ?? [],
            table?.modifiers.Select(m => (m.playerId, m.modifier, m.arguments)).ToArray() ?? []));
    });

    static private readonly RemoteProcess<(byte avoider, (byte playerId, DefinedRole role, int[] arguments)[] roles, (byte playerId, DefinedModifier modifier, int[] arguments)[] modifiers)> RpcAvoid = new("AvoidFuture", (message, _) =>
    {
        if (!LobbyBehaviour.Instance) return;

        bool amAvoider = message.avoider == PlayerControl.LocalPlayer.PlayerId;
        if (message.roles.Length == 0)
        {
            if (amAvoider) DebugScreen.Push(Language.Translate("ui.futureAvoidance.undecided"), 3f);
            return;
        }

        string avoiderName = GetColoredName(message.avoider);
        AvoidedFuture future = new(avoiderName, message.roles.Where(r => r.role != null)
            .OrderBy(r => r.role.Category switch { RoleCategory.ImpostorRole => 0, RoleCategory.NeutralRole => 1, _ => 2 })
            .Select(r => new AvoidedAssignment(r.playerId, GetColoredName(r.playerId), r.role, r.arguments,
                [.. message.modifiers.Where(m => m.playerId == r.playerId && m.modifier != null).Select(m => (m.modifier, m.arguments)),
                .. r.role is Secret secret ? secret.GetHiddenModifiers(r.arguments).Modifiers : []]))
            .ToArray());
        var lastFuture = history.LastOrDefault();
        history.Add(future);
        if (history.Count > MaxHistory) history.RemoveAt(0);

        if (amAvoider)
        {
            FutureAvoidanceViewer.Close();
            FutureAvoidanceConsole.PlayAvoidance(() => FutureAvoidanceViewer.Open(future));
        }
        else
        {
            FutureAvoidanceConsole.PlaySteam();
            AmongUsUtil.AddLobbyNotification(Language.Translate("ui.futureAvoidance.notification").Replace("%PLAYER%", avoiderName), null, playSound: false);
            FutureAvoidanceViewer.OnAvoided(future, lastFuture);
        }
    });

    static private string GetColoredName(byte playerId)
    {
        var player = Helpers.GetPlayer(playerId);
        if (!player.AsBoolFast()) return "???";
        return player!.Data.PlayerName.Color(VColor.Lerp(DynamicPalette.PlayerColors[playerId], VColor.White, 0.3f).ToUnityColor());
    }
}
