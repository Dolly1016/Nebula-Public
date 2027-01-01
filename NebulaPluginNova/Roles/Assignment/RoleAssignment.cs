using Hazel;
using Nebula.Roles.Crewmate;
using Nebula.Roles.Neutral;
using Virial;
using Virial.Assignable;
using Virial.Events.Role;
using Virial.Game;
using static Rewired.Glyphs.UnityUI.UnityUITextMeshProGlyphHelper.Tag;

namespace Nebula.Roles.Assignment;

internal class RoleTable : IRoleTable
{
    public List<(DefinedRole role, int[] arguments, byte playerId)> roles = new();
    public List<(DefinedModifier modifier, int[] arguments, byte playerId)> modifiers = new();

    public void EditRole(byte player, Func<(DefinedRole role,int[] argument), (DefinedRole role, int[]? argument)> editor)
    {
        int index = roles.FindIndex(entry => entry.playerId == player);
        if(index != -1)
        {
            var current = roles[index];
            var next = editor.Invoke((current.role, current.arguments));
            roles[index] = (next.role, next.argument ?? [], player);
        }
        
    }
    public void SetRole(byte player, DefinedRole role, int[]? arguments = null)
    {
        roles.Add(new(role, arguments ?? Array.Empty<int>(), player));
    }

    public void SetModifier(byte player, DefinedModifier role, int[]? arguments = null)
    {
        modifiers.Add(new(role, arguments ?? Array.Empty<int>(), player));
    }

    public void Determine()
    {
        List<NebulaRPCInvoker> allInvokers = new();
        foreach (var role in roles) allInvokers.Add(PlayerModInfo.RpcSetAssignable.GetInvoker((role.playerId, role.role.Id, role.arguments, RoleType.Role, Virial.Assignable.RoleAssignType.Standard)));
        foreach (var modifier in modifiers) allInvokers.Add(PlayerModInfo.RpcSetAssignable.GetInvoker((modifier.playerId, modifier.modifier.Id, modifier.arguments, RoleType.Modifier, Virial.Assignable.RoleAssignType.Standard)));

        allInvokers.Add(NebulaGameManager.RpcStartGame.GetInvoker(true));

        CombinedRemoteProcess.CombinedRPC.Invoke(false, allInvokers.ToArray());
    }

    public IEnumerable<(byte playerId, DefinedRole role)> GetPlayers(RoleCategory category)
    {
        foreach (var tuple in roles) if ((tuple.role.Category & category) != 0) yield return (tuple.playerId, tuple.role);
    }

    public IEnumerable<byte> GetPlayers(DefinedRole role)
    {
        foreach (var tuple in roles) if (tuple.role == role) yield return tuple.playerId;
    }

    public IEnumerable<(byte playerId, DefinedRole role)> GetAllPlayers()
    {
        foreach (var tuple in roles) yield return (tuple.playerId, tuple.role);
    }
}

public class FreePlayRoleAllocator : IRoleAllocator
{
    public void Assign(List<byte> impostors, List<byte> others)
    {
        RoleTable table = new();

        foreach(var p in impostors.Concat(others))
        {
            table.SetRole(p, Crewmate.Crewmate.MyRole);
        }

        GameOperatorManager.Instance?.Run(new PreFixAssignmentEvent(table));

        table.Determine();
    }
}

public class StandardRoleAllocator : IRoleAllocator
{
    private record RoleChance(DefinedRole role, AllocationParameters? param = null) {
        public int count = (param ?? role.AllocationParameters)?.RoleCountSum ?? 0; 
        public int left = (param ?? role.AllocationParameters)?.RoleCountSum ?? 0; 
        public int cost = 1;
        public int mainPlayers = 1 + ((param ?? role.AllocationParameters)?.TeamAssignment.Length ?? 0);
        public int otherPlayers = (param ?? role.AllocationParameters)?.OthersAssignment.Length ?? 0;
        public AllocationParameters? Param => param ?? role.AllocationParameters;
    }

    private List<ICategorizedRoleAllocator<DefinedGhostRole>> ghostRolePool;

    public StandardRoleAllocator()
    {
        ghostRolePool = new(Roles.AllGhostRoles.Select(r => r.GenerateRoleAllocator()));
    }

    private void CategoryAssign(RoleTable table, int left,List<byte> main, List<byte> others, List<RoleChance> rolePool, List<RoleChance>[] allRolePool, Action<DefinedRole, byte>? onSelected = null)
    {
        if (left < 0) left = 15;

        void OnSelected(RoleChance selected)
        {
            if (onSelected != null)
            {
                onSelected.Invoke(selected.role, main[0]);
                main.RemoveAt(0);
            }
            else
            {
                var player = main[0];
                table.SetRole(main[0], selected.role, selected.role.DefaultAssignableArguments);
                main.RemoveAt(0);

                selected.Param?.TeamAssignment?.Do(assignment =>
                {
                    var param = assignment.Assigner.Invoke(selected.role, player);
                    table.SetRole(main[0], param.role, param.argument);
                    main.RemoveAt(0);
                });

                selected.Param?.OthersAssignment?.Do(assignment =>
                {
                    var param = assignment.Assigner.Invoke(selected.role, player);
                    table.SetRole(others[0], param.role, param.argument);
                    others.RemoveAt(0);
                });
            }

            left -= selected.cost;

            //割り当て済み役職を排除
            selected.left--;
            if (selected.left == 0) rolePool.Remove(selected);
        }

        bool left100Roles = true;
        while (main.Count > 0 && left > 0 && rolePool.Count > 0)
        {
            //枠か人数が足りず割り当てられない役職を弾く
            rolePool.RemoveAll(c =>
            {
                if (c.cost > left) return true;
                if (main == others)
                    return c.mainPlayers + c.otherPlayers > main.Count;
                else
                    return c.mainPlayers > main.Count || c.otherPlayers > others.Count;
            });

            //100%割り当て役職が残っている場合
            if (left100Roles)
            {
                var roles100 = rolePool.Where(r => r.Param!.GetRoleChance(r.count - r.left + 1) == 100f).ToArray();
                if (roles100.Length > 0)
                {
                    //役職を選択する
                    OnSelected(roles100[AssignmentRandom.Instance.Next(roles100.Length)]);
                    continue;
                }
                else
                {
                    left100Roles = false;
                }
            }

            //100%役職がもう残っていない場合
            var sum = rolePool.Sum(r => r.Param!.GetRoleChance(r.count - r.left + 1));
            var random = AssignmentRandom.Instance.NextSingle() * sum;
            foreach(var r in rolePool)
            {
                random -= r.Param!.GetRoleChance(r.count - r.left + 1);
                if(random < 0f)
                {
                    //役職を選択する
                    OnSelected(r);
                    break;
                }
            }
        }
    }

    void CreateRolePool(GameParameters gameParameter, out List<RoleChance> impostorRoles, out List<RoleChance> crewmateRoles, out List<RoleChance> neutralRoles, out List<RoleChance>[] customChances, out List<RoleChance>[] allRoles)
    {
        List<RoleChance> GetRolePool(RoleCategory category) => new(Roles.AllRoles.Where(r => r.Category == category && r.CanSpawnIn(gameParameter) && (r.AllocationParameters?.RoleCountSum ?? 0) > 0).Select(r => new RoleChance(r)));
        customChances = AssignmentType.AllTypes.Select(t => new List<RoleChance>(Roles.AllRoles.Where(r => t.Predicate.Invoke(r.AssignmentStatus, r) && (r.GetCustomAllocationParameters(t)?.RoleCountSum ?? 0) > 0).Select(r => new RoleChance(r, r.GetCustomAllocationParameters(t))))).ToArray();

        crewmateRoles = GetRolePool(RoleCategory.CrewmateRole);
        impostorRoles = GetRolePool(RoleCategory.ImpostorRole);
        neutralRoles = GetRolePool(RoleCategory.NeutralRole);
        allRoles = [crewmateRoles, impostorRoles, neutralRoles, .. customChances];

        //はじめに排他的割り当ての抽選を行う
        foreach (var exclusiveOption in IExclusiveAssignmentRule.AllRules)
        {
            List<DefinedRole> cand = [];
            foreach(var pool in allRoles)
            {
                foreach (var chance in pool)
                {
                    if (exclusiveOption.Contains(chance.role) && !cand.Contains(chance.role)) cand.Add(chance.role);
                }
            }
            if (cand.Count <= 1) continue;

            cand.RemoveAt(AssignmentRandom.Instance.Next(cand.Count));
            foreach (var pool in allRoles) pool.RemoveAll(chance => cand.Contains(chance.role));
        }
    }

    public IRoleDraftAllocator? GetDraftAllocator() => new StandardRoleDraft();
    public void Assign(List<byte> impostors, List<byte> others) => Calculate(impostors, others).Determine();

    internal RoleTable Calculate(List<byte> impostors, List<byte> others)
    {
        RoleTable table = new();

        int players = impostors.Count + others.Count;
        GameParameters gameParameters = new(NebulaAPI.AmongUs.MapId, AmongUsUtil.AdjustedImpostors(players), players);

        //ロールプールを作る
        CreateRolePool(gameParameters, out var impostorRoles, out var crewmateRoles, out var neutralRoles, out var customChances, out var allRoles);

        void AssignCustomAbilities(RoleCategory category)
        {
            foreach (var t in AssignmentType.AllTypes)
            {
                if (!t.IsActive) continue;
                if (t.Category == category)
                {
                    var targetRole = t.RelatedRole;
                    var players = table.roles.Where(r => r.role == targetRole).Select(r => r.playerId).ToList();

                    CategoryAssign(table, players.Count, players, players, customChances[t.Id], allRoles, (role, player) => table.EditRole(player, last => (last.role, t.EditArguments(last.argument, role))));
                }
            }
        }

        CategoryAssign(table, GeneralConfigurations.AssignmentImpostorOption, impostors, others, impostorRoles, allRoles);
        AssignCustomAbilities(RoleCategory.ImpostorRole);
        CategoryAssign(table, GeneralConfigurations.AssignmentNeutralOption, others, others, neutralRoles, allRoles);
        AssignCustomAbilities(RoleCategory.NeutralRole);

        CategoryAssign(table, GeneralConfigurations.AssignmentCrewmateOption, others, others, crewmateRoles, allRoles);
        AssignCustomAbilities(RoleCategory.CrewmateRole);

        foreach (var p in impostors) table.SetRole(p, Impostor.Impostor.MyRole);
        foreach (var p in others) table.SetRole(p, Crewmate.Crewmate.MyRole);


        foreach (var m in Roles.AllAllocatableModifiers().OrderBy(im => im.AssignPriority)) m.TryAssign(table);

        GameOperatorManager.Instance?.Run(new PreFixAssignmentEvent(table));

        return table;
    }

    public DefinedGhostRole? AssignToGhost(GamePlayer player)
    {
        var category = player.Role.Role.Category;
        var pool = ghostRolePool.Where(g => (g.MyRole.Category & category) != 0 && player.Role.Role.CanLoad(g.MyRole)).ToArray();

        //まずは100%割り当て役職を抽出
        var cand = pool.Where(g => g.GetChance(category) == 100).ToArray();
        //100%割り当て役職がいなければ
        if (cand.Length == 0)
        {
            //Normal
            if(GeneralConfigurations.GhostAssignmentOption.GetValue() == 0) {
                int sum = pool.Sum(g => g.GetChance(category));
                int random = System.Random.Shared.Next(sum);
                foreach(var p in pool)
                {
                    random -= p.GetChance(category);
                    if(random < 0)
                    {
                        p.ConsumeCount(category);
                        return p.MyRole;
                    }
                }

                return null;
            }

            //Thrilling
            var thCand = pool.Where(p => System.Random.Shared.Next(100) < p.GetChance(category)).ToArray();
            if (thCand.Length == 0) return null;
            var selected = thCand.Random();
            selected.ConsumeCount(category);
            return selected.MyRole;
        }

        if (cand.Length > 0)
        {
            var selected = cand.Random();
            selected.ConsumeCount(category);
            return selected.MyRole;
        }

        return null;
    }

}
