using Nebula.Game.Statistics;
using Nebula.Roles.Abilities;
using Nebula.Roles.Modifier;
using Nebula.VoiceChat;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Virial;
using Virial.Assignable;
using Virial.Components;
using Virial.Configuration;
using Virial.Events.Game;
using Virial.Events.Game.Meeting;
using Virial.Events.Player;
using Virial.Game;
using Virial.Text;
using static UnityEngine.GraphicsBuffer;
using Virial.Runtime;

namespace Nebula.Roles.Neutral;

internal class Scarlet : DefinedRoleTemplate, DefinedRole, IAssignableDocument
{
    static readonly public RoleTeam MyTeam = NebulaAPI.Preprocessor!.CreateTeam("teams.scarlet", new(138, 26, 49), TeamRevealType.OnlyMe);

    private Scarlet() : base("scarlet", MyTeam.Color, RoleCategory.NeutralRole, MyTeam, [GraceUntilDecidingFavoriteOption, NumOfKept, MaxUsesOfCommand, CanOverrideTaskWin, CanLocateLovers, CanGuessLovers, PreAssignedLovers, VentConfiguration,
    new GroupConfiguration("options.role.scarlet.group.gauge",[WithFavoriteGauge, RequiredGaugeToWin, SurplusGauge, GaugeReductionSpeed], GroupConfigurationColor.ToDarkenColor(MyTeam.UnityColor))
    ])
    {
        ConfigurationHolder?.AddTags(ConfigurationTags.TagBeginner);
        ConfigurationHolder!.Illustration = new NebulaSpriteLoader("Assets/NebulaAssets/Sprites/Configurations/Scarlet.png");
    }

    RuntimeRole RuntimeAssignableGenerator<RuntimeRole>.CreateInstance(GamePlayer player, int[] arguments) => new Instance(player, arguments.Get(0, player.PlayerId), arguments.Get(1, NumOfKept), arguments.Get(2, 1), arguments.Get(3, MaxUsesOfCommand), arguments.Get(4, (int)(float)GraceUntilDecidingFavoriteOption), (float)arguments.Get(5, 0) / 100f);

    static private FloatConfiguration GraceUntilDecidingFavoriteOption = NebulaAPI.Configurations.Configuration("options.role.scarlet.graceUntilDecidingFavorite", (30f, 600f, 10f), 120f, FloatConfigurationDecorator.Second);
    static internal IntegerConfiguration NumOfKept = NebulaAPI.Configurations.Configuration("options.role.scarlet.numOfKept", (1,10), 3);
    static private IntegerConfiguration MaxUsesOfCommand = NebulaAPI.Configurations.Configuration("options.role.scarlet.numOfCommand", (1, 10), 2);
    static internal BoolConfiguration CanOverrideTaskWin = NebulaAPI.Configurations.Configuration("options.role.scarlet.canOverrideTaskWin", false);
    static internal BoolConfiguration WithFavoriteGauge = NebulaAPI.Configurations.Configuration("options.role.scarlet.favoriteGauge", true);
    static private FloatConfiguration RequiredGaugeToWin = NebulaAPI.Configurations.Configuration("options.role.scarlet.requiredGaugeToWin", (10f, 150f, 5f), 20f, FloatConfigurationDecorator.Second, () => WithFavoriteGauge);
    static private FloatConfiguration SurplusGauge = NebulaAPI.Configurations.Configuration("options.role.scarlet.surplusGauge", (5f, 80f, 5f), 20f, FloatConfigurationDecorator.Second, () => WithFavoriteGauge);
    static private FloatConfiguration GaugeReductionSpeed = NebulaAPI.Configurations.Configuration("options.role.scarlet.gaugeReductionRatio", (0f, 2f, 0.125f), 0.25f, FloatConfigurationDecorator.Ratio, () => WithFavoriteGauge);
    static private BoolConfiguration CanLocateLovers = NebulaAPI.Configurations.Configuration("options.role.scarlet.canLocateLovers", false);
    static private BoolConfiguration CanGuessLovers = NebulaAPI.Configurations.Configuration("options.role.scarlet.canGuessLovers", true);
    static internal BoolConfiguration PreAssignedLovers = NebulaAPI.Configurations.Configuration("options.role.scarlet.preAssignedLovers", false);
    static private IVentConfiguration VentConfiguration = NebulaAPI.Configurations.NeutralVentConfiguration("role.scarlet.vent", true);

    static public Scarlet MyRole = new Scarlet();
    static internal int PriorityOnOverwritingAvenger => NebulaGameEnd.AvengerWin.Priority + 1;
    static private GameStatsEntry StatsKept = NebulaAPI.CreateStatsEntry("stats.scarlet.kept", GameStatsCategory.Roles, MyRole);
    static private GameStatsEntry StatsCommand = NebulaAPI.CreateStatsEntry("stats.scarlet.command", GameStatsCategory.Roles, MyRole, annotation: GameStatsAnnotation.From2611);

    bool IAssignableDocument.HasTips => false;
    bool IAssignableDocument.HasAbility => true;
    bool IAssignableDocument.HasWinCondition => true;
    IEnumerable<AssignableDocumentImage> IAssignableDocument.GetDocumentImages()
    {
        yield return new(flirtButtonSprite, "role.scarlet.ability.flirt");
        yield return new(favoriteButtonSprite, "role.scarlet.ability.favorite");
        yield return new(hourglassButtonSprite, "role.scarlet.ability.hourglass");
        yield return new(meetingButtonSprite, "role.scarlet.ability.meeting");
    }


    //1回の会議で投票先指定を変えられるScarletは一人だけ
    private int MeetingFixedScarlet = -1;


    static private Image flirtButtonSprite = SpriteLoader.FromResource("Nebula.Resources.Buttons.FlirtatiousSubButton.png", 115f);
    static private Image favoriteButtonSprite = SpriteLoader.FromResource("Nebula.Resources.Buttons.FlirtatiousMainButton.png", 115f);
    static private Image meetingButtonSprite = SpriteLoader.FromResource("Nebula.Resources.Buttons.FlirtatiousMeetingButton.png", 115f);
    static private Image hourglassButtonSprite = SpriteLoader.FromResource("Nebula.Resources.Buttons.HourglassButton.png", 115f);

    internal (int count, int chance, int? secondaryCount, int? secondaryChance) GetAssignmentParameter()
    {
        var param = (this as DefinedRole).AllocationParameters;
        if (param == null) return (0, 0, null, null);
        int chance = param.GetRoleChance(1);
        if (param.RoleCountSum == 1) return (1, chance, null, null);
        int secondaryChance = param.GetRoleChance(2);
        if (chance == secondaryChance) return (param.RoleCountSum, chance, null, null);
        return (1, chance, param.RoleCountSum - 1, secondaryChance);
    }

    [NebulaRPCHolder]
    public class Instance : RuntimeVentRoleTemplate, RuntimeRole
    {
        public override DefinedRole Role => MyRole;

        public int FlirtatiousId { get; private set; }
        private int LeftFlirts = 3;
        private int LeftFavorite = 1;
        private int LeftMeeting = 3;
        private int GraceOnAssignment;
        private float FavoriteGauge = 0f;
        static private float FavoriteGaugeMax => RequiredGaugeToWin + SurplusGauge;
        static private float FavoriteGaugeThreshold => RequiredGaugeToWin;
        TimerImpl? SuicideTimer = null;

        public Instance(GamePlayer player, int flirtatiousId, int leftFlirts, int leftFavorite, int leftMeeting, int grace, float gauge) : base(player, VentConfiguration)
        {
            this.FlirtatiousId = flirtatiousId;
            this.LeftFlirts = leftFlirts;
            this.LeftFavorite = leftFavorite;
            this.LeftMeeting = leftMeeting;
            this.GraceOnAssignment = grace;
            this.FavoriteGauge = gauge;
        }

        int[]? RuntimeAssignable.RoleArguments => [FlirtatiousId, LeftFlirts, LeftFavorite, LeftMeeting, (int)(SuicideTimer?.CurrentTime ?? GraceUntilDecidingFavoriteOption) + 1, (int)(FavoriteGauge * 100f)];


        bool IsMyLover(GamePlayer player) => player.GetModifiers<ScarletLover.Instance>().Any(f => f.FlirtatiousId == FlirtatiousId);
        bool IsMyFavorite(GamePlayer player) => player.GetModifiers<ScarletLover.Instance>().Any(f => f.FlirtatiousId == FlirtatiousId && f.AmFavorite);
        bool IsMyFlirt(GamePlayer player) => player.GetModifiers<ScarletLover.Instance>().Any(f => f.FlirtatiousId == FlirtatiousId && !f.AmFavorite);
        GamePlayer? GetMyFavorite() => NebulaGameManager.Instance?.AllPlayerInfo.FirstOrDefault(IsMyFavorite);
        Cache<GamePlayer> MyFavorite = null!;
        private AbilityGauge Gauge = null!;

        GUIWidget RuntimeAssignable.ProgressWidget =>  ProgressGUI.Holder(
            (MyFavorite.Get() != null) ? ProgressGUI.OneLineText(Language.Translate("role.scarlet.gui.favorite") + ": " + MyFavorite.Get().Name) : null,
            (MyFavorite.Get() != null && WithFavoriteGauge) ? ProgressGUI.OneLineText(Language.Translate("role.scarlet.gui.gauge"), ":", 0.8f, (() => ((FavoriteGauge / FavoriteGaugeThreshold) * 100f).ToString("F1") + "%", 4)) : null
            );
         

        void OnAddLover(GamePlayer player, bool isFavorite)
        {
            if (CanLocateLovers)
            {
                VColor arrowColor = isFavorite ? MyRole.Color : VColor.White;
                var arrow = new TrackingArrowAbility(player, 0f, arrowColor).Register(this);
            }
        }

        public override void OnActivated()
        {
            MyFavorite = new(GetMyFavorite!);

            if (AmOwner)
            {
                //既存のラバーズに対する操作
                foreach (var p in GamePlayer.AllPlayers) if (IsMyLover(p)) OnAddLover(p, IsMyFavorite(p));

                if (!PreAssignedLovers)
                {
                    var hourglass = new Modules.ScriptComponents.ModAbilityButtonImpl().Register(this);
                    hourglass.SetSprite(hourglassButtonSprite.GetSprite());
                    hourglass.Availability = (button) => true;
                    hourglass.Visibility = (button) => !MyPlayer.IsDead && LeftFavorite > 0;
                    hourglass.SetLabel("scarlet.grance");
                    SuicideTimer = new TimerImpl(GraceOnAssignment).Register(this);
                    float afterMeeting = 5f;
                    SuicideTimer.SetPredicate(() =>
                    {
                        if (MeetingHud.Instance.AsBoolFast() || ExileController.Instance.AsBoolFast()) return false;
                        if (afterMeeting > 0f)
                        {
                            afterMeeting -= Time.deltaTime;
                            return false;
                        }
                        return true;
                    });
                    hourglass.OnMeeting = _ => afterMeeting = 5f;
                    hourglass.OnEffectEnd = _ =>
                    {
                        if (LeftFavorite > 0 && !MyPlayer.IsDead) MyPlayer.Suicide(PlayerState.Suicide, EventDetail.Kill, KillParameter.NormalKill);
                    };
                    hourglass.EffectTimer = SuicideTimer;
                    hourglass.ActivateEffect();
                    hourglass.SetInfoIcon("scarlet.suicide");


                    int numOfFavorite = 0, numOfFlirt = 0;
                    void CheckAndClearAch1(bool isFavorite)
                    {
                        if (isFavorite) numOfFavorite++;
                        else numOfFlirt++;
                        if (numOfFavorite > 0 && numOfFlirt > 0) new StaticAchievementToken("scarlet.common1");
                    }

                    var playerTracker = ObjectTrackers.ForPlayerlike(this, null, MyPlayer, p => ObjectTrackers.PlayerlikeStandardPredicate(p) && !IsMyLover(p.RealPlayer));

                    Modules.ScriptComponents.ModAbilityButtonImpl flirtButton = null!, favoriteButton = null!;
                    flirtButton = new Modules.ScriptComponents.ModAbilityButtonImpl().KeyBind(Virial.Compat.VirtualKeyInput.Ability).Register(this);
                    flirtButton.SetSprite(flirtButtonSprite.GetSprite());
                    flirtButton.Availability = (button) => playerTracker.CurrentTarget != null && MyPlayer.CanMove;
                    flirtButton.Visibility = (button) => !MyPlayer.IsDead && LeftFlirts > 0;
                    var flirtIcon = flirtButton.ShowUsesIcon(4);
                    flirtIcon.text = LeftFlirts.ToString();
                    //トラッカーは偽プレイヤーも対象にするため、InteractButtonと同様に干渉チェックを行う（偽プレイヤーやガード等で失敗する）
                    bool CheckInteraction()
                    {
                        var target = playerTracker.CurrentTarget;
                        if (target != null && NebulaAPI.Modules.CheckInteraction(MyPlayer, target, new(RealPlayerOnly: true))) return true;
                        flirtButton.StartCoolDown();
                        favoriteButton.StartCoolDown();
                        return false;
                    }

                    flirtButton.OnClick = (button) =>
                    {
                        if (!CheckInteraction()) return;
                        playerTracker.CurrentTarget?.RealPlayer.AddModifier(ScarletLover.MyRole, [FlirtatiousId, 0]);
                        LeftFlirts--;
                        flirtIcon.text = LeftFlirts.ToString();
                        flirtButton.StartCoolDown();
                        favoriteButton.StartCoolDown();
                        StatsKept.Progress();
                        CheckAndClearAch1(false);

                        OnAddLover(playerTracker.CurrentTarget?.RealPlayer!, false);
                    };
                    flirtButton.CoolDownTimer = new TimerImpl(2f).SetAsAbilityCoolDown().Start().Register(this);
                    flirtButton.SetLabel("seduce");

                    favoriteButton = new Modules.ScriptComponents.ModAbilityButtonImpl().KeyBind(Virial.Compat.VirtualKeyInput.SecondaryAbility).Register(this);
                    favoriteButton.SetSprite(favoriteButtonSprite.GetSprite());
                    favoriteButton.Availability = (button) => playerTracker.CurrentTarget != null && MyPlayer.CanMove;
                    favoriteButton.Visibility = (button) => !MyPlayer.IsDead && LeftFavorite > 0;
                    var favoriteIcon = favoriteButton.ShowUsesIcon(4);
                    favoriteIcon.text = LeftFavorite.ToString();
                    favoriteButton.OnClick = (button) =>
                    {
                        if (!CheckInteraction()) return;
                        playerTracker.CurrentTarget?.RealPlayer.AddModifier(ScarletLover.MyRole, [FlirtatiousId, 1]);
                        LeftFavorite--;
                        favoriteIcon.text = LeftFavorite.ToString();
                        flirtButton.StartCoolDown();
                        favoriteButton.StartCoolDown();

                        CheckAndClearAch1(true);

                        OnAddLover(playerTracker.CurrentTarget?.RealPlayer!, true);
                    };
                    favoriteButton.CoolDownTimer = new TimerImpl(2f).SetAsAbilityCoolDown().Start().Register(this);
                    favoriteButton.SetLabel("favorite");
                }

                bool usedInTheMeeting = true;
                var meetingButton = new Modules.ScriptComponents.ModAbilityButtonImpl(alwaysShow: true).Register(this);
                meetingButton.SetSprite(meetingButtonSprite.GetSprite());
                meetingButton.Availability = (button) => MeetingHud.Instance.AsBoolFast(out var meeting) && meeting.CurrentState == MeetingHud.MeetingStates.NotVoted;
                meetingButton.Visibility = (button) => !MyPlayer.IsDead && LeftMeeting > 0 && MeetingHud.Instance.AsBoolFast(out var meeting) && (meeting.CurrentState == MeetingHud.MeetingStates.NotVoted || meeting.CurrentState == MeetingHud.MeetingStates.Discussion) && !usedInTheMeeting;
                var meetingIcon = meetingButton.ShowUsesIcon(4);
                meetingButton.OnClick = (button) =>
                {
                    RpcCommand.Invoke(MyPlayer);
                    usedInTheMeeting = true;
                    StatsCommand.Progress();
                };
                meetingButton.OnMeeting = _ =>
                {
                    meetingIcon.text = LeftMeeting.ToString();
                    usedInTheMeeting = false;
                };
                meetingButton.SetLabel("scarlet.command");

                Gauge = new AbilityGauge(FavoriteGaugeMax, FavoriteGaugeThreshold, 340f, GaugeIcons.AsLoader(0), GaugeIcons.AsLoader(1), () => FavoriteGauge, () => GaugeIsInProgress).Register(this);
                Gauge.SetActive(false);
            }
        }

        static private IDividedSpriteLoader GaugeIcons = DividedSpriteLoader.FromResource("Nebula.Resources.ScarletGuageIcon.png", 160f, 2, 1).SetPivot(new(0.5f, 0f));
        static private IDividedSpriteLoader NameplateDecoImages = DividedSpriteLoader.FromResource("Nebula.Resources.ScarletNameplate.png", 119f, 1, 2);

        [OnlyMyPlayer]
        void OnPreExiled(PlayerVoteDisclosedLocalEvent ev)
        {
            if (ev.VoteToWillBeExiled && MyRole.MeetingFixedScarlet == MyPlayer.PlayerId)
            {
                //号令による追放
                new StaticAchievementToken("scarlet.common2");
                NebulaAchievementManager.RpcClearAchievement.Invoke(("scarlet.another2", ev.VoteFor!));

                GameOperatorManager.Instance?.Subscribe<GameEndEvent>(ev =>
                {
                    if (ev.EndState.EndCondition == NebulaGameEnd.ScarletWin && ev.CheckWin(MyPlayer) && ev.CheckWin(GetMyFavorite()) &&
                     NebulaGameManager.Instance!.AllPlayerInfo.Count(p => p.IsDead && IsMyFlirt(p)) >= 2 &&
                     NebulaGameManager.Instance!.AllPlayerInfo.Count(p => !p.IsDead && IsMyFlirt(p)) >= 2)
                        new StaticAchievementToken("scarlet.challenge");
                }, this);
            }
        }

        internal bool FavoriteGaugeMeetCondition => !(FavoriteGauge < FavoriteGaugeThreshold);

        [OnlyMyPlayer, OnlyHost]
        void OnDead(PlayerDieOrDisconnectEvent ev)
        {
            var myLover = GetMyFavorite();
            if (!(myLover?.IsDead ?? true))
            {
                if (ev is PlayerMurderedEvent or PlayerDisconnectEvent)
                {
                    myLover.Suicide(PlayerState.Suicide, EventDetail.Kill, KillParameter.NormalKill);
                }
                else if(ev is PlayerExiledEvent pee)
                {
                    if (myLover.Role.Role == Jester.MyRole && FavoriteGaugeMeetCondition) return;
                    myLover.VanillaPlayer.ModMarkAsExtraVictim(myLover.VanillaPlayer, PlayerState.Suicide, PlayerState.Suicide);
                }
                else {
                    myLover.Suicide(PlayerState.Suicide, EventDetail.Kill, KillParameter.WithAssigningGhostRole);
                }
            }
        }

        [NonEventListener]
        void TryOverwrite(EndCriteriaMetBaseEvent ev, int? priority = null)
        {
            var favorite = GetMyFavorite();
            if (favorite == null) return;
            if (WithFavoriteGauge && !FavoriteGaugeMeetCondition) return; //ゲージがたまりきっていなければ乗っ取らない。
            if (!CanOverrideTaskWin && ev.OriginalEndReason == GameEndReason.Task) return;//タスク勝利の乗っ取り
            if (!MyPlayer.IsDead && !favorite.IsDead && ev.OriginalWinners.Test(favorite)) ev.TryOverwriteEnd(NebulaGameEnd.ScarletWin, priority ?? NebulaGameEnd.ScarletWin.Priority, GameEndReason.Special);
        }
        void OnCheckGameEnd(EndCriteriaMetEvent ev) => TryOverwrite(ev);

        void OnCheckGameOverwritten(EndCriteriaOverwrittenEvent ev)
        {
            var favorite = GetMyFavorite();
            if (ev.OriginalGameEnd == NebulaGameEnd.AvengerWin && favorite?.Role.Role == Avenger.MyRole && ev.OriginalWinners.Test(favorite))
            {
                TryOverwrite(ev, PriorityOnOverwritingAvenger);
            }
        }

        void OnGameEnd(GameEndEvent ev)
        {
            if (
                AmOwner &&
                (GetMyFavorite()?.AmOwner ?? false) &&
                ev.EndState.EndCondition == NebulaGameEnd.ScarletWin &&
                ev.CheckWin(MyPlayer) &&
                NebulaGameManager.Instance!.AllPlayerInfo.Where(p => !p.AmOwner).All(p => !ev.CheckWin(p))
                )
                new StaticAchievementToken("scarlet.love");
                
        }

        [OnlyMyPlayer]
        void CheckWins(PlayerCheckWinEvent ev)
        {
            var favorite = GetMyFavorite();
            if (favorite == null) return;
            if (ev.SetWinIf(ev.GameEnd == NebulaGameEnd.ScarletWin && ev.LastWinners.Test(favorite) && !favorite.IsDead)) ev.Recorder.AddReason(ev.Player.PlayerId, ScarletDetails.Win);
        }

        void FixVote(PlayerFixVoteHostEvent ev)
        {
            if (MyPlayer.IsDead) return;
            if (MyPlayer.PlayerId == MyRole.MeetingFixedScarlet)
            {
                var scarletArea = MeetingHud.Instance.GetPlayer(MyPlayer.PlayerId);

                if (MyPlayer.PlayerId == ev.Player.PlayerId)
                {
                    if (scarletArea?.DidVote ?? false)
                        RpcUseCommand.Invoke(MyPlayer);
                }
                else if (IsMyLover(ev.Player))
                {
                    if (scarletArea?.DidVote ?? false)
                    {
                        if (!ev.DidVote) ev.Vote = 1;
                        ev.VoteTo = NebulaGameManager.Instance?.GetPlayer(scarletArea.VotedForId.Value);
                    }
                }

            }
        }

        void OnMeetingStart(MeetingStartEvent ev)
        {
            //ミーティング指定を初期化
            MyRole.MeetingFixedScarlet = -1;
        }

        [OnlyMyPlayer]
        void EditGuessable(PlayerCanGuessPlayerLocalEvent ev)
        {
            if (IsMyLover(ev.Guesser)) ev.CanGuess = false;
        }

        void EditLoverGuessable(PlayerCanGuessPlayerLocalEvent ev)
        {
            if (!CanGuessLovers && ev.Guesser == MyPlayer && IsMyLover(ev.Player)) ev.CanGuess = false;
        }

        void RuntimeAssignable.DecorateNameConstantly(ref string name, bool canSeeAllInfo, bool inEndScene)
        {
            VColor loverColor = Scarlet.MyRole.Color;

            if (IsMyLover(GamePlayer.LocalPlayer)) name += "♡".Color(loverColor);
        }

        static private RemoteProcess<GamePlayer> RpcCommand = new("ScarletCommand", (p, calledByMe) =>
        {
            MyRole.MeetingFixedScarlet = p.PlayerId;
            if ((NebulaGameManager.Instance?.CanSeeAllInfo ?? false) || calledByMe)
            {
                var voteFor = MeetingHud.Instance.GetPlayer(p.PlayerId)?.VotedForId.Value ?? byte.MaxValue;
                if (GamePlayer.GetPlayer(voteFor) != null) UpdateVisualCommand(voteFor);
            }
        });

        static GameObject lastVisualCommand = null!;
        static void UpdateVisualCommand(byte targetId)
        {
            if(lastVisualCommand != null && lastVisualCommand) GameObject.Destroy(lastVisualCommand);

            var pva = MeetingHud.Instance.GetPlayer(targetId);
            if (!pva.AsBoolFast()) return;
            lastVisualCommand = UnityHelper.SimpleAnimator(pva.transform, new(0f, 0.005f, -0.5f), 0.25f, i => NameplateDecoImages.GetSprite(i % 2)).gameObject;
            lastVisualCommand.transform.localScale = new(1.02f, 1.06f, 1f);
        }

        [OnlyMyPlayer]
        void OnVote(PlayerVoteCastEvent ev)
        {
            if(ev.VoteFor != null && MyPlayer.PlayerId == MyRole.MeetingFixedScarlet && ((NebulaGameManager.Instance?.CanSeeAllInfo ?? false) || MyPlayer.AmOwner))
            {
                UpdateVisualCommand(ev.VoteFor.PlayerId);
            }
        }

        static private RemoteProcess<GamePlayer> RpcUseCommand = new("ConsumeScarletCommand", (p, _) =>
        {
            MyRole.MeetingFixedScarlet = p.PlayerId;
            (p.Role as Instance).DoIf(scarlet => scarlet.LeftMeeting--);
        });

        float shareInterval = 0.5f;
        float progressGrace = 0f;
        private bool GaugeIsInProgress { get; set; } = false;
        [Local]
        void OnUpdate(GameUpdateEvent ev) {
            if (!WithFavoriteGauge) return;

            //本命がいるかチェックする
            var favorite = MyFavorite.Get();
            if (favorite == null || MyPlayer.IsDead || favorite.IsDead)
            {
                Gauge.SetActive(false);
                return;
            }
            Gauge.SetActive(true);

            GaugeIsInProgress = false;
                 
            //会議中はゲージを進行しない
            if (MeetingHud.Instance.AsBoolFast() || ExileController.Instance.AsBoolFast())
            {
                if (!(progressGrace > 0f))
                {
                    RpcShareGauge.Invoke((MyPlayer, FavoriteGauge));
                    progressGrace = 5f;
                    shareInterval = 0.5f;
                }
                return;
            }

            //ゲージ進行までの猶予時間
            if (progressGrace > 0f)
            {
                progressGrace -= Time.deltaTime;
                return;
            }

            shareInterval -= Time.deltaTime;
            if(shareInterval < 0f)
            {
                RpcShareGauge.Invoke((MyPlayer, FavoriteGauge));
                shareInterval = 0.5f;
            }

            //ゲージを進行する
            if (favorite.Position.Distance(MyPlayer.Position) < 2f && !favorite.IsInvisible)
            {
                FavoriteGauge = Math.Clamp(FavoriteGauge + Time.deltaTime, 0f, FavoriteGaugeMax);
                GaugeIsInProgress = true;
            }
            else
            {
                FavoriteGauge = Math.Clamp(FavoriteGauge - Time.deltaTime * GaugeReductionSpeed, 0f, FavoriteGaugeMax);
            }
        }

        static private RemoteProcess<(GamePlayer scarlet, float gauge)> RpcShareGauge = new("ShareScarletGauge", (message, _) =>
        {
            if (message.scarlet.Role is Instance scarlet) scarlet.FavoriteGauge = message.gauge;
        }, false);

        float RuntimeRole.WinningOpportunity
        {
            get
            {
                if(MyPlayer.IsDead) return 0f;
                var favorite = GetMyFavorite();
                if(favorite == null) return 0f;
                if (favorite.Role.Role == MyRole) return 0f; //本命が自分自身の場合は勝機自体はないものとする。(無限ループ防止)
                return (WithFavoriteGauge ? (FavoriteGauge / FavoriteGaugeThreshold) : 1f) * (favorite.Role.WinningOpportunity);
            }
        }
    }
}


public class ScarletLover : DefinedModifierTemplate, DefinedAllocatableModifier, RoleFilter, DefinedModifier
{
    internal const ExtraWinCheckPhase ExtraWinPhase = ExtraWinCheckPhase.ScarletPhase;

    private ScarletLover() : base("scarletLover", Scarlet.MyTeam.Color, [], true, ()=>false)
    {
        NebulaAPI.KnowledgeBase.RegisterExtraWinPhase(this, ExtraWinPhase, true);
    }

    static public ScarletLover MyRole = new ScarletLover();
    Image? DefinedAssignable.IconImage => Scarlet.MyRole.GetRoleIcon();
    RuntimeModifier RuntimeAssignableGenerator<RuntimeModifier>.CreateInstance(GamePlayer player, int[] arguments) => new Instance(player, arguments.Get(0, 0), arguments.Get(1, 0) == 1);

    void HasAssignmentRoutine.TryAssign(Virial.Assignable.IRoleTable roleTable)
    {
        if (Scarlet.PreAssignedLovers)
        {
            int lovers = Scarlet.NumOfKept + 1;
            foreach(var scarlet in roleTable.GetPlayers(Scarlet.MyRole))
            {
                var cand = roleTable.GetAllPlayers().Where(p => p.playerId != scarlet && p.role.CanLoad(this)).OrderBy(_ => AssignmentRandom.Instance.Next()).ToArray();
                for(int i = 0; i < lovers; i++)
                {
                    if (i >= cand.Length) break;
                    roleTable.SetModifier(cand[i].playerId, MyRole, [scarlet, i == 0 ? 1 : 0]);
                }
            }
        }
    }

    SpecialAssignment[] DefinedAllocatableModifier.SpecialAssignment
    { get
        {
            if (!Scarlet.PreAssignedLovers) return [];
            var param = Scarlet.MyRole.GetAssignmentParameter();
            if (param.count == 0) return [];
            return [new(this, param.count * (Scarlet.NumOfKept + 1), param.chance, param.secondaryCount * (Scarlet.NumOfKept + 1), param.secondaryChance)];
        } 
    }

    bool ISpawnable.IsSpawnable => (Scarlet.MyRole as ISpawnable).IsSpawnable;
    string ICodeName.CodeName => "SLV";

    bool AssignableFilter<DefinedRole>.Test(DefinedRole role) => role.ModifierFilter?.Test(this) ?? false;
    void AssignableFilter<DefinedRole>.ToggleAndShare(DefinedRole role) => role.ModifierFilter?.ToggleAndShare(this);
    void AssignableFilter<DefinedRole>.SetAndShare(Virial.Assignable.DefinedRole role, bool val) => role.ModifierFilter?.SetAndShare(this, val);
    RoleFilter HasRoleFilter.RoleFilter => this;
    int HasAssignmentRoutine.AssignPriority => 1;

    void IAssignToCategorizedRole.GetAssignProperties(RoleCategory category, out int assign100, out int assignRandom, out int assignChance)
    {
        assign100 = 0;
        assignRandom = 0;
        assignChance = 0;
    }

    public class Instance : RuntimeAssignableTemplate, RuntimeModifier
    {
        DefinedModifier RuntimeModifier.Modifier => MyRole;

        int flirtatiousId;
        public int FlirtatiousId => flirtatiousId;
        bool amFavorite;
        public bool AmFavorite => amFavorite;
        Scarlet.Instance? MyScarlet => NebulaGameManager.Instance?.AllPlayerInfo.FirstOrDefault(IsMyScarlet)?.Role as Scarlet.Instance;
        bool IsMyScarlet(GamePlayer player) => player.Role.Role == Scarlet.MyRole && player.Role is Scarlet.Instance f && f.FlirtatiousId == flirtatiousId;
        public Instance(GamePlayer player, int flirtatiousId, bool amFavorite) : base(player)
        {
            this.flirtatiousId = flirtatiousId;
            this.amFavorite = amFavorite;
        }

        void RuntimeAssignable.OnActivated() {
        }

        void RuntimeAssignable.DecorateNameConstantly(ref string name, bool canSeeAllInfo, bool inEndScene)
        {
            VColor loverColor = Scarlet.MyRole.Color;
            
            var myFlirtatious = MyScarlet;
            RuntimeRole? myFlirtatiousRuntimeRole = myFlirtatious;

            bool canSee = false;
            bool canSeeAll = false;

            if (AmOwner) canSee = true;
            if ((myFlirtatiousRuntimeRole?.AmOwner ?? false) || canSeeAllInfo) canSeeAll = true;

            if (canSee || canSeeAll) name += ((canSeeAll && amFavorite) ? "♥" : "♡").Color(loverColor);
        }

        [OnlyMyPlayer, Local]
        void OnDead(PlayerDieEvent ev)
        {
            if (!amFavorite)
            {
                new StaticAchievementToken("scarlet.another1");
                return;
            }
        }

        [OnlyMyPlayer, OnlyHost]
        void OnDeadHost(PlayerDieOrDisconnectEvent ev) { 
            var myScarlet = MyScarlet as RuntimeRole;
            if (!(myScarlet?.MyPlayer.IsDead ?? true) && AmFavorite)
            {
                if (ev is PlayerMurderedEvent or PlayerDisconnectEvent)
                {
                    myScarlet.MyPlayer.Suicide(PlayerState.Suicide, EventDetail.Kill, KillParameter.NormalKill);
                }
                else if (ev is PlayerExiledEvent pee)
                {
                    myScarlet.MyPlayer.VanillaPlayer.ModMarkAsExtraVictim(myScarlet.MyPlayer.VanillaPlayer, PlayerState.Suicide, PlayerState.Suicide);
                }
                else
                {
                    myScarlet.MyPlayer.Suicide(PlayerState.Suicide, EventDetail.Kill, KillParameter.WithAssigningGhostRole);
                }
            }
        }

        [OnlyMyPlayer]
        void ShowMyRoleForScarlet(PlayerCheckRoleInfoVisibilityLocalEvent ev) => ev.CanSeeRole |= !AmFavorite && ((MyScarlet as RuntimeAssignable)?.AmOwner ?? false);

        [OnlyMyPlayer]
        void BlockWins(PlayerBlockWinEvent ev)
        {
            if (AmFavorite)
            {
                if (ev.SetBlockedIf((MyScarlet as RuntimeAssignable)!.MyPlayer.IsDead && ev.GameEnd != NebulaGameEnds.JesterGameEnd.Get())) ev.Recorder.AddReason(ev.Player.PlayerId, ScarletDetails.Blocked);
                if (ev.SetBlockedIf(Scarlet.WithFavoriteGauge && !MyScarlet.FavoriteGaugeMeetCondition)) ev.Recorder.AddReason(ev.Player.PlayerId, ScarletDetails.BlockedByGauge);
            }
        }

        [OnlyMyPlayer]
        void CheckExtraWins(PlayerCheckExtraWinEvent ev)
        {
            if (!AmFavorite) return;

            if (ev.Phase != ExtraWinPhase) return;
            if (ev.GameEnd != NebulaGameEnd.ScarletWin) return;

            var scarlet = MyScarlet;
            if (MyScarlet == null) return;
            var scarletPlayer = (scarlet as RuntimeAssignable)!.MyPlayer;
            if (!scarletPlayer.IsDead && ev.WinnersMask.Test(scarletPlayer))
            {
                ev.ExtraWinMask.Add(NebulaGameEnd.ExtraLoversWin);
                if (ev.SetWin(true)) ev.Recorder.AddReason(ev.Player.PlayerId, ScarletDetails.Extra);
            }            
        }

        bool RuntimeAssignable.MyCrewmateTaskIsIgnored => !Scarlet.CanOverrideTaskWin && AmFavorite;
    }
}

[NebulaPreprocess(PreprocessPhase.PostRoles)]
file static class ScarletDetails
{
    static internal CommunicableTextTag Win = null!;
    static internal CommunicableTextTag Extra = null!;
    static internal CommunicableTextTag Blocked = null!;
    static internal CommunicableTextTag BlockedByGauge = null!;

    static void Preprocess(NebulaPreprocessor preprocessor)
    {
        Win = preprocessor.RegisterCommunicableText("end.detail.scarlet.win");
        Extra = preprocessor.RegisterCommunicableText("end.detail.scarlet.extra");
        Blocked = preprocessor.RegisterCommunicableText("end.detail.scarlet.blocked");
        BlockedByGauge = preprocessor.RegisterCommunicableText("end.detail.scarlet.blocked.gauge");
    }
}
