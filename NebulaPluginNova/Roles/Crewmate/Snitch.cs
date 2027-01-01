using Nebula.Roles.Abilities;
using Nebula.Roles.Complex;
using Nebula.Roles.MapLayer;
using Virial;
using Virial.Assignable;
using Virial.Configuration;
using Virial.Events.Game;
using Virial.Events.Game.Meeting;
using Virial.Events.Game.Minimap;
using Virial.Events.Player;
using Virial.Game;
using Virial.Media;
using Virial.Text;

namespace Nebula.Roles.Crewmate;

public class Snitch : DefinedRoleTemplate, HasCitation, DefinedRole, IAssignableDocument
{
    private Snitch() : base("snitch", new(184, 251, 79), RoleCategory.CrewmateRole, Crewmate.MyTeam, [TargetOption, LoseGuesserOption,
        new GroupConfiguration("options.role.snitch.group.display", [DisplayMethodOption, TargetArrowUpdateIntervalOption], new VColor(184, 251, 79).ToUnityColor().RGBMultiplied(0.65f)),
        new GroupConfiguration("options.role.snitch.group.reveal", [LeftQuotaToBeRevealedOption, TargetMadmateOption, ShowArrowOption, ArrowUpdateIntervalOption, ChangeNameOption], new VColor(184, 251, 79).ToUnityColor().RGBMultiplied(0.65f))])
    {
    }
    Citation? HasCitation.Citation => Citations.TheOtherRoles;

    RuntimeRole RuntimeAssignableGenerator<RuntimeRole>.CreateInstance(GamePlayer player, int[] arguments) => new Instance(player);

    static private readonly ValueConfiguration<int> DisplayMethodOption = NebulaAPI.Configurations.Configuration("options.role.snitch.displayMethod", ["options.role.snitch.displayMethod.minimap", "options.role.snitch.displayMethod.arrow"], 0);
    static private readonly FloatConfiguration TargetArrowUpdateIntervalOption = NebulaAPI.Configurations.Configuration("options.role.snitch.targetArrowUpdateInterval", (0f, 30f, 2.5f), 0f, FloatConfigurationDecorator.Second, () => DisplayMethodOption.GetValue() == 1);
    static private readonly IntegerConfiguration LeftQuotaToBeRevealedOption = NebulaAPI.Configurations.Configuration("options.role.snitch.leftQuotaToBeRevealed", (0, 15), 5);
    static private readonly ValueConfiguration<int> TargetOption = NebulaAPI.Configurations.Configuration("options.role.snitch.target", ["options.role.snitch.target.nonCrewmate", "options.role.snitch.target.killer"], 0);
    static private readonly BoolConfiguration TargetMadmateOption = NebulaAPI.Configurations.Configuration("options.role.snitch.targetMadmate", false);
    static private readonly BoolConfiguration ShowArrowOption = NebulaAPI.Configurations.Configuration("options.role.snitch.showArrow", false);
    static private readonly FloatConfiguration ArrowUpdateIntervalOption = NebulaAPI.Configurations.Configuration("options.role.snitch.arrowUpdateInterval", (0f, 30f, 2.5f), 10f, FloatConfigurationDecorator.Second, () => ShowArrowOption);
    static private readonly BoolConfiguration ChangeNameOption = NebulaAPI.Configurations.Configuration("options.role.snitch.changeName", false);
    static private readonly BoolConfiguration LoseGuesserOption = NebulaAPI.Configurations.Configuration("options.role.snitch.loseGuesser", false);

    static private bool UsesArrow => DisplayMethodOption.GetValue() == 1;

    static public readonly Snitch MyRole = new();

    bool IAssignableDocument.HasAbility => true;

    IEnumerable<AssignableDocumentReplacement> IAssignableDocument.GetDocumentReplacements()
    {
        yield return new("%NUM%", LeftQuotaToBeRevealedOption.GetValue().ToString());
        yield return new("%METHOD%", Language.Translate(UsesArrow ? "options.role.snitch.displayMethod.arrow" : "options.role.snitch.displayMethod.minimap"));
        yield return new("%TARGET%", Language.Translate(TargetOption.GetValue() == 0 ? "options.role.snitch.target.nonCrewmate" : "options.role.snitch.target.killer"));
    }

    static private bool IsTarget(GamePlayer player)
    {
        if (player.IsMadmate) return false;
        return TargetOption.GetValue() == 0 ? !player.IsCrewmate : player.IsKiller;
    }

    static private bool IsRevealedTo(GamePlayer player) => player.IsMadmate ? TargetMadmateOption : IsTarget(player);

    public class Instance : RuntimeAssignableTemplate, RuntimeRole
    {
        DefinedRole RuntimeRole.Role => MyRole;

        private bool isRevealed = false;
        private GameObject? meetingIcon = null;
        private TrackingArrowAbility? arrow = null;

        private bool HasAchievedQuota => MyPlayer.Tasks.Quota > 0 && MyPlayer.Tasks.IsAchievedQuota;

        public Instance(GamePlayer player) : base(player)
        {
        }

        void RuntimeAssignable.OnActivated() { }

        void OnUpdate(GameUpdateEvent ev)
        {
            CheckReveal();
            UpdateArrow();
        }

        private void UpdateArrow()
        {
            bool showArrow = ShowArrowOption && isRevealed && !MyPlayer.IsDead && CanKnowSnitch;
            if (showArrow == (arrow != null)) return;

            if (showArrow)
            {
                arrow = new TrackingArrowAbility(MyPlayer, ArrowUpdateIntervalOption, MyRole.RoleColor, false).Register(this);
            }
            else
            {
                arrow!.Release();
                arrow = null;
            }
        }

        private void CheckReveal()
        {
            if (isRevealed || MyPlayer.IsDead) return;

            var tasks = MyPlayer.Tasks;
            if (tasks.Quota <= 0 || tasks.Quota - tasks.TotalCompleted > LeftQuotaToBeRevealedOption) return;

            isRevealed = true;
            if (CanKnowSnitch) NebulaAPI.CurrentGame?.GetModule<BottomTextHolder>()?.Show(GetNotice("role.snitch.notice.alive"));
        }

        [OnlyMyPlayer]
        void DecorateSnitchName(PlayerDecorateNameEvent ev)
        {
            if (ChangeNameOption && isRevealed && CanKnowSnitch) ev.Color = MyRole.RoleColor;
        }

        private readonly Dictionary<byte, TrackingArrowAbility> targetArrows = [];

        [Local]
        void UpdateTargetArrows(GameUpdateEvent ev)
        {
            if (!UsesArrow) return;

            bool canShow = HasAchievedQuota && !MyPlayer.IsDead;
            foreach (var p in GamePlayer.AllPlayers)
            {
                bool show = canShow && !p.AmOwner && !p.IsDead && IsTarget(p);
                if (show == targetArrows.TryGetValue(p.PlayerId, out var targetArrow)) continue;

                if (show)
                {
                    targetArrows[p.PlayerId] = new TrackingArrowAbility(p, TargetArrowUpdateIntervalOption, VColor.White, false, () => !p.IsInvisible && !p.Logic.InVent && !p.IsDived).Register(this);
                }
                else
                {
                    targetArrow!.Release();
                    targetArrows.Remove(p.PlayerId);
                }
            }
        }

        [Local]
        void CheckGuesser(GameUpdateEvent ev)
        {
            if (LoseGuesserOption && HasAchievedQuota && MyPlayer.Modifiers.Any(m => m.Modifier == GuesserModifier.MyRole)) MyPlayer.RemoveModifier(GuesserModifier.MyRole);
        }

        private bool CanKnowSnitch => !AmOwner && GamePlayer.LocalPlayer is { IsDead: false } localPlayer && IsRevealedTo(localPlayer);

        static private string GetNotice(string key)
        {
            DefinedRole role = MyRole;
            return Language.Translate(key).Replace("%ROLE%", role.GetRoleIconTag() + role.DisplayColoredName.Bold());
        }

        void OnMeetingStart(MeetingStartEvent ev)
        {
            meetingIcon = null;
            if (ChangeNameOption || !isRevealed || MyPlayer.IsDead || !CanKnowSnitch) return;

            meetingIcon = NebulaAPI.CurrentGame?.GetModule<MeetingOverlayHolder>()?.RegisterOnceOverlay(() => GUI.API.VerticalHolder(GUIAlignment.Left,
                GUI.API.LocalizedText(GUIAlignment.Left, AttributeAsset.OverlayTitle, "role.snitch.notice.title"),
                GUI.API.RawText(GUIAlignment.Left, AttributeAsset.OverlayContent, GetNotice("role.snitch.notice.meeting"))
            ), MeetingOverlayHolder.IconsSprite[10], MyRole.RoleColor);
        }

        [OnlyMyPlayer]
        void OnDead(PlayerDieOrDisconnectEvent ev)
        {
            if (meetingIcon.AsBoolFast()) meetingIcon!.SetActive(false);
        }

        ShowPlayersMapLayer? mapLayer = null;

        [Local]
        void OnOpenMap(AbstractMapOpenEvent ev)
        {
            if (ev is not MapOpenAdminEvent && !UsesArrow && HasAchievedQuota && !MeetingHud.Instance.AsBoolFast() && !MyPlayer.IsDead)
            {
                if (!mapLayer.AsBoolFast())
                {
                    mapLayer = UnityHelper.CreateObject<ShowPlayersMapLayer>("SnitchLayer", MapBehaviour.Instance.transform, new(0, 0, -1f));
                    this.BindGameObject(mapLayer.gameObject);
                    mapLayer.SetUp(p => !MyPlayer.IsDead && p is GamePlayer player && IsTarget(player), null, new Color(0.55f, 0.55f, 0.55f));
                }
                mapLayer!.gameObject.SetActive(true);
            }
            else
            {
                if (mapLayer.AsBoolFast()) mapLayer!.gameObject.SetActive(false);
            }
        }
    }
}
