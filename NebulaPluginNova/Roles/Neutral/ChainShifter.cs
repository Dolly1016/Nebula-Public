using Nebula.Roles.Complex;
using Virial;
using Virial.Assignable;
using Virial.Media.Presentations;
using Virial.Components;
using Virial.Configuration;
using Virial.Events.Game;
using Virial.Events.Game.Meeting;
using Virial.Events.Player;
using Virial.Game;

namespace Nebula.Roles.Neutral;

[NebulaRPCHolder]
public class ChainShifter : DefinedRoleTemplate, HasCitation, DefinedRole, IAssignableDocument
{
    static readonly public RoleTeam MyTeam = NebulaAPI.Preprocessor!.CreateTeam("teams.chainShifter", new(115, 115, 115), TeamRevealType.OnlyMe);

    private ChainShifter() : base("chainShifter", MyTeam.Color, RoleCategory.NeutralRole, MyTeam, [VentConfiguration, ShiftCoolDown, CanCallEmergencyMeetingOption]) { }

    Citation? HasCitation.Citation => Citations.TheOtherRolesGM;
    RuntimeRole RuntimeAssignableGenerator<RuntimeRole>.CreateInstance(GamePlayer player, int[] arguments) => new Instance(player);

    static private IVentConfiguration VentConfiguration = NebulaAPI.Configurations.NeutralVentConfiguration("role.chainShifter.vent", true);
    static private FloatConfiguration ShiftCoolDown = NebulaAPI.Configurations.Configuration("options.role.chainShifter.shiftCoolDown", (5f, 60f, 5f), 15f, FloatConfigurationDecorator.Second);
    static private BoolConfiguration CanCallEmergencyMeetingOption = NebulaAPI.Configurations.Configuration("options.role.chainShifter.canCallEmergencyMeeting", true);

    static public ChainShifter MyRole = new ChainShifter();

    static private GameStatsEntry StatsShift = NebulaAPI.CreateStatsEntry("stats.chainShifter.shift", GameStatsCategory.Roles, MyRole);
    bool IGuessed.CanBeGuessDefault => false;

    bool IAssignableDocument.HasTips => true;
    IEnumerable<AssignableDocumentTip>? IAssignableDocument.GetTips() => [("role.chainShifter.tips.shiftCondition", ShiftConditionPresentation(), 2.53f)];

    private enum ShiftScenario { Success, ShifterDead, TargetDead, ShifterDiesAfterMeetingStart }

    /// <summary>
    /// 役職の交換が成立する場合、チェインシフターが死亡している場合、相手が死亡している場合を順に再生します。
    /// 各場面は同期段階を4つずつ使います。(開始, 会議開始, 会議終了, 右端に到着)
    /// </summary>
    static private Presentation ShiftConditionPresentation()
    {
        const int ShifterColor = 7;
        const int TargetColor = 1;
        const float CrewSize = 0.75f;
        const float StartX = -2.2f, MeetingStartX = -0.95f, MeetingEndX = 0.35f, EndX = 1.65f;
        const float CaptionTopY = 0.95f, ShifterY = 0.3f, TargetY = -0.5f, LabelOffset = 0.3f, CaptionBottomY = -0.95f;
        const float RunDuration = 1.2f, HoldDuration = 1.2f, SwapDuration = 0.6f, EndHoldDuration = 1.5f, FadeDuration = 0.3f;
        string Translate(string key) => Language.Translate("role.chainShifter.tips.shiftCondition." + key);

        Virial.Color captionColor = new(0.8f, 0.8f, 0.8f);
        Virial.Color aliveColor = new(0.4f, 1f, 0.4f);
        Virial.Color deadColor = new(1f, 0.35f, 0.35f);
        string shifterName = (MyRole as DefinedRole).DisplayColoredName;
        ShiftScenario[] scenarios = [ShiftScenario.Success, ShiftScenario.ShifterDead, ShiftScenario.TargetDead, ShiftScenario.ShifterDiesAfterMeetingStart];
        string CaptionKey(ShiftScenario scenario) => scenario switch
        {
            ShiftScenario.ShifterDead => "caption.shifterDead",
            ShiftScenario.TargetDead => "caption.targetDead",
            ShiftScenario.ShifterDiesAfterMeetingStart => "caption.shifterDiesAfterMeetingStart",
            _ => "caption.success"
        };

        var library = NebulaAPI.GUI.Presentation;
        var p = library.Create(new(5.55f, 2.3f), loopInterval: 0.5f);

        //全場面で共通の表示
        p.Add(library.Rectangle(new(MeetingStartX, -0.05f), new(0.03f, 1.6f), new(1f, 1f, 1f, 0.25f)));
        p.Add(library.Rectangle(new(MeetingEndX, -0.05f), new(0.03f, 1.6f), new(1f, 1f, 1f, 0.25f)));
        var meetingStartCaption = p.Add(library.Text(Translate("meetingStart"), new(MeetingStartX, CaptionBottomY), 1.3f, captionColor));
        var meetingEndCaption = p.Add(library.Text(Translate("meetingEnd"), new(MeetingEndX, CaptionBottomY), 1.3f, captionColor));
        var topCaption = p.Add(library.WrappedText(Translate(CaptionKey(scenarios[0])), new(0f, CaptionTopY), 4.8f, 1.2f));

        for (int index = 0; index < scenarios.Length; index++)
        {
            var scenario = scenarios[index];
            int stage = index * 4;
            bool shifterAliveAtStart = scenario != ShiftScenario.ShifterDead;
            bool targetAliveAtEnd = scenario != ShiftScenario.TargetDead;
            bool shifted = shifterAliveAtStart && targetAliveAtEnd;

            meetingStartCaption.Sync(stage + 1).ScaleTo(1.25f, 0.15f, Easing.Out).ScaleTo(1f, 0.15f);
            meetingEndCaption.Sync(stage + 2).ScaleTo(1.25f, 0.15f, Easing.Out).ScaleTo(1f, 0.15f);
            if (stage > 0) topCaption.Sync(stage).Hide().SetText(Translate(CaptionKey(scenario))).FadeIn(FadeDuration);

            //場面の開始時に現れる。最初の場面は初めから表示しておく。
            T Begin<T>(T element) where T : PresentationElement => stage > 0 ? element.Hidden().Sync(stage).FadeIn(FadeDuration) : element;
            //最後の場面の締めくくりで消え、次の場面の開始を待たせる。
            void End(PresentationElement element)
            {
                element.Cursor = new(stage + 3, SwapDuration + EndHoldDuration);
                element.FadeOut(FadeDuration).Sync(stage + 4);
            }

            //クルーと役職名を同じ経路で動かす。dieAtStageの区間の途中で死亡する。
            void Row(int colorId, float y, string label, int? dieAtStage, Virial.Compat.Vector2 swappedLabelPosition)
            {
                var crew = Begin(p.Add(library.Crew(colorId, new(StartX, y), CrewSize))).Wait(0.2f);
                var text = Begin(p.Add(library.Text(label, new(StartX, y + LabelOffset), 1.2f))).Wait(0.2f);

                void Segment(int segmentStage, float toX)
                {
                    if (dieAtStage == segmentStage)
                    {
                        float midX = (crew.Position.LastValue.x + toX) * 0.5f;
                        crew.RunTo(new(midX, y), RunDuration * 0.5f).Die(true).RunTo(new(toX, y), RunDuration * 0.5f);
                        text.MoveTo(new(midX, y + LabelOffset), RunDuration * 0.5f, Easing.Linear).MoveTo(new(toX, y + LabelOffset), RunDuration * 0.5f, Easing.Linear);
                    }
                    else
                    {
                        crew.RunTo(new(toX, y), RunDuration);
                        text.MoveTo(new(toX, y + LabelOffset), RunDuration, Easing.Linear);
                    }
                    crew.Sync(segmentStage).Wait(HoldDuration);
                    text.Sync(segmentStage).Wait(HoldDuration);
                }

                Segment(stage + 1, MeetingStartX);
                Segment(stage + 2, MeetingEndX);
                crew.RunTo(new(EndX, y), 0.8f).Sync(stage + 3);
                text.MoveTo(new(EndX, y + LabelOffset), 0.8f, Easing.Linear).Sync(stage + 3);
                if (shifted)
                {
                    text.MoveTo(swappedLabelPosition, SwapDuration);
                }
                else
                {
                    //入れ替わろうとして少し動き、ガクっと元の位置に戻される。
                    Virial.Compat.Vector2 origin = new(EndX, y + LabelOffset);
                    Virial.Compat.Vector2 blocked = new(origin.x, origin.y + (swappedLabelPosition.y - origin.y) * 0.12f);
                    text.MoveTo(blocked, 0.25f, Easing.Out).MoveTo(origin, 0.08f, Easing.In);
                }
                End(crew);
                End(text);
            }

            //各区切りでの生死
            void Status(int statusStage, float x, float y, bool alive)
            {
                p.Add(library.Text(Translate(alive ? "alive" : "dead"), new(x + 0.27f, y + 0.15f), 1.2f, alive ? aliveColor : deadColor))
                    .Hidden().Sync(statusStage).FadeIn(0.2f).Wait(HoldDuration - 0.4f).FadeOut(0.2f);
            }

            int? shifterDeathStage = scenario switch
            {
                ShiftScenario.ShifterDead => stage + 1,
                ShiftScenario.ShifterDiesAfterMeetingStart => stage + 2,
                _ => null
            };
            Row(ShifterColor, ShifterY, shifterName, shifterDeathStage, new(EndX, TargetY + LabelOffset));
            Row(TargetColor, TargetY, Translate("otherRole"), scenario == ShiftScenario.TargetDead ? stage + 2 : null, new(EndX, ShifterY + LabelOffset));
            Status(stage + 1, MeetingStartX, ShifterY, shifterAliveAtStart);
            Status(stage + 2, MeetingEndX, TargetY, targetAliveAtEnd);

            //会議開始・会議終了の時点で条件を満たしたか
            void ConditionMark(int markStage, TextElement caption, bool satisfied)
            {
                var mark = p.Add(library.Mark(satisfied ? MarkType.Check : MarkType.Cross, new(0.08f, 0.02f), 2.2f, satisfied ? aliveColor : deadColor)).AttachTo(caption, ElementCorner.TopRight).Hidden()
                    .Sync(markStage).Show().ScaleTo(1.3f, 0.15f, Easing.Out).ScaleTo(1f, 0.15f);

                //結果を示すときに、交換されるなら両方の✓を、交換されないなら×を再び膨らませる。
                if (shifted || !satisfied)
                {
                    mark.Cursor = new(stage + 2, HoldDuration);
                    mark.ScaleTo(1.4f, 0.15f, Easing.Out).ScaleTo(1f, 0.2f);
                }
                End(mark);
            }
            ConditionMark(stage + 1, meetingStartCaption, shifterAliveAtStart);
            ConditionMark(stage + 2, meetingEndCaption, targetAliveAtEnd);

            var result = p.Add(library.Text(Translate(shifted ? "swap" : "noSwap"), new(EndX, CaptionBottomY), 1.3f, shifted ? Virial.Color.White : deadColor)).Hidden().Sync(stage + 2).Wait(HoldDuration).FadeIn(FadeDuration);
            End(result);
        }

        return p;
    }


    public class Instance : RuntimeVentRoleTemplate, RuntimeRole
    {
        public override DefinedRole Role => MyRole;

        private Modules.ScriptComponents.ModAbilityButtonImpl? chainShiftButton = null;

        static private Image buttonSprite = SpriteLoader.FromResource("Nebula.Resources.Buttons.ChainShiftButton.png", 115f);
        
        public Instance(GamePlayer player) : base(player, VentConfiguration)
        {
        }

        private GamePlayer? shiftTarget = null;
        private bool canExecuteShift = false;

        public override void OnActivated()
        {
            if (AmOwner)
            {
                PoolablePlayer? shiftIcon = null;

                var playerTracker = NebulaAPI.Modules.PlayerTracker(this, MyPlayer);

                var chainShiftButton =NebulaAPI.Modules.AbilityButton(this, MyPlayer, Virial.Compat.VirtualKeyInput.Ability,
                    ShiftCoolDown, "shift", buttonSprite,
                    _ => playerTracker.CurrentTarget != null && shiftTarget == null);
                chainShiftButton.OnClick = (button) => {
                    shiftTarget = playerTracker.CurrentTarget;
                    shiftIcon = (chainShiftButton as ModAbilityButtonImpl)?.GeneratePlayerIcon(shiftTarget);
                    RpcCheckShift.Invoke((MyPlayer, shiftTarget!));
                };
                GameOperatorManager.Instance?.Subscribe<MeetingStartEvent>(ev =>
                {
                    if (shiftIcon) GameObject.Destroy(shiftIcon!.gameObject);
                    shiftIcon = null;
                }, this);
            }
        }

        //会議開始時に生きていればシフトは実行されうる
        [Local]
        void OnMeetingStart(MeetingStartEvent ev)
        {
            //自身が生存しかつ、シフトリストに登録されていて、相手がチェインシフターではない
            canExecuteShift = !MyPlayer.IsDead && currentTargetList.Any(entry => entry.shifter.AmOwner) && shiftTarget?.Role.Role != ChainShifter.MyRole;
        }


        [Local]
        void OnMeetingPreEnd(MeetingPreEndEvent ev)
        {
            ev.PushCoroutine(CoMeetingEnd());
            IEnumerator CoMeetingEnd()
            {
                if (!canExecuteShift) yield break;
                if (shiftTarget == null) yield break;
                if (!(shiftTarget.VanillaPlayer)) yield break;
                if (MyPlayer.PlayerState == PlayerState.Misguessed) yield break;//推察失敗時に限り、役職交換をキャンセルする。

                var player = shiftTarget;

                //会議終了時に死亡している相手とはシフトできない
                if (player == null || player.IsDead) yield break;

                int[] targetArgument = [];
                var targetRole = player.Role.Role;
                int targetGuess = -1;
                yield return player.Unbox().CoGetRoleArgument((args) => targetArgument = args);
                yield return player.Unbox().CoGetLeftGuess((guess) => targetGuess = guess);

                int myGuess = MyPlayer.TryGetModifier<GuesserModifier.Instance>(out var guesser) ? guesser.LeftGuess : -1;

                bool targetMJailer = player.TryGetModifier<Impostor.JailerModifier.Instance>(out _);
                bool myMJailer = MyPlayer.TryGetModifier<Impostor.JailerModifier.Instance>(out _);

                
                bool targetNighty = player.TryGetModifier<Modifier.Nighty.Instance>(out _);
                

                using (RPCRouter.CreateSection("ChainShift"))
                {
                    //タスクに関する書き換え
                    int leftCrewmateTask = 0;
                    int leftQuota = 0;
                    if (shiftTarget.Tasks.IsCrewmateTask && shiftTarget.Tasks.HasExecutableTasks)
                    {
                        leftCrewmateTask = Mathn.Max(0, shiftTarget.Tasks.CurrentTasks - shiftTarget.Tasks.CurrentCompleted);
                        leftQuota = Mathn.Max(0, shiftTarget.Tasks.Quota - shiftTarget.Tasks.TotalCompleted);
                    }

                    if (leftCrewmateTask > 0)
                    {
                        var gameOptions = AmongUsLLImpl.CurrentGameOptionsInstance;
                        int commonTasks = gameOptions.GetInt(AmongUs.GameOptions.Int32OptionNames.NumCommonTasks);
                        int shortTasks = gameOptions.GetInt(AmongUs.GameOptions.Int32OptionNames.NumShortTasks);
                        int longTasks = gameOptions.GetInt(AmongUs.GameOptions.Int32OptionNames.NumLongTasks);
                        float longWeight = (float)longTasks / (float)(commonTasks + shortTasks + longTasks);
                        float commonWeight = (float)commonTasks / (float)(commonTasks + shortTasks + longTasks);

                        int actualLongTasks = (int)((float)System.Random.Shared.NextDouble() * longWeight * leftCrewmateTask);
                        int actualcommonTasks = (int)((float)System.Random.Shared.NextDouble() * commonWeight * leftCrewmateTask);

                        MyPlayer.Tasks.Unbox().ReplaceTasksAndRecompute(leftCrewmateTask - actualLongTasks - actualcommonTasks, actualLongTasks, actualcommonTasks);
                        MyPlayer.Tasks.Unbox().BecomeToCrewmate();
                        MyPlayer.Tasks.Unbox().ReplaceTasks(leftCrewmateTask, leftQuota - leftCrewmateTask);
                    }
                    else
                    {
                        MyPlayer.Tasks.Unbox().ReleaseAllTaskState();
                    }

                    //タスクを整えたうえで役職を変更する
                    MyPlayer.SetRole(targetRole, targetArgument);
                    player.SetRole(MyRole, null);

                    PlayerExtension.SendRoleSwapping(MyPlayer, player, MyRole, PlayerRoleSwapEvent.SwapType.Swap);
                    PlayerExtension.SendRoleSwapping(player, MyPlayer, targetRole, PlayerRoleSwapEvent.SwapType.Swap);

                    if (targetGuess != -1) player.RemoveModifier(GuesserModifier.MyRole);
                    if (myGuess != -1) MyPlayer.RemoveModifier(GuesserModifier.MyRole);

                    if (myGuess != -1) player.AddModifier(GuesserModifier.MyRole, new int[] { myGuess });
                    if (targetGuess != -1) MyPlayer.AddModifier(GuesserModifier.MyRole, new int[] { targetGuess });

                    if(myMJailer != targetMJailer)
                    {
                        if (myMJailer)
                        {
                            MyPlayer.RemoveModifier(Impostor.JailerModifier.MyRole);
                            player.AddModifier(Impostor.JailerModifier.MyRole, []);
                        }
                        else
                        {
                            MyPlayer.AddModifier(Impostor.JailerModifier.MyRole, []);
                            player.RemoveModifier(Impostor.JailerModifier.MyRole);
                        }
                    }

                    if (targetNighty)
                    {
                        MyPlayer.AddModifier(Modifier.Nighty.MyRole, []);
                        player.RemoveModifier(Modifier.Nighty.MyRole);
                    }
                    
                    new NebulaRPCInvoker(() => MyPlayer.Unbox().UpdateTaskState()).InvokeSingle();
                }

                //会議終了からすぐにゲームが終了すればよい
                new AchievementToken<float>("chainShifter.challenge", Time.time, (val, _) => Time.time - val < 15f && NebulaGameManager.Instance.EndState.Winners.Test(MyPlayer));
                StatsShift.Progress();

                yield return new WaitForSeconds(0.2f);

                yield break;
            }
        }

        void OnMeetingEnd(MeetingEndEvent ev)
        {
            shiftTarget = null;
            currentTargetList.Clear();
        }


        [OnlyMyPlayer]
        void OnMurdered(PlayerMurderedEvent ev)
        {
            if (ev.Murderer.AmOwner) new StaticAchievementToken("chainShifter.common1");
        }

        [Local]
        void OnGameEnd(GameEndEvent ev) => new StaticAchievementToken("chainShifter.another1");
        

        bool RuntimeAssignable.CanCallEmergencyMeeting => CanCallEmergencyMeetingOption;
    }

    static private List<(GamePlayer shifter, GamePlayer target)> currentTargetList = [];
    static private RemoteProcess<(GamePlayer shifter, GamePlayer target)> RpcFixShift = new("FixShift", (message, _) => currentTargetList.Add(message));
    static private RemoteProcess<(GamePlayer shifter, GamePlayer target)> RpcCheckShift = new("CheckShift", (message, _) =>
    {
        if (!AmongUsClient.Instance.AmHost) return;
        if (currentTargetList.Any(entry => entry.target == message.target)) return;

        RpcFixShift.Invoke(message);
    });
}
