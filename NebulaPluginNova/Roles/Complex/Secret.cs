using Hazel;
using Nebula.Modules.GUIWidget;
using Nebula.Roles.Assignment;
using Virial;
using Virial.Assignable;
using Virial.Configuration;
using Virial.Events.Player;
using Virial.Game;

namespace Nebula.Roles.Complex;

public class ShownSecret : DefinedAllocatableModifierTemplate, DefinedAllocatableModifier
{
    private ShownSecret() : base("secret", "SCR", VColor.White.RGBMultiplied(0.82f), [EvilConditionTypeOption, EvilConditionOption, NiceConditionOption], allocateToNeutral: false) { 
    }

    //割り当てる役職が変更されてしまうので、一番最後に割り当てる
    int HasAssignmentRoutine.AssignPriority => 100;

    static internal ValueConfiguration<int> EvilConditionTypeOption = NebulaAPI.Configurations.Configuration("options.role.secret.impostorArousalMethod", ["options.role.secret.impostorArousalMethod.kill", "options.role.secret.impostorArousalMethod.death"], 0);
    static internal IntegerConfiguration EvilConditionOption = NebulaAPI.Configurations.Configuration("options.role.secret.killingForArousal", (1, 10), 2, () => EvilConditionTypeOption.GetValue() == 0);
    static internal IntegerConfiguration NiceConditionOption = NebulaAPI.Configurations.Configuration("options.role.secret.tasksForArousal", (1, 10), 3);

    static public ShownSecret OptionRole = new ShownSecret();


    // このモディファイアは実際に割り当てられることはない
    RuntimeModifier RuntimeAssignableGenerator<RuntimeModifier>.CreateInstance(GamePlayer player, int[] arguments) => throw new NotImplementedException();

    override protected void SetModifier(IRoleTable roleTable, byte playerId)
    {
        var rawTable = roleTable as RoleTable;
        if (rawTable == null) return;
        var tuple = rawTable.roles.Find(r => r.playerId == playerId);
        rawTable.roles.RemoveAll(r => r.playerId == playerId);
        bool IsHidden((DefinedModifier modifier, int[] arguments, byte playerId) m) => m.playerId == playerId && m.modifier.Inheritance.HasFlag(ModifierInheritance.RevealWithRole);
        ModifierListArgument hiddenModifiers = new(rawTable.modifiers.Where(IsHidden).Select(m => (m.modifier, m.arguments)));
        rawTable.modifiers.RemoveAll(IsHidden);
        int[] args = [tuple.role.Id, .. hiddenModifiers.ToArguments(), .. tuple.arguments];
        if (tuple.role.Category == RoleCategory.CrewmateRole) args = args.Prepend(0).ToArray();
        roleTable.SetRole(playerId, tuple.role.Category == RoleCategory.ImpostorRole ? Secret.MyEvilRole : Secret.MyNiceRole, args);
    }
}

public class Secret : DefinedRoleTemplate, DefinedRole
{
    static public Secret MyNiceRole = new(false);
    static public Secret MyEvilRole = new(true);

    public bool IsEvil { get; private set; }
    string DefinedAssignable.InternalName => IsEvil ? "evilSecret" : "niceSecret";
    string DefinedAssignable.DisplayName => "???";

    Image? DefinedAssignable.IconImage => ShownSecret.OptionRole.GetRoleIcon();
    RuntimeRole RuntimeAssignableGenerator<RuntimeRole>.CreateInstance(GamePlayer player, int[] arguments) => IsEvil ? new EvilInstance(player,arguments) : new NiceInstance(player,arguments);
    bool DefinedAssignable.ShowOnHelpScreen => false;
    bool DefinedAssignable.ShowOnFreeplayScreen => false;
    bool IGuessed.CanBeGuessDefault => false;
    bool AssignableFilterHolder.CanLoadDefault(Virial.Assignable.DefinedAssignable assignable) => false;

    public Secret(bool isEvil) : base("secretInGame", 
        isEvil ? VColor.ImpostorColor : VColor.CrewmateColor, 
        isEvil ? RoleCategory.ImpostorRole : RoleCategory.CrewmateRole,
        isEvil ? Impostor.Impostor.MyTeam : Crewmate.Crewmate.MyTeam, withAssignmentOption: false, withOptionHolder: false)
    {
        IsEvil = isEvil;
        ConfigurationHolder?.ScheduleAddRelated(() => [isEvil ? MyNiceRole.ConfigurationHolder! : MyEvilRole.ConfigurationHolder!]);
    }


    //Niceはタスクの引数を先頭に含む
    private int GetSavedRoleIndex(int[] arguments) => IsEvil ? 0 : 1 + arguments.Get(0, 0) * 2;

    (string displayName, (DefinedAssignable assignable, AssignmentType? type) icon) DefinedRole.GetExpectedDisplay(int[] arguments, bool masked)
    {
        var name = (this as DefinedRole).DisplayColoredName;
        int index = GetSavedRoleIndex(arguments);
        var role = Roles.GetRole(arguments.Get(index, -1));
        if (role != null)
        {
            ModifierListArgument.Parse(arguments, index + 1, out int roleArgIndex);
            var display = role.GetExpectedDisplay(arguments[roleArgIndex..], masked);
            name += $" ({LinkedTextHelper.ToRoleLink(display.icon.assignable, display.displayName)})".Color(VColor.Gray);
        }
        return (name, (this, null));
    }

    internal ModifierListArgument GetHiddenModifiers(int[] arguments) => ModifierListArgument.Parse(arguments, GetSavedRoleIndex(arguments) + 1, out _);

    //クルーメイトの場合はLocalで呼び出すこと(タスク置き換えの都合上)
    private static void ScheduleSendArousalRpc(GamePlayer player, int[] savedArgs,List<NetworkedPlayerInfo.TaskInfo>? tasks = null)
    {
        NebulaManager.Instance.ScheduleDelayAction(() =>
        {
            using (RPCRouter.CreateSection("ArousalSecretRole"))
            {
                var hiddenModifiers = ModifierListArgument.Parse(savedArgs, 1, out int roleArgIndex);
                player.SetRole(Roles.AllRoles.First(r => r.Id == savedArgs[0]), savedArgs[roleArgIndex..]);
                hiddenModifiers.ApplyTo(player);

                if (tasks != null)
                {
                    new NebulaRPCInvoker(() =>
                    {
                        var result = GameOperatorManager.Instance!.Run(new PlayerTasksTrySetLocalEvent(player, tasks.ToArray()));
                        player.Tasks.Unbox().ResetTasksLocal(result.VanillaTasks.ToList());
                        player.Tasks.Unbox().GainExtraTasks(result.Tasks.Count, false, result.ExtraQuota, false);
                    }).InvokeSingle();
                    player.Tasks.Unbox().RpcSync();
                }
            }
        });

        new StaticAchievementToken("secret.common1");
    }

    private static void SetUpChallengeAchievement(GamePlayer player)
    {
        new AchievementToken<int>("secret.another1", 0, (_, _) => (NebulaGameManager.Instance?.EndState?.Winners.Test(player) ?? false) && player.Role.Role != MyNiceRole && player.Role.Role != MyEvilRole);
        new AchievementToken<int>("secret.another2", 0, (_, _) => (NebulaGameManager.Instance?.EndState?.Winners.Test(player) ?? false) && (player.Role.Role == MyNiceRole || player.Role.Role == MyEvilRole));

        new AchievementToken<int>("secret.challenge", 0, (_, achievement) =>
        {
            return NebulaGameManager.Instance!.AllAchievementTokens.Any(r =>
            r.Achievement is AbstractAchievement a && a.AchievementType().Contains(AchievementType.Challenge) && !a.RelatedRole.IsEmpty() && a.Id != "secret.challenge" && r.UniteTo(false) != AbstractAchievement.ClearDisplayState.None);
        });
    }
    public class NiceInstance : RuntimeAssignableTemplate, RuntimeRole
    {
        DefinedRole RuntimeRole.Role => MyNiceRole;
        DefinedRole RuntimeRole.ExternalRecognitionRole => savedRole;
        IEnumerable<DefinedAssignable> RuntimeAssignable.AssignableOnHelp => [ShownSecret.OptionRole];
        bool RuntimeRole.CheckGuessAbility(DefinedRole abilityRole) => abilityRole == savedRole;

        public NiceInstance(GamePlayer player, int[] savedArgs) : base(player)
        {
            //Niceはタスクの引数を先頭に含む
            int taskNum = savedArgs[0];

            savedTasks = Helpers.Sequential(taskNum).Select(index => new NetworkedPlayerInfo.TaskInfo((byte)savedArgs[1 + index * 2], (uint)savedArgs[1 + index * 2 + 1])).ToList();

            this.savedRawArgs = savedArgs;
            this.savedRoleArgs = savedArgs.Skip(1 + savedArgs[0] * 2).ToArray();
            this.savedRole = Roles.AllRoles.First(r => r.Id == savedRoleArgs[0]);
        }

        int[]? RuntimeAssignable.RoleArguments => savedRawArgs;
        
        List<NetworkedPlayerInfo.TaskInfo> savedTasks = new();
        int[] savedRawArgs;
        int[] savedRoleArgs;
        DefinedRole savedRole;

        [OnlyMyPlayer]
        void OnSetTaskLocal(PlayerTasksTrySetLocalEvent ev)
        {
            int taskCount = ShownSecret.NiceConditionOption;
            while(ev.Tasks.Count > taskCount)
            {
                var index = System.Random.Shared.Next(taskCount);
                var task = ev.Tasks[index];
                ev.Tasks.RemoveAt(index);
                savedTasks.Add(task.MyTask);
                ev.AddExtraQuota(1);
            }

            savedRawArgs = [savedTasks.Count, ..savedTasks.SelectMany(task => (int[])[(int)task.TypeId, (int)task.Id]), .. savedRoleArgs];

            MyPlayer.Tasks.Unbox().ReplaceTasks(taskCount, -savedTasks.Count);
        }

        [OnlyMyPlayer]
        public void OnTaskCompleteLocal(PlayerTaskCompleteLocalEvent ev)
        {
            if (MyPlayer.Tasks.IsCompletedCurrentTasks) ScheduleSendArousalRpc(MyPlayer.Unbox(), savedRoleArgs, savedTasks);
        }

        string? RuntimeAssignable.OverrideRoleName(string lastRoleName, bool isShort, bool canSeeAllInfo)
        {
            string str = (isShort ? "?" : "???").Color(Palette.CrewmateBlue);
            if(canSeeAllInfo) str += $" ({savedRole.DisplayColoredShort})".Color(VColor.Gray);
            return str;
        }


        void RuntimeAssignable.OnActivated()
        {
            if (AmOwner) SetUpChallengeAchievement(MyPlayer);
        }
    }

    public class EvilInstance : RuntimeAssignableTemplate, RuntimeRole
    {
        DefinedRole RuntimeRole.Role => MyEvilRole;
        DefinedRole RuntimeRole.ExternalRecognitionRole => savedRole;
        IEnumerable<DefinedAssignable> RuntimeAssignable.AssignableOnHelp => [ShownSecret.OptionRole];
        bool RuntimeRole.CheckGuessAbility(DefinedRole abilityRole) => abilityRole == savedRole;
        public EvilInstance(GamePlayer player, int[] savedArgs) : base(player)
        {
            this.savedArgs = savedArgs;
            this.savedRole = Roles.AllRoles.First(r => r.Id == savedArgs[0]);
        }

        bool RuntimeRole.HasVanillaKillButton => ShownSecret.EvilConditionTypeOption.GetValue() == 0;
        int[]? RuntimeAssignable.RoleArguments => savedArgs;

        int[] savedArgs;
        DefinedRole savedRole;
        int leftKill = ShownSecret.EvilConditionOption;

        [OnlyMyPlayer]
        void OnKillPlayer(PlayerKillPlayerEvent ev)
        {
            leftKill--;
            if (leftKill <= 0 && AmOwner) ScheduleSendArousalRpc(MyPlayer, savedArgs);
        }
        string? RuntimeAssignable.OverrideRoleName(string lastRoleName, bool isShort, bool canSeeAllInfo)
        {
            string str = (isShort ? "?" : "???").Color(Palette.ImpostorRed);
            if (canSeeAllInfo) str += $" ({savedRole.DisplayShort.Color(savedRole.Color)})".Color(VColor.Gray);
            return str;
        }

        void RuntimeAssignable.OnActivated()
        {
            if (AmOwner) SetUpChallengeAchievement(MyPlayer);
        }

        void OnPlayerDead(PlayerDieOrDisconnectEvent ev)
        {
            //Covertモードはホストが割り当てを管理する
            if (AmongUsClient.Instance.AmHost && ShownSecret.EvilConditionTypeOption.GetValue() == 1)
            {
                //死者、非インポスター、シークレットしかいないとき
                //if (NebulaGameManager.Instance?.AllPlayerInfo.All(p => p.IsDead || p.Role.Role.Category != RoleCategory.ImpostorRole || p.Role.Role == MyEvilRole) ?? false)
                
                //死んだプレイヤーがインポスターのとき
                if(ev.Player.IsImpostor)
                {
                    var selected = NebulaGameManager.Instance?.AllPlayerInfo.Where(p => p.Role.Role == MyEvilRole).ToArray().Random();
                    if(selected != null && selected.Role is EvilInstance ei) ScheduleSendArousalRpc(selected, ei.savedArgs);
                }
            }
        }

    }
}