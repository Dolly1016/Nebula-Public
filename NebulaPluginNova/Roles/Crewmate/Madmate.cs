using Epic.OnlineServices;
using Nebula.Game.Statistics;
using Nebula.Modules.GUIWidget;
using Nebula.Roles.Neutral;
using UnityEngine;
using Virial;
using Virial.Assignable;
using Virial.Configuration;
using Virial.Events.Game;
using Virial.Events.Game.Meeting;
using Virial.Events.Player;
using Virial.Game;
using Virial.Helpers;
using Virial.Media;
using Virial.Runtime;
using Virial.Text;

namespace Nebula.Roles.Crewmate;

[NebulaPreprocess(PreprocessPhase.BuildAssignmentTypes)]
internal static class MadmateAssignmentSetUp
{
    static public AssignmentType MaddenType = null!;
    public static void Preprocess(NebulaPreprocessor preprocessor)
    {
        MaddenType = preprocessor.RegisterAssignmentType(() => Madmate.MyRole, (lastArgs, role) => Madmate.GenerateArgument(role), "madden", VColor.ImpostorColor, (status, role) => status.HasFlag(AbilityAssignmentStatus.CanLoadToMadmate), () => (Madmate.MyRole as ISpawnable).CanSpawnInCurrentGame && Madmate.MaddenRoleOption);
    }
}

public class Madmate : DefinedRoleTemplate, HasCitation, DefinedRole, IAssignableDocument
{
    private Madmate() : base("madmate", VColor.ImpostorColor, RoleCategory.CrewmateRole, Crewmate.MyTeam, 
        [CanFixLightOption, CanFixCommsOption, CanSuicideOption, SuicideCoolDownOption, HasImpostorVisionOption, CanUseVentsOption, CanMoveInVentsOption, MaddenRoleOption, 
        new GroupConfiguration("options.role.madmate.group.embroil", [EmbroilVotersOnExileOption, LimitEmbroiledPlayersToVotersOption, EmbroilDelayOption], GroupConfigurationColor.ImpostorRed), 
        new GroupConfiguration("options.role.madmate.group.identification", [CanIdentifyImpostorsOptionEditor], GroupConfigurationColor.ImpostorRed)
        ]) 
    {
        ConfigurationHolder!.Illustration = new NebulaSpriteLoader("Assets/NebulaAssets/Sprites/Configurations/Madmate.png");
    }
    Citation? HasCitation.Citation => Citations.TheOtherRolesGM;

    RuntimeRole RuntimeAssignableGenerator<RuntimeRole>.CreateInstance(GamePlayer player, int[] arguments) => new Instance(player, Roles.GetRole(arguments.Get(0, -1)), arguments.Skip(1).ToArray());

    static private readonly BoolConfiguration EmbroilVotersOnExileOption = NebulaAPI.Configurations.Configuration("options.role.madmate.embroilPlayersOnExile", false);
    static private readonly BoolConfiguration LimitEmbroiledPlayersToVotersOption = NebulaAPI.Configurations.Configuration("options.role.madmate.limitEmbroiledPlayersToVoters", true, ()=>EmbroilVotersOnExileOption);
    static private readonly FloatConfiguration EmbroilDelayOption = NebulaAPI.Configurations.Configuration("options.role.madmate.embroilDelay", (0f, 5f, 1f), 0f,FloatConfigurationDecorator.TaskPhase, () => EmbroilVotersOnExileOption);

    static private readonly BoolConfiguration CanSuicideOption = NebulaAPI.Configurations.Configuration("options.role.madmate.canSuicide", false);
    static private readonly IRelativeCooldownConfiguration SuicideCoolDownOption = NebulaAPI.Configurations.KillConfiguration("options.role.madmate.suicideCooldown", CoolDownType.Relative, (0f, 60f, 2.5f), 30f, (-40f, 40f, 2.5f), 0f, (0.125f, 2f, 0.125f), 1f, () => CanSuicideOption);
    static private readonly BoolConfiguration CanFixLightOption = NebulaAPI.Configurations.Configuration("options.role.madmate.canFixLight", false);
    static private readonly BoolConfiguration CanFixCommsOption = NebulaAPI.Configurations.Configuration("options.role.madmate.canFixComms", false);
    static private readonly BoolConfiguration HasImpostorVisionOption = NebulaAPI.Configurations.Configuration("options.role.madmate.hasImpostorVision", false);
    static private readonly BoolConfiguration CanUseVentsOption = NebulaAPI.Configurations.Configuration("options.role.madmate.canUseVents", false);
    static private readonly BoolConfiguration CanMoveInVentsOption = NebulaAPI.Configurations.Configuration("options.role.madmate.canMoveInVents", false);
    static private readonly IntegerConfiguration CanIdentifyImpostorsOption = NebulaAPI.Configurations.Configuration("options.role.madmate.canIdentifyImpostors", (0, 3), 0);
    static private readonly IOrderedSharableVariable<int>[] NumOfTasksToIdentifyImpostorsOptions = [
        NebulaAPI.Configurations.SharableVariable("numOfTasksToIdentifyImpostors0",(0,10),2),
        NebulaAPI.Configurations.SharableVariable("numOfTasksToIdentifyImpostors1",(0,10),4),
        NebulaAPI.Configurations.SharableVariable("numOfTasksToIdentifyImpostors2",(0,10),6)
        ];
    static private IConfiguration CanIdentifyImpostorsOptionEditor = NebulaAPI.Configurations.Configuration(
        () => CanIdentifyImpostorsOption.GetDisplayText() + (
            " (" +
            NumOfTasksToIdentifyImpostorsOptions
                .Take(CanIdentifyImpostorsOption)
                .Join(option => option.Value.ToString(), ", ")
            + ")").Color(VColor.Gray),
        () =>
        {
            List<GUIWidget> widgets = new([CanIdentifyImpostorsOption.GetEditor().Invoke()]);

            if (CanIdentifyImpostorsOption.GetValue() > 0)
            {
                int length = CanIdentifyImpostorsOption.GetValue();
                
                for (int i = 0; i < length; i++)
                {
                    var option = NumOfTasksToIdentifyImpostorsOptions[i];

                    widgets.Add(new HorizontalWidgetsHolder(GUIAlignment.Left,
                        GUI.API.LocalizedText(GUIAlignment.Left, GUI.API.GetAttribute(AttributeAsset.OptionsTitle), "options.role.madmate.requiredTasksForIdentifying" + i),
                        GUI.API.RawText(GUIAlignment.Left, GUI.API.GetAttribute(AttributeAsset.OptionsFlexible), ":"),
                        GUI.API.RawText(GUIAlignment.Center, GUI.API.GetAttribute(Virial.Text.AttributeAsset.OptionsValueShorter), option.CurrentValue.ToString()),
                        GUI.API.SpinButton(GUIAlignment.Center, v => { option.ChangeValue(v, true); NebulaAPI.Configurations.RequireUpdateSettingScreen(); })
                        ));
                }
            }
            return new VerticalWidgetsHolder(Virial.Media.GUIAlignment.Left, widgets);
        }
        );
    static public BoolConfiguration MaddenRoleOption = NebulaAPI.Configurations.Configuration("options.role.madmate.maddenRole", false);

    bool DefinedRole.IsMadmate => true;
    static public readonly Madmate MyRole = new();
    static public int[] GenerateArgument(DefinedRole? madden) => [madden?.Id ?? -1, ..(madden?.DefaultAssignableArguments ?? [])];
    static private readonly GameStatsEntry StatsFound = NebulaAPI.CreateStatsEntry("stats.madmate.foundImpostors", GameStatsCategory.Roles, MyRole);
    static private readonly GameStatsEntry StatsEmbroil = NebulaAPI.CreateStatsEntry("stats.madmate.embroil", GameStatsCategory.Roles, MyRole);
    IEnumerable<DefinedRole> DefinedRole.GetGuessableAbilityRoles() => ((this as DefinedRole).CanSpawnInCurrentGame && !MaddenRoleOption) ? [this] : [];

    (string displayName, (DefinedAssignable assignable, AssignmentType? type) icon) DefinedRole.GetExpectedDisplay(int[] arguments, bool masked)
    {
        var role = Roles.GetRole(arguments.Get(0, -1));
        if (role == null) return ((this as DefinedRole).DisplayColoredName, (this, null));
        return ((Language.Translate("role.madmate.prefix") + role.GetExpectedDisplay(arguments.Skip(1).ToArray(), masked).displayName.Uncolor()).Color(RoleColor), (role, MadmateAssignmentSetUp.MaddenType));
    }

    bool IAssignableDocument.HasTips => EmbroilVotersOnExileOption;
    bool IAssignableDocument.HasAbility => CanSuicideOption;
    bool IAssignableDocument.HasWinCondition => true;
    IEnumerable<AssignableDocumentImage> IAssignableDocument.GetDocumentImages()
    {
        yield return new(Instance.SuicideButtonImage, "role.madmate.ability.suicide");
    }

    IEnumerable<AssignableDocumentReplacement> IAssignableDocument.GetDocumentReplacements()
    {
        yield return IAssignableDocument.GetDeathCause("%STATE_EMBROILED%", PlayerState.Embroiled);
    }

    public class Instance : RuntimeAssignableTemplate, RuntimeRole
    {
        DefinedRole RuntimeRole.Role => MyRole;

        List<byte> impostors = new();
        int[] evacuatedArguments = [];

        public Instance(GamePlayer player, DefinedRole? maddenRole, int[] maddenRoleArguments) : base(player) {
            this.evacuatedArguments = maddenRoleArguments;
            this.MyMadden = maddenRole;
        }
        IEnumerable<DefinedAssignable> RuntimeAssignable.AssignableOnHelp => MyMadden != null ? [MyRole, MyMadden] : [MyRole];
        public DefinedRole? MyMadden { get; private set; }
        public IPlayerAbility? MaddenAbility { get; private set; } = null;
        int[]? RuntimeAssignable.RoleArguments => ((int[])[MyMadden?.Id ?? -1]).Concat(MaddenAbility?.AbilityArguments ?? []).ToArray();
        IEnumerable<IPlayerAbility?> RuntimeAssignable.MyAbilities => MaddenAbility != null ? [MaddenAbility, .. MaddenAbility.SubAbilities] : [];

        string RuntimeAssignable.DisplayName
        {
            get
            {
                return MaddenAbility != null ? Language.Translate("role.madmate.prefix") + MyMadden!.GetDisplayName(MaddenAbility) : (MyRole as DefinedAssignable).DisplayName;
            }
        }
        string RuntimeAssignable.DisplayColoredName => (this as RuntimeAssignable).DisplayName.Color(MyRole.RoleColor);    
        string RuntimeRole.DisplayShort => MaddenAbility != null ? Language.Translate("role.madmate.prefix") + MyMadden!.GetDisplayShort(MaddenAbility) : (MyRole as DefinedRole).DisplayShort;
        string RuntimeRole.DisplayIntroBlurb =>  MyMadden?.DisplayIntroBlurb ?? (MyRole as DefinedRole).DisplayIntroBlurb;
        string RuntimeRole.DisplayIntroRoleName => (this as RuntimeAssignable).DisplayName;
        bool RuntimeRole.CheckGuessAbility(DefinedRole abilityRole) => abilityRole == MyMadden || abilityRole == MyRole;

        [OnlyMyPlayer]
        void CheckWins(PlayerCheckWinEvent ev)
        {
            if (ev.SetWinIf(ev.GameEnd == NebulaGameEnd.ImpostorWin)) ev.Recorder.AddReason(ev.Player.PlayerId, MadmateDetails.Win);
        }

        [OnlyMyPlayer]
        void BlockWins(PlayerBlockWinEvent ev) => ev.SetBlockedIf(ev.GameEnd == NebulaGameEnd.CrewmateWin);

        void SetMadmateTask()
        {
            if (AmOwner)
            {
                if (CanIdentifyImpostorsOption > 0)
                {
                    var numOfTasksOptions = NumOfTasksToIdentifyImpostorsOptions.Take(CanIdentifyImpostorsOption);
                    int max = numOfTasksOptions.Max(option => option.Value);

                    using (RPCRouter.CreateSection("MadmateTask"))
                    {
                        MyPlayer.Tasks.Unbox().ReplaceTasksAndRecompute(max, 0, 0);
                        MyPlayer.Tasks.Unbox().BecomeToOutsider();
                    }
                }
            }
        }

        static internal Image SuicideButtonImage = SpriteLoader.FromResource("Nebula.Resources.Buttons.MadmateSuicideButton.png", 115f);
        void RuntimeAssignable.OnActivated()
        {
            SetMadmateTask();
            if(AmOwner) IdentifyImpostors();

            if (AmOwner && CanSuicideOption)
            {
                var suicideButton = NebulaAPI.Modules.AbilityButton(this, MyPlayer, MyMadden == Sheriff.MyRole ? Virial.Compat.VirtualKeyInput.SecondaryAbility : Virial.Compat.VirtualKeyInput.Kill, SuicideCoolDownOption.Cooldown,
                    "madmate.suicide", SuicideButtonImage);
                suicideButton.OnClick = (button) =>
                {
                    MyPlayer.Suicide(PlayerState.Suicide, PlayerState.Suicide, KillParameter.RemoteKill);
                };
                suicideButton.SetLabelType(Virial.Components.ModAbilityButton.LabelType.Impostor);
            }

            if (MyMadden != null) MaddenAbility = MyMadden.GetAbilityOnRole(MyPlayer, AbilityAssignmentStatus.CanLoadToMadmate, evacuatedArguments)?.Register(this);
        }

        public void OnGameStart(GameStartEvent ev)
        {
            SetMadmateTask();
            if (AmOwner) IdentifyImpostors();
        }

        private void IdentifyImpostors()
        {
            //インポスター判別のチャンスだけ繰り返す
            while (CanIdentifyImpostorsOption > impostors.Count && MyPlayer.Tasks.CurrentCompleted >= NumOfTasksToIdentifyImpostorsOptions[impostors.Count].Value)
            {
                var pool = NebulaGameManager.Instance!.AllPlayerInfo.Where(p => p.Role.Role.Category == RoleCategory.ImpostorRole && !impostors.Contains(p.PlayerId)).ToArray();
                //候補が残っていなければ何もしない
                if (pool.Length == 0) return;
                //生存しているインポスターだけに絞っても候補がいるなら、そちらを優先する。
                if (pool.Any(p => !p.IsDead)) pool = pool.Where(p => !p.IsDead).ToArray();

                impostors.Add(pool[System.Random.Shared.Next(pool.Length)].PlayerId);
                StatsFound.Progress();

                if (MyPlayer.Tasks.CurrentCompleted > 0) new StaticAchievementToken("madmate.common2");
            }
        }

        [OnlyMyPlayer]
        public void OnTaskCompleteLocal(PlayerTaskCompleteLocalEvent ev) => IdentifyImpostors();


        [Local]
        void DecorateOtherPlayerName(PlayerDecorateNameEvent ev)
        {
            if (impostors.Contains(ev.Player.PlayerId) && ev.Player.IsImpostor) ev.Color = VColor.ImpostorColor;
            
        }

        [Local, OnlyMyPlayer]
        void OnExiled(PlayerExiledEvent ev)
        {
            if (NebulaGameManager.Instance!.AllPlayerInfo.Any(p => !p.IsDead && p.Role.Role.Category == RoleCategory.ImpostorRole))
                new StaticAchievementToken("madmate.common1");

            if (!EmbroilVotersOnExileOption) return;

            GamePlayer[] voters = MeetingHudExtension.GetLastSwappedVotedFor()
                .Where(entry => entry.voteTo == MyPlayer.PlayerId && entry.voter != MyPlayer.PlayerId)
                .Select(entry => NebulaGameManager.Instance!.GetPlayer(entry.voter)).ToArray()!;

            void Embroil()
            {
                StatsEmbroil.Progress();

                ExtraExileRoleSystem.MarkExtraVictim(MyPlayer.Unbox(), false, true, LimitEmbroiledPlayersToVotersOption ? voters : []);

            }

            if (EmbroilDelayOption == 0)
                Embroil();
            else
            {
                int left = (int)(float)EmbroilDelayOption;
                GameOperatorManager.Instance?.Subscribe<MeetingPreSyncEvent>(ev => {
                    left--;
                    if (left == 0) Embroil();
                }, new FunctionalLifespan(() => left > 0));
            }
        }




        [Local, OnlyMyPlayer]
        void OnMurdered(PlayerMurderedEvent ev)
        {
            if (ev.Murderer?.Role.Role.Category == RoleCategory.ImpostorRole)
            {
                new StaticAchievementToken("madmate.another1");
                if (ev.Murderer != null && impostors.Contains(ev.Murderer.PlayerId)) new StaticAchievementToken("madmate.another2");
                if (ev.Murderer != null && !impostors.Contains(ev.Murderer.PlayerId) && impostors.Count > 0) new StaticAchievementToken("madmate.another3");
            }
        }

        [Local]
        void OnGameEnd(GameEndEvent ev)
        {
            if(ev.EndState.EndCondition == NebulaGameEnd.ImpostorWin && NebulaGameManager.Instance!.AllPlayerInfo.All(p=>p.Role.Role.Category != RoleCategory.ImpostorRole || !p.IsDead))
                new StaticAchievementToken("madmate.challenge");
        }

        [Local]
        void OnRoleShift(PlayerRoleSwapEvent ev)
        {
            if(ev.Role.Team == NebulaTeams.ImpostorTeam && impostors.Contains(ev.Source.PlayerId))
            {
                impostors.Remove(ev.Source.PlayerId);
                impostors.Add(ev.Destination.PlayerId);
            }
        }

        RoleTaskType RuntimeRole.TaskType => CanIdentifyImpostorsOption > 0 ? RoleTaskType.RoleTask : RoleTaskType.NoTask;

        bool RuntimeAssignable.CanFixComm => CanFixCommsOption;
        bool RuntimeAssignable.CanFixLight => CanFixLightOption;
        bool RuntimeRole.CanMoveInVent => CanMoveInVentsOption;
        bool RuntimeRole.CanUseVent => CanUseVentsOption;
        bool RuntimeRole.HasImpostorVision => HasImpostorVisionOption;
        bool RuntimeRole.IgnoreBlackout => HasImpostorVisionOption;
    }
}


/// <summary>
/// Madmate の勝敗の理由。
/// </summary>
/// <remarks>
/// 役職クラスは Roles フェーズで読み込まれるため、翻訳タグの登録はこちらへ分けている。
/// </remarks>
[NebulaPreprocess(PreprocessPhase.PostRoles)]
file static class MadmateDetails
{
    static internal CommunicableTextTag Win = null!;

    static void Preprocess(NebulaPreprocessor preprocessor)
    {
        Win = preprocessor.RegisterCommunicableText("end.detail.madmate.win");
    }
}
