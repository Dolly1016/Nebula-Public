using Nebula.Game.Statistics;
using Nebula.Roles.Crewmate;
using Virial;
using Virial.Assignable;
using Virial.Configuration;
using Virial.Events.Game;
using Virial.Events.Player;
using Virial.Game;
using static UnityEngine.GraphicsBuffer;
using Virial.Runtime;
using Virial.Text;

namespace Nebula.Roles.Modifier;


public class Obsessional : DefinedAllocatableModifierTemplate, DefinedAllocatableModifier, IAssignableDocument
{
    internal const ExtraWinCheckPhase ExtraWinPhase = ExtraWinCheckPhase.ObsessionPhase;

    private Obsessional():base("obsessional", "OBS", new(177, 102, 156), [CanWinEvenIfObsessionalDieOption,CanWinEvenIfObsessionalTargetDieOption, ObsessionalSuicideWhenObsessionalTargetDieOption, ImpostorObsessionalObsessesOverOption]) {
        NebulaAPI.KnowledgeBase.RegisterExtraWinPhase(this, ExtraWinPhase); }

    static private BoolConfiguration CanWinEvenIfObsessionalTargetDieOption = NebulaAPI.Configurations.Configuration("options.role.obsessional.canWinEvenIfObsessionalTargetDie", false);
    static private BoolConfiguration CanWinEvenIfObsessionalDieOption = NebulaAPI.Configurations.Configuration("options.role.obsessional.canWinEvenIfObsessionalDie", true);
    static private BoolConfiguration ObsessionalSuicideWhenObsessionalTargetDieOption = NebulaAPI.Configurations.Configuration("options.role.obsessional.obsessionalSuicideWhenObsessionalTargetDie", true);
    static private ValueConfiguration<int> ImpostorObsessionalObsessesOverOption = NebulaAPI.Configurations.Configuration("options.role.obsessional.impostorObsessionalObsessesOver", [
        "options.role.obsessional.impostorObsessionalObsessesOver.default",
        "options.role.obsessional.impostorObsessionalObsessesOver.neutralOnly",
        "options.role.obsessional.impostorObsessionalObsessesOver.nonCrewmate"
        ], 0);

    static public Obsessional MyRole = new Obsessional();

    bool IAssignableDocument.HasTips => false;
    bool IAssignableDocument.HasAbility => false;
    bool IAssignableDocument.HasWinCondition => true;

    IEnumerable<AssignableDocumentReplacement> IAssignableDocument.GetDocumentReplacements()
    {
        yield return new("%SUICIDE%", ObsessionalSuicideWhenObsessionalTargetDieOption ? Language.Translate("role.obsessional.doc.suicide") : "");
        yield return new("%WIN%", Language.Translate(CanWinEvenIfObsessionalTargetDieOption ? "role.obsessional.winCond.canWinEvenIfTargetDie" : "role.obsessional.winCond.cannotWinIfTargetDie"));
        yield return new("%SELF%", !CanWinEvenIfObsessionalDieOption ? Language.Translate("role.obsessional.winCond.cannotWinIfSelfDie") : "");
    }

    RuntimeModifier RuntimeAssignableGenerator<RuntimeModifier>.CreateInstance(GamePlayer player, int[] arguments) => new Instance(player);
    [NebulaRPCHolder]
    public class Instance : RuntimeAssignableTemplate, RuntimeModifier
    {
        DefinedModifier RuntimeModifier.Modifier => MyRole;

        public Instance(GamePlayer player) : base(player)
        {
        }

        GamePlayer? obsession = null;
        public GamePlayer? Obsession => obsession;

        [Local]
        void DecorateOtherPlayerName(PlayerDecorateNameEvent ev)
        {
            if (ev.Player == obsession) ev.Color = MyRole.RoleColor;
        }

        void RuntimeAssignable.DecorateNameConstantly(ref string name, bool canSeeAllInfo, bool inEndScene)
        {
            if (inEndScene || (canSeeAllInfo && !AmOwner))
                name += $" ({(obsession?.Name ?? "Undefined")})".Color(MyRole.RoleColor).Sized(60);
            else if (AmOwner)
                name += MyRole.GetRoleIconTagSmall();
        }


        void RuntimeAssignable.OnActivated()
        {
            if (AmOwner)
            {
                var cands = NebulaGameManager.Instance?.AllPlayerInfo.Where(p => !p.TryGetModifier<Obsessional.Instance>(out _))!;
                
                var limitted = cands;
                if (MyPlayer.Role.Role.Category == Virial.Assignable.RoleCategory.ImpostorRole)
                {
                    switch (ImpostorObsessionalObsessesOverOption.GetValue())
                    {
                        case 1:
                             limitted = cands.Where(p => p.Role.Role.Category == Virial.Assignable.RoleCategory.NeutralRole);
                            break;
                        case 2:
                            limitted = cands.Where(p => p.Role.Role.Category != Virial.Assignable.RoleCategory.CrewmateRole);
                            break;
                    }
                }
                if (limitted.Count() > 0) cands = limitted;

                obsession = cands.ToArray().Random();

                if (obsession != null) NebulaManager.Instance.StartDelayAction(5f, () => RpcSetObsessionalTarget.Invoke((MyPlayer.PlayerId, obsession.PlayerId)));
            }
        }

        [Local]
        void OnPlayerExiled(PlayerExiledEvent ev)
        {
            if (!ObsessionalSuicideWhenObsessionalTargetDieOption) return;

            if (ev.Player.PlayerId == (obsession?.PlayerId ?? 255) && !MyPlayer.IsDead)
            {
                MyPlayer.VanillaPlayer.ModMarkAsExtraVictim(null, PlayerState.Suicide, PlayerState.Suicide);
                new StaticAchievementToken("obsessional.another1");
            }
        }

        [Local]
        void OnPlayerDead(PlayerDieOrDisconnectEvent ev)
        {
            if (!ObsessionalSuicideWhenObsessionalTargetDieOption) return;

            if (ev.Player.PlayerId == (obsession?.PlayerId ?? 255) && !MeetingHudExtension.MarkedAsExtraVictims(MyPlayer.PlayerId) && !MyPlayer.IsDead)
            {
                MyPlayer.Suicide(PlayerState.Suicide, EventDetail.Kill, KillParameter.NormalKill);
                new StaticAchievementToken("obsessional.another1");
            }
        }

        //本来の勝利条件をブロックする
        [OnlyMyPlayer]
        void BlockWins(PlayerBlockWinEvent ev)
        {
            if (ev.SetBlockedIf(true)) ev.Recorder.AddReason(ev.Player.PlayerId, ObsessionalDetails.Blocked);
        }

        [OnlyMyPlayer]
        void CheckExtraWins(PlayerCheckExtraWinEvent ev)
        {
            if (ev.Phase != ExtraWinPhase) return;

            if (!CanWinEvenIfObsessionalDieOption && MyPlayer.IsDead) return;
            if (!CanWinEvenIfObsessionalTargetDieOption && (obsession?.IsDead ?? true)) return;

            if (obsession != null && ev.WinnersMask.Test(obsession))
            {
                if (ev.SetWin(true)) ev.Recorder.AddReason(ev.Player.PlayerId, ObsessionalDetails.Extra);
                ev.ExtraWinMask.Add(NebulaGameEnd.ExtraObsessionalWin);
            }
        }

        [Local]
        void AppendExtraTaskText(PlayerTaskTextLocalEvent ev)
        {
            ev.AppendText(Language.Translate("role.obsessional.taskText").Replace("%PLAYER%", obsession?.Name ?? "ERROR").Color(MyRole.RoleColor));
        }

        string? RuntimeModifier.DisplayIntroBlurb => Language.Translate("role.obsessional.blurb").Replace("%NAME%", (obsession?.Name ?? "ERROR").Color(MyRole.RoleColor));

        static RemoteProcess<(byte playerId, byte targetId)> RpcSetObsessionalTarget = new("SetObsessionalTarget",
        (message, _) =>
        {
            if (NebulaGameManager.Instance?.GetPlayer(message.playerId)?.TryGetModifier<Obsessional.Instance>(out var instance) ?? false)
                instance.obsession = NebulaGameManager.Instance.GetPlayer(message.targetId);
        });

        [Local]
        void OnGameEnd(GameEndEvent ev)
        {
            if (ev.CheckWin(MyPlayer))
            {
                //勝利

                new StaticAchievementToken("obsessional.common1");

                if (MyPlayer.Tasks.TotalCompleted - MyPlayer.Tasks.Quota >= 5)
                    new StaticAchievementToken("agent.challenge");

                if (ev.EndState.EndCondition == NebulaGameEnd.LoversWin && (obsession?.TryGetModifier<Lover.Instance>(out _) ?? false))
                    new StaticAchievementToken("obsessional.lover1");

                //勝者に自身と執着対象しかいない場合
                if (NebulaGameManager.Instance!.AllPlayerInfo.Where(p => ev.CheckWin(p)).All(p => p.AmOwner || p.PlayerId == (obsession?.PlayerId ?? 255)))
                    new StaticAchievementToken("obsessional.challenge");
            }
            else
            {
                //敗北

                if (MyPlayer.Role.Role.Category == Virial.Assignable.RoleCategory.ImpostorRole && ev.EndState.EndCondition == NebulaGameEnd.ImpostorWin)
                    new StaticAchievementToken("obsessional.another2");

                if (ev.CheckWin(obsession) && (obsession?.TryGetModifier<Lover.Instance>(out _) ?? false))
                    new StaticAchievementToken("obsessional.lover2");
            }
        }

        bool RuntimeAssignable.MyCrewmateTaskIsIgnored => !(obsession?.IsTrueCrewmate ?? false);

        [OnlyMyPlayer]
        void OnCheckCanKill(PlayerCheckCanKillLocalEvent ev)
        {
            if (ev.Target == obsession) ev.SetAsCannotKillBasically();
        }
    }
}

[NebulaPreprocess(PreprocessPhase.PostRoles)]
file static class ObsessionalDetails
{
    static internal CommunicableTextTag Extra = null!;
    static internal CommunicableTextTag Blocked = null!;

    static void Preprocess(NebulaPreprocessor preprocessor)
    {
        Extra = preprocessor.RegisterCommunicableText("end.detail.obsessional.extra");
        Blocked = preprocessor.RegisterCommunicableText("end.detail.obsessional.blocked");
    }
}
