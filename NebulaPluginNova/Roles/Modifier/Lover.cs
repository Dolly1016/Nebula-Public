using Nebula.Game.Statistics;
using Nebula.Roles.Assignment;
using Nebula.Roles.Neutral;
using Nebula.VoiceChat;
using System.Linq;
using Virial;
using Virial.Assignable;
using Virial.Configuration;
using Virial.DI;
using Virial.Events.Game;
using Virial.Events.Player;
using Virial.Game;
using Virial.Text;
using Virial.Utilities;
using Virial.Runtime;

namespace Nebula.Roles.Modifier;


public class Lover : DefinedModifierTemplate, DefinedAllocatableModifier, HasCitation, RoleFilter, IAssignableDocument
{
    internal const ExtraWinCheckPhase ExtraWinPhase = ExtraWinCheckPhase.LoversPhase;

    private Lover() : base("lover", new(255, 0, 184), [NumOfPairsOption, RoleChanceOption, ChanceOfAssigningImpostorsOption, AllowExtraWinOption, AllowExtraWinViaCrewWinOption, BlockRoleWinOption, AvengerModeOption]) {
        NebulaAPI.KnowledgeBase.RegisterExtraWinPhase(this, ExtraWinPhase, true, true);
        Language.Register("role.lover.extraWin.tips", GetExtraWinTips);
        ConfigurationHolder?.ScheduleAddRelated(() => [Neutral.Avenger.MyRole.ConfigurationHolder!]);
        ConfigurationHolder?.SetDisplayState(() => NumOfPairsOption == 0 ? ConfigurationHolderState.Inactivated : RoleChanceOption == 100 ? ConfigurationHolderState.Emphasized : ConfigurationHolderState.Activated);
        ConfigurationHolder!.Illustration = new NebulaSpriteLoader("Assets/NebulaAssets/Sprites/Configurations/Lover.png");
    }
    string ICodeName.CodeName => "LVR";
    Citation? HasCitation.Citation => Citations.TheOtherRoles;

    bool AssignableFilter<DefinedRole>.Test(DefinedRole role) => role.ModifierFilter?.Test(this) ?? false;
    void AssignableFilter<DefinedRole>.ToggleAndShare(DefinedRole role) => role.ModifierFilter?.ToggleAndShare(this);
    void AssignableFilter<DefinedRole>.SetAndShare(Virial.Assignable.DefinedRole role, bool val) => role.ModifierFilter?.SetAndShare(this, val);
    RoleFilter HasRoleFilter.RoleFilter => this;
    bool ISpawnable.IsSpawnable => NumOfPairsOption > 0;

    int HasAssignmentRoutine.AssignPriority => 1;

    static internal IntegerConfiguration NumOfPairsOption = NebulaAPI.Configurations.Configuration("options.role.lover.numOfPairs", (0, 12), 0);
    static internal IntegerConfiguration RoleChanceOption = NebulaAPI.Configurations.Configuration("options.role.lover.roleChance", (10, 100, 10), 100, decorator: num => num + "%",title: new TranslateTextComponent("options.role.chance"));
    static private IntegerConfiguration ChanceOfAssigningImpostorsOption = NebulaAPI.Configurations.Configuration("options.role.lover.chanceOfAssigningImpostors", (0,100,10), 0, decorator: num => num + "%");
    static internal BoolConfiguration AllowExtraWinOption = NebulaAPI.Configurations.Configuration("options.role.lover.allowExtraWin", true);
    static internal BoolConfiguration AllowExtraWinViaCrewWinOption = NebulaAPI.Configurations.Configuration("options.role.lover.allowExtraWinViaCrewmateWin", true, () => AllowExtraWinOption);
    static internal BoolConfiguration BlockRoleWinOption = NebulaAPI.Configurations.Configuration("options.role.lover.blockRoleWin", false);
    static internal BoolConfiguration AvengerModeOption = NebulaAPI.Configurations.Configuration("options.role.lover.avengerMode", false);

    static public Lover MyRole = new Lover();

    static private string GetExtraWinTips()
    {
        if (AllowExtraWinOption)
        {
            string text = Language.Translate("role.lover.extraWin.tips.main");
            if (!AllowExtraWinViaCrewWinOption) text += "<br>" + Language.Translate("role.lover.extraWin.tips.exceptCrewmate");
            return text + "<br>" + Language.Translate("role.lover.extraWin.tips.jester");
        }
        if (AvengerModeOption) return Language.Translate("role.lover.extraWin.tips.avengerOnly");
        return Language.Translate("document.extraWin.none");
    }

    RuntimeModifier RuntimeAssignableGenerator<RuntimeModifier>.CreateInstance(GamePlayer player, int[] arguments) => new Instance(player, arguments.Get(0, 0));

    SpecialAssignment[] DefinedAllocatableModifier.SpecialAssignment => NumOfPairsOption > 0 ? [new(this, NumOfPairsOption, RoleChanceOption.GetValue(), null, null)] : [];

    void HasAssignmentRoutine.TryAssign(Virial.Assignable.IRoleTable roleTable){
        var impostors = roleTable.GetPlayers(RoleCategory.ImpostorRole).Where(p => p.role.CanLoad(this)).OrderBy(_ => AssignmentRandom.Instance.Next()).ToArray();
        var others = roleTable.GetPlayers(RoleCategory.CrewmateRole | RoleCategory.NeutralRole).Where(p => p.role.CanLoad(this)).OrderBy(_ => AssignmentRandom.Instance.Next()).ToArray();
        int impostorsIndex = 0;
        int othersIndex = 0;


        int maxPairs = NumOfPairsOption;
        float chanceImpostor = ChanceOfAssigningImpostorsOption / 100f;
        (byte playerId, DefinedRole role)? first,second;

        int assigned = 0;
        for (int i = 0; i < maxPairs; i++)
        {
            //確率による割り当てスキップ
            float chance = RoleChanceOption / 100f;
            if ((float)AssignmentRandom.Instance.NextDouble() >= chance) continue;

            try
            {
                first = others[othersIndex++];
                second = (impostorsIndex < impostors.Length && (float)AssignmentRandom.Instance.NextDouble() < chanceImpostor) ? impostors[impostorsIndex++] : second = others[othersIndex++];

                roleTable.SetModifier(first.Value.playerId, this, new int[] { assigned });
                roleTable.SetModifier(second.Value.playerId, this, new int[] { assigned });

                assigned++;
            }
            catch
            {
                //範囲外アクセス(これ以上割り当てできない)
                break;
            }
        }
    }

    void IAssignToCategorizedRole.GetAssignProperties(RoleCategory category, out int assign100, out int assignRandom, out int assignChance)
    {
        assign100 = 0;
        assignRandom = 0;
        assignChance = 0;
    }

    static public VColor[] Colors => colors;
    static private VColor[] colors = [ 
        MyRole.RoleColor,
        new(254, 132, 3, 255) ,
        new(3, 254, 131, 255) ,
        new(164, 96, 203, 255) ,
        new(3, 183, 254, 255) ,
        new(8, 255, 10, 255) ,
        new(132, 3, 254, 255),
        new(177, 241, 64, 255),
        new(255, 255, 255, 255),
        new(255, 255, 40, 255),
        new(211, 129, 142, 255),
        new(255, 189, 99, 255)
        ];

    IEnumerable<(string tag, VColor mainColor, VColor? subColor)> DefinedAssignable.IconVariations => colors.Skip(1).Select((color, i) => ("pair" + (i + 1), color, (VColor?)null));
    (string displayName, string? iconVariation) DefinedModifier.GetExpectedDisplay(int[] arguments)
    {
        int id = arguments.Get(0, 0);
        return (((DefinedModifier)this).DisplayName.Color(colors.Get(id, MyRole.RoleColor)), id == 0 ? null : "pair" + id);
    }

    bool IAssignableDocument.HasTips => false;
    bool IAssignableDocument.HasAbility => false;
    bool IAssignableDocument.HasWinCondition => true;

    IEnumerable<AssignableDocumentReplacement> IAssignableDocument.GetDocumentReplacements()
    {
        yield return new("%SUICIDE%", Language.Translate(AvengerModeOption ? "role.lover.doc.avenger" : "role.lover.doc.standard"));
        yield return new("%AVENGER%", (Neutral.Avenger.MyRole as DefinedRole).DisplayColoredName);
        yield return new("%EXTRA%", AllowExtraWinOption ? Language.Translate("role.lover.winCond.additional") : "");
    }

    public class Instance : RuntimeAssignableTemplate, RuntimeModifier
    {
        DefinedModifier RuntimeModifier.Modifier => MyRole;

        public int LoversId => loversId;
        private int loversId; 
        public Instance(GamePlayer player,int loversId) : base(player)
        {
            this.loversId = loversId;

            MyLover = new(() => NebulaGameManager.Instance?.AllPlayerInfo.FirstOrDefault(player => player.PlayerId != MyPlayer.PlayerId && player.Modifiers.Any(m => m is Lover.Instance lover && lover.loversId == loversId))!);
        }

        public bool IsAloneLover => MyLover.Get().IsDead;

        [OnlyMyPlayer]
        void CheckWins(PlayerCheckWinEvent ev)
        {
            if (ev.SetWinIf(ev.GameEnd == NebulaGameEnd.LoversWin && !MyPlayer.IsDead)) ev.Recorder.AddReason(ev.Player.PlayerId, LoverDetails.Win);
        }

        [OnlyMyPlayer]
        void BlockWins(PlayerBlockWinEvent ev)
        {
            if (ev.SetBlockedIf(BlockRoleWinOption && ev.GameEnd != NebulaGameEnd.LoversWin)) ev.Recorder.AddReason(ev.Player.PlayerId, LoverDetails.Blocked);
        }

        void RuntimeAssignable.DecorateNameConstantly(ref string name, bool canSeeAllInfo, bool inEndScene)
        {
            VColor loverColor = colors[canSeeAllInfo ? loversId : 0];
            var myLover = MyLover.Get();
            bool canSee = false;

            if (AmOwner || canSeeAllInfo || (myLover?.AmOwner ?? false))
            {
                canSee = true;
            }else if (myLover?.Role.Role == Avenger.MyRole && !myLover.IsDead && MyPlayer.IsDead)
            {
                int optionValue = Avenger.CanKnowExistanceOfAvengerOption.GetValue();
                if(optionValue == 2 || ((optionValue == 1) && ((myLover!.Role as Avenger.Instance)?.AvengerTarget?.AmOwner ?? false))){
                    canSee = true;
                    loverColor = Avenger.MyRole.Color;
                }
            }

            if (canSee) name += "♥".Color(loverColor);
        }

        [Local]
        void OnGameEnd(GameEndEvent ev)
        {
            if (ev.EndState.EndCondition == NebulaGameEnd.LoversWin)
            {
                if (!MyPlayer.IsDead) new StaticAchievementToken("lover.common1");

                if (MyPlayer.Role.Role.Category != RoleCategory.ImpostorRole && NebulaGameManager.Instance!.AllPlayerInfo.Count(p => !p.IsDead && p.Role.Role.Category == RoleCategory.ImpostorRole) == 2)
                    new StaticAchievementToken("lover.challenge");
            }
        }

        [OnlyMyPlayer, Local]
        void OnDead(PlayerDieEvent ev)
        {
            if (MyPlayer.PlayerState == PlayerState.Suicide)
            {
                new StaticAchievementToken("lover.another1");
                if (MyLover.Get().Role.Role == Neutral.Gambler.MyRole && MyLover.Get().PlayerState == PlayerStates.Lost) NebulaAchievementManager.RpcClearAchievement.Invoke(("combination.2.gambler.lover.another", MyLover.Get()));
            }
        }

        [OnlyMyPlayer, OnlyHost]
        void OnMurdered(PlayerDieOrDisconnectEvent ev)
        {
            var myLover = MyLover.Get();
            if (myLover?.IsDead ?? true) return;

            if (ev is PlayerMurderedEvent pme)
            {
                if (pme.Murderer != MyPlayer && AvengerModeOption)
                    myLover.SetRole(Avenger.MyRole, [pme.Murderer.PlayerId]);
                else
                    myLover.Suicide(PlayerState.Suicide, EventDetail.Kill, KillParameter.NormalKill);
            }
            else if (ev is PlayerDisconnectEvent)
            {
                myLover.Suicide(PlayerState.Suicide, EventDetail.Kill, KillParameter.NormalKill);
            }
            else if (ev is PlayerExiledEvent)
            {
                myLover.VanillaPlayer.ModMarkAsExtraVictim(null, PlayerState.Suicide, PlayerState.Suicide);

                if (Helpers.CurrentMonth == 12) NebulaAchievementManager.RpcClearAchievement.Invoke(("christmas", MyPlayer));
            }
            else /* PlayerExtraExiledEvent */
            { 
                myLover.Suicide(PlayerState.Suicide, EventDetail.Kill, KillParameter.WithAssigningGhostRole);
            }
        }

        /*
        [OnlyMyPlayer, Local]
        void OnExtraExiled(PlayerExtraExiledEvent ev)
        {
            if (!(MyLover?.IsDead ?? false))
            {
                MyLover?.VanillaPlayer.ModMeetingKill(MyLover.VanillaPlayer, PlayerState.Suicide, PlayerState.Suicide, KillParameter.NormalKill);
            }
        }
        */

        void RuntimeAssignable.OnActivated()
        {
            if (AmOwner)
            {
                ModSingleton<RadioManager>.Instance?.Register(RadioKind.Lovers, Language.Translate("voiceChat.info.loversRadio"), p => p == MyLover.Get(), this, MyRole.Color);
            }
        }

        [OnlyMyPlayer]
        void CheckExtraWins(PlayerCheckExtraWinEvent ev)
        {
            if (ev.Phase != ExtraWinPhase) return;
            if (!AllowExtraWinOption && ev.GameEnd != NebulaGameEnd.AvengerWin) return;
            if (!AllowExtraWinViaCrewWinOption && ev.GameEnd == NebulaGameEnd.CrewmateWin) return;
            var myLover = MyLover.Get();
            if (myLover == null) return;
            if (myLover.IsDead && myLover.Role.Role != Jester.MyRole) return;
            if (!ev.WinnersMask.Test(myLover)) return;
            if (ev.WinnersMask.Test(MyPlayer)) return;

            ev.ExtraWinMask.Add(NebulaGameEnd.ExtraLoversWin);
            if (ev.SetWin(true)) ev.Recorder.AddReason(ev.Player.PlayerId, LoverDetails.Extra);
        }

        //相方は一度決定したら変更されないため、キャッシュさせる。
        public Cache<GamePlayer> MyLover;
        
        string? RuntimeModifier.DisplayIntroBlurb => Language.Translate("role.lover.blurb").Replace("%NAME%", (MyLover.Get()?.Name ?? "ERROR").Color(MyRole.Color));
        bool RuntimeAssignable.InvalidateCrewmateTask => true;
        bool RuntimeAssignable.MyCrewmateTaskIsIgnored => true;

        [OnlyMyPlayer]
        void OnCheckCanKill(PlayerCheckCanKillLocalEvent ev)
        {
            if (MyLover.Get() == ev.Target) ev.SetAsCannotKillBasically();
        }
    }
}

[NebulaPreprocess(PreprocessPhase.PostBuildNoS)]
internal class LoversCriteria : AbstractModule<IGameModeStandard>, IGameOperator
{
    static LoversCriteria() => DIManager.Instance.RegisterModule(() => new LoversCriteria().RegisterPermanently());

    [OnlyHost]
    void OnUpdate(GameUpdateEvent ev)
    {
        int totalAlive = NebulaGameManager.Instance!.AllPlayerInfo.Count((p) => !p.IsDead);
        if (totalAlive > 3) return;

        foreach (var p in NebulaGameManager.Instance!.AllPlayerInfo)
        {
            if (p.IsDead) continue;
            foreach (var lover in p.GetModifiers<Lover.Instance>())
            {
                if (lover.MyLover.Get()?.IsDead ?? true) continue;

                NebulaAPI.CurrentGame?.TriggerGameEnd(NebulaGameEnd.LoversWin, GameEndReason.Situation);
                return;
            }
        }

        return;
    }
};

[NebulaPreprocess(PreprocessPhase.PostRoles)]
file static class LoverDetails
{
    static internal CommunicableTextTag Win = null!;
    static internal CommunicableTextTag Extra = null!;
    static internal CommunicableTextTag Blocked = null!;

    static void Preprocess(NebulaPreprocessor preprocessor)
    {
        Win = preprocessor.RegisterCommunicableText("end.detail.lover.win");
        Extra = preprocessor.RegisterCommunicableText("end.detail.lover.extra");
        Blocked = preprocessor.RegisterCommunicableText("end.detail.lover.blocked");
    }
}
