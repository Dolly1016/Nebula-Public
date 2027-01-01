using Il2CppInterop.Runtime.Injection;
using Il2CppSystem;
using Nebula.Modules.Cosmetics;
using Nebula.Modules.GUIWidget;
using Nebula.Player;
using Nebula.Roles.MapLayer;
using Virial;
using Virial.Assignable;
using Virial.Components;
using Virial.Configuration;
using Virial.Events.Game;
using Virial.Events.Game.Meeting;
using Virial.Events.Game.Minimap;
using Virial.Events.Player;
using Virial.Game;
using static Nebula.Roles.Crewmate.Doppelganger;
using static Virial.Game.OutfitDefinition;

namespace Nebula.Roles.Impostor;

internal class Sculptor : DefinedSingleAbilityRoleTemplate<Sculptor.Ability>, DefinedRole, IAssignableDocument
{
    private Sculptor() : base("sculptor", VColor.ImpostorColor, RoleCategory.ImpostorRole, Impostor.MyTeam, [CreateCoolDownOption, StayDurationOption, DecoyDetectionRadiusOption]) {
        GameActionTypes.SculptorAction = new("sculptor.summon", this, isPlacementAction: true);
    }

    static private FloatConfiguration CreateCoolDownOption = NebulaAPI.Configurations.Configuration("options.role.sculptor.createCoolDown", (0f, 60f, 2.5f), 20f, FloatConfigurationDecorator.Second);
    static private FloatConfiguration StayDurationOption = NebulaAPI.Configurations.Configuration("options.role.sculptor.stayDurationAfterMoving", (0f, 40f, 2.5f), 10f, FloatConfigurationDecorator.Second);
    static internal readonly FloatConfiguration DecoyDetectionRadiusOption = NebulaAPI.Configurations.Configuration("options.role.sculptor.detectionRadius", (0f, 10f, 0.25f), 3f, FloatConfigurationDecorator.Ratio);
    //static private BoolConfiguration LoseSampleOnMeetingOption = NebulaAPI.Configurations.Configuration("options.role.sculptor.loseSampleOnMeeting", false);

    public class SculptorMapLayer : FakePlayerMapLayer
    {
        static SculptorMapLayer() => ClassInjector.RegisterTypeInIl2Cpp<SculptorMapLayer>();
        private Ability myAbility = null!;
        public void InjectAbility(Ability ability) => myAbility = ability;
        protected override void OnClick(Vector2 worldPos, Vector2 minimapPos)
        {
            if (!myAbility.CanCreateDecoy || !myAbility.MyPlayer.CanMove) return;
            if (!myAbility.TrySummonDecoy(worldPos)) return;

            myAbility.StartCreateCooldown();
            if (CreateCoolDownOption > 5f) MapBehaviour.Instance.Close();
        }


        protected override void OnDisable()
        {
            base.OnDisable();
            Resources.UnloadUnusedAssets();
        }
    }

    public override Ability CreateAbility(GamePlayer player, int[] arguments) => new Ability(player, arguments.GetAsBool(0));
    AbilityAssignmentStatus DefinedRole.AssignmentStatus => AbilityAssignmentStatus.KillersSide;
    static public Sculptor MyRole = new Sculptor();
    static private GameStatsEntry StatsCreate = NebulaAPI.CreateStatsEntry("stats.sculptor.create", GameStatsCategory.Roles, MyRole);

    MultipleAssignmentType DefinedRole.MultipleAssignment => MultipleAssignmentType.AsUniqueMapAbility;

    bool IAssignableDocument.HasTips => true;
    bool IAssignableDocument.HasAbility => true;
    IEnumerable<AssignableDocumentImage> IAssignableDocument.GetDocumentImages()
    {
        yield return new(Morphing.Ability.SampleButtonSprite, "role.sculptor.ability.select");
        yield return new(mapButtonSprite, "role.sculptor.ability.map");
    }

    static private Image mapButtonSprite = SpriteLoader.FromResource("Nebula.Resources.Buttons.DecoyMapImpostorButton.png", 115f);
    public class Ability : AbstractPlayerUsurpableAbility, IPlayerAbility
    {
        private GamePlayer? selectedPlayer = null;
        private GamePlayer SelectedPlayer => selectedPlayer ?? MyPlayer;
        private PoolablePlayer? selectedIcon = null;
        private MetaScreen? selectWindow = null;

        int[] IPlayerAbility.AbilityArguments => [IsUsurped.AsInt()];
        ModAbilityButton mapButton = null!;
        public bool CanCreateDecoy => !mapButton.CoolDownTimer!.IsProgressing;
        public void StartCreateCooldown() => mapButton.StartCoolDown();
        public Ability(GamePlayer player, bool isUsurped) : base(player, isUsurped)
        {
            if (AmOwner)
            {
                var selectButton = NebulaAPI.Modules.AbilityButton(this, MyPlayer, Virial.Compat.VirtualKeyInput.Ability, "sculptor.select",
                    0f, "sculptor.select", Morphing.Ability.SampleButtonSprite).SetAsUsurpableButton(this);
                selectButton.OnClick = _ => OpenSelectWindow();

                mapButton = NebulaAPI.Modules.AbilityButton(this, MyPlayer, Virial.Compat.VirtualKeyInput.SecondaryAbility, null,
                   CreateCoolDownOption, "sculptor.command", mapButtonSprite).SetAsUsurpableButton(this);
                mapButton.OnClick = (button) =>
                {
                    HudManager.Instance.ToggleMapVisible(new MapOptions() { AllowMovementWhileMapOpen = true, Mode = MapOptions.Modes.Normal, ShowLivePlayerPosition = true });
                };
                UpdateSelectedIcon();
            }
        }

        private void OpenSelectWindow()
        {
            CloseSelectWindow();
            selectWindow = PlayerSelectWindow.Open([MyPlayer, .. GamePlayer.AllPlayers.Where(p => !p.AmOwner)], SelectedPlayer, player =>
            {
                selectedPlayer = player;
                UpdateSelectedIcon();
            });
            this.BindGameObject(selectWindow.transform.parent.gameObject);
        }

        private void CloseSelectWindow()
        {
            if (selectWindow.AsBoolFast()) selectWindow!.CloseScreen();
            selectWindow = null;
        }

        private void UpdateSelectedIcon()
        {
            if (selectedIcon.AsBoolFast()) GameObject.Destroy(selectedIcon!.gameObject);
            selectedIcon = (mapButton as ModAbilityButtonImpl)!.GeneratePlayerIcon(SelectedPlayer);
        }

        [Local]
        void OnUpdate(GameUpdateEvent ev)
        {
            if (selectWindow.AsBoolFast() && (IsUsurped || MyPlayer.IsDead || MeetingHud.Instance.AsBoolFast())) CloseSelectWindow();
        }

        SculptorMapLayer? mapLayer = null;
        ShowPlayersMapLayer? mapCountLayer = null;

        [Local]
        void OnOpenMap(AbstractMapOpenEvent ev)
        {
            if (ev is MapOpenNormalEvent && !IsUsurped && !MeetingHud.Instance.AsBoolFast() && !MyPlayer.IsDead)
            {
                if (!mapLayer.AsBoolFast())
                {
                    mapLayer = UnityHelper.CreateObject<SculptorMapLayer>("SculptorLayer", MapBehaviour.Instance.transform, new(0, 0, -1f));
                    this.BindGameObject(mapLayer.gameObject);
                    mapLayer.InjectAbility(this);
                }
                mapLayer!.gameObject.SetActive(true);
            }
            else
            {
                if (mapLayer.AsBoolFast()) mapLayer!.gameObject.SetActive(false);
            }

            if (ev is not MapOpenAdminEvent && !IsUsurped && !MeetingHud.Instance.AsBoolFast() && !MyPlayer.IsDead)
            {
                if (!mapCountLayer.AsBoolFast())
                {
                    mapCountLayer = UnityHelper.CreateObject<ShowPlayersMapLayer>("SculptorCountLayer", MapBehaviour.Instance.transform, new(0, 0, -1f));
                    this.BindGameObject(mapCountLayer.gameObject);
                    mapCountLayer.SetUp(p => !p.AmOwner && myDecoysLocal.Any(d => d.IsActive && p.Position.Distance(d.Position) < DecoyDetectionRadiusOption), null);
                }
                mapCountLayer!.gameObject.SetActive(true);
            }
            else
            {
                if (mapCountLayer.AsBoolFast()) mapCountLayer!.gameObject.SetActive(false);
            }
        }

        HashSet<IFakePlayer> myDecoysLocal = [];

        [Local]
        void OnInteract(PlayerInteractionFailedForMyFakePlayerEvent ev)
        {
            if (myDecoysLocal.Contains(ev.Target)) DespawnDecoy(ev.Target, true);
        }

        [Local]
        void OnTryMurder(PlayerKillFakePlayerEvent ev)
        {
            if (myDecoysLocal.Contains(ev.Target)) new StaticAchievementToken("sculptor.common1");
        }

        void OnMeetingStart(MeetingStartEvent ev)
        {
            myDecoysLocal.ToArray().Do(d => DespawnDecoy(d, false));
        }

        private int DecoyOriginalMask = 0;

        internal bool TrySummonDecoy(Vector2 to)
        {
            var path = NavVerticesHelpers.CalcPath(MyPlayer.TruePosition, to);
            if (path == null) return false;

            var decoy = FakePlayerController.SpawnSyncFakePlayer(SelectedPlayer, new(MyPlayer.Position, KillCharacteristics.Disappear, true, true, false, null, new(SelectedPlayer.DefaultOutfit, "SculptorDecoy", OutfitPriority.FakeSpecialOutfit, true), SculptorFakePlayerDetails.Reason)).BindLifespan(this);
            myDecoysLocal.Add(decoy);
            if (myDecoysLocal.Count(d => d.IsActive) > GamePlayer.AllPlayers.Count(p => !p.IsDead)) new StaticAchievementToken("sculptor.common3");
            NebulaManager.Instance.StartCoroutine(
                   ManagedEffects.Sequence(
                       NavVerticesHelpers.WalkPath(path.Path, path.StopCond, decoy.Logics),
                       ManagedEffects.Wait(StayDurationOption),
                       ManagedEffects.Action(()=>DespawnDecoy(decoy, true))
                       ).WrapToIl2Cpp()
                   );
            StatsCreate.Progress();
            DecoyOriginalMask |= 1 << SelectedPlayer.PlayerId;
            NebulaGameManager.Instance?.RpcDoGameAction(MyPlayer, MyPlayer.Position, GameActionTypes.SculptorAction);
            return true;
        }
        [Local]
        void OnExiled(PlayerExiledEvent ev)
        {
            if (((1 << ev.Player.PlayerId) & DecoyOriginalMask) != 0 && MyPlayer.CanKill(ev.Player)) new StaticAchievementToken("sculptor.challenge");
        }

        [Local]
        void OnStartTaskPhase(TaskPhaseRestartEvent ev) => DecoyOriginalMask = 0;

        internal void DespawnDecoy(IFakePlayer decoy, bool withEffect)
        {
            if (decoy.IsActive)
            {
                using (RPCRouter.CreateSection("DoppelgangerSwap"))
                {
                    if (withEffect) Crewmate.Doppelganger.Ability.RpcPlayerDespawnEffect.Invoke(decoy);
                    decoy.Release();

                }
            }
            myDecoysLocal.Remove(decoy);
        }
    }
}

[Virial.Attributes.NebulaPreprocess(Virial.Attributes.PreprocessPhase.PostRoles)]
file static class SculptorFakePlayerDetails
{
    static internal Virial.Text.CommunicableTextTag Reason = null!;

    static void Preprocess(Virial.Runtime.NebulaPreprocessor preprocessor)
    {
        Reason = preprocessor.RegisterCommunicableText("fakePlayer.sculptor");
    }
}
