using Nebula.Modules.GUIWidget;
using Nebula.Roles.Complex;
using Virial;
using Virial.Assignable;
using Virial.Configuration;
using Virial.Events.Game;
using Virial.Game;
using Virial.Media;

namespace Nebula.Roles.Impostor;

[NebulaRPCHolder]
internal class Amalgam : DefinedRoleTemplate, DefinedRole, DefinedSingleAbilityRole<Amalgam.Ability>, ICustomAssignableStatus, IAssignableDocument
{
    private Amalgam() : base("amalgam", VColor.ImpostorColor, RoleCategory.ImpostorRole, Impostor.MyTeam, [MaxRolesOption, RandomAssignmentOption, NumOfRandomAssignmentOption, CanBeGuessedAsLoadedRolesOption, AmalgamBreakdownOption, RoleFilterOption])
    {
        ICustomAssignableStatus.Register(this);
    }

    Ability DefinedSingleAbilityRole<Amalgam.Ability>.CreateAbility(GamePlayer player, int[] arguments) => new(player, arguments.GetAsBool(0), arguments.Length > 1 ? arguments.Skip(1) : null);
    RuntimeRole RuntimeAssignableGenerator<RuntimeRole>.CreateInstance(Virial.Game.Player player, int[] arguments) => new Instance(player, arguments);
    AbilityAssignmentStatus DefinedRole.AssignmentStatus => AbilityAssignmentStatus.KillersSide;
    bool ICustomAssignableStatus.CanSpawn(DefinedAssignable assignable)
    {
        bool amSpawnable = (this as ISpawnable).CanSpawnInCurrentGame;
        if (assignable == this) return amSpawnable;
        bool amSpawnableInAnyForm = (this as DefinedRole).IsSpawnableInSomeForm();
        if (!amSpawnableInAnyForm) return false;
        if (assignable is DefinedRole role) return RoleFilterOption.Contains(role);
        return false;
    }

    static private readonly IntegerConfiguration MaxRolesOption = NebulaAPI.Configurations.Configuration("options.role.amalgam.maxRoles", (1, 16), 3);
    static private readonly BoolConfiguration CanBeGuessedAsLoadedRolesOption = NebulaAPI.Configurations.Configuration("options.role.amalgam.canBeGuessedAsLoadedRoles", true);
    static private readonly BoolConfiguration RandomAssignmentOption = NebulaAPI.Configurations.Configuration("options.role.amalgam.randomAssignment", false);
    static private readonly IntegerConfiguration NumOfRandomAssignmentOption = NebulaAPI.Configurations.Configuration("options.role.amalgam.numOfRandomAssignment", (0, 16), 2, () => RandomAssignmentOption, decorator: num => num == 0 ? Language.Translate("options.role.amalgam.numOfRandomAssignment.all") : num.ToString());
    static private readonly SimpleRoleFilterConfiguration RoleFilterOption = new("options.role.amalgam.abilityFilter") { RolePredicate = r => r.MultipleAssignment != MultipleAssignmentType.NotAllowed, ScrollerTag = "amalgamFilter", InvertOption = true, PreviewOnlySpawnableRoles = false };
    static private readonly BoolConfiguration AmalgamBreakdownOption = NebulaAPI.Configurations.Configuration("options.role.amalgam.breakdownAmalgam", false, () => RandomAssignmentOption);
    static public readonly Amalgam MyRole = new();
    static private readonly GameStatsEntry StatsFused = NebulaAPI.CreateStatsEntry("stats.amalgam.fused", GameStatsCategory.Roles, MyRole, annotation: GameStatsAnnotation.From2611);

    static Amalgam()
    {
        RoleFilterOption.SetCategorization(GetTabText, role => role.MultipleAssignment, [MultipleAssignmentType.AsUniqueKillAbility, MultipleAssignmentType.AsUniqueMapAbility, MultipleAssignmentType.Allowed]);
    }

    bool IAssignableDocument.HasTips => true;
    bool IAssignableDocument.HasAbility => true;
    IEnumerable<AssignableDocumentImage> IAssignableDocument.GetDocumentImages()
    {
        if (RandomAssignmentOption) yield break;
        yield return new(buttonSprite, "role.amalgam.ability.amalgam");
    }

    IEnumerable<AssignableDocumentReplacement> IAssignableDocument.GetDocumentReplacements()
    {
        string indent = Language.Translate("role.amalgam.tips.indent");
        var candRoles = Roles.AllRoles.Where(CheckAssignable).ToList();
        string GetRoles(MultipleAssignmentType type) => string.Join(",<br>" + indent, candRoles.Where(r => r.MultipleAssignment == type).Select(r => r.DisplayColoredName).Chunk(6).Select(group => string.Join(", ", group)));
        yield return new("%ABILITY%", Language.Translate(RandomAssignmentOption ? "role.amalgam.ability.main.random" : "role.amalgam.ability.main.selection"));
        yield return new("%KILLAIM%", GetRoles(MultipleAssignmentType.AsUniqueKillAbility));
        yield return new("%MAP%", GetRoles(MultipleAssignmentType.AsUniqueMapAbility));
        yield return new("%OTHERS%", GetRoles(MultipleAssignmentType.Allowed));
    }
        

    int[]? DefinedAssignable.DefaultAssignableArguments => RandomAssignmentOption ? GetRandomAssignment() : null;
    static int[] GetRandomAssignment()
    {
        List<DefinedRole> selectedRoles = [];
        int leftNum = MaxRolesOption.GetValue();
        int randomNum = NumOfRandomAssignmentOption.GetValue();
        if (randomNum > 0 && leftNum > randomNum) leftNum = randomNum;
        if (leftNum > 0)
        {
            var cand = Roles.AllRoles.Where(CheckAssignable).ToList();
            List<int> args = [0];

            if (cand.Count <= leftNum && cand.Count(r => r.MultipleAssignment == MultipleAssignmentType.AsUniqueKillAbility) <= 1 && cand.Count(r => r.MultipleAssignment == MultipleAssignmentType.AsUniqueMapAbility) <= 1)
            {
                //候補を全て割り当て可能な場合はそのまま割り当てる
                foreach (var c in cand)
                {
                    selectedRoles.Add(c);
                    args.Add(c.Id);
                    args.Add(0);
                }
            }
            else
            {
                for (int i = 0; i < leftNum; i++)
                {
                    if (cand.Count == 0) break;

                    var selected = cand[AssignmentRandom.Instance.Next(cand.Count)];
                    selectedRoles.Add(selected);
                    args.Add(selected.Id);
                    args.Add(0); //サブ能力の引数長は0

                    if (selected.MultipleAssignment == MultipleAssignmentType.Allowed)
                    {
                        cand.Remove(selected);
                    }
                    else
                    {
                        var targetType = selected.MultipleAssignment;
                        cand.RemoveAll(r => r.MultipleAssignment == targetType);
                    }
                }
            }
            if (AmalgamBreakdownOption && !FutureAvoidance.IsRerolling) RpcAmalgamBreakdown.Invoke(selectedRoles.ToArray());
            return args.ToArray();
        }
        return [];
    }


    (string displayName, (DefinedAssignable assignable, AssignmentType? type) icon) DefinedRole.GetExpectedDisplay(int[] arguments, bool masked)
    {
        List<string> roles = [];
        for (int i = 1; i + 1 < arguments.Length; i += 2 + arguments[i + 1])
        {
            var role = Roles.GetRole(arguments[i]);
            if (role != null) roles.Add(LinkedTextHelper.ToRoleLink(role, role.GetRoleIconTag(masked) + role.DisplayColoredShort));
        }
        var name = (this as DefinedRole).DisplayColoredName;
        return (roles.Count == 0 ? name : name + $" ({string.Join(", ", roles)})".Color(VColor.Gray), (this, null));
    }

    static private readonly Image buttonSprite = SpriteLoader.FromResource("Nebula.Resources.Buttons.AmalgamButton.png", 115f);
    public class Instance : RuntimeAssignableTemplate, RuntimeRole
    {
        public Ability MyAbility { get; private set; }
        DefinedRole RuntimeRole.Role => MyRole;
        int[] cachedArguments;
        public Instance(GamePlayer myPlayer, int[] arguments) : base(myPlayer)
        {
            cachedArguments = arguments;
        }

        void RuntimeAssignable.OnActivated()
        {
            if (AmOwner) SetUpChallengeAchievement();
            MyAbility = (MyRole as DefinedSingleAbilityRole<Amalgam.Ability>).CreateAbility(MyPlayer, cachedArguments).Register(this);
        }

        void SetUpChallengeAchievement()
        {
            new AchievementToken<int>("amalgam.challenge", 0, (_, achievement) =>
            {
                return NebulaGameManager.Instance!.AllAchievementTokens.Where(r =>
                    r.Achievement is AbstractAchievement a && 
                    a.AchievementType().Contains(AchievementType.Challenge) && 
                    !a.RelatedRole.IsEmpty() && a.RelatedRole.Any(r => r is DefinedRole) && 
                    a.Id != "amalgam.challenge" && 
                    r.UniteTo(false) != AbstractAchievement.ClearDisplayState.None).DistinctBy(a => a.Achievement.Id).Count() >= 2;
            });
        }
        void RuntimeRole.Usurp() => (MyAbility as IUsurpableAbility)?.Usurp();
        int[] RuntimeAssignable.RoleArguments => (MyAbility as IPlayerAbility).AbilityArguments;
        int[] RuntimeRole.UsurpedAbilityArguments => (MyAbility as IPlayerAbility).AbilityArguments;
        IEnumerable<IPlayerAbility> GetAbilities()
        {
            if (MyAbility != null)
            {
                yield return MyAbility;
                foreach (var sa in MyAbility.GetSubAbilities()) yield return sa;
            }
        }
        IEnumerable<IPlayerAbility> RuntimeAssignable.MyAbilities => GetAbilities();
        IEnumerable<DefinedAssignable> RuntimeAssignable.AssignableOnHelp => [MyRole, ..(MyAbility as IPlayerAbility).SubAssignableOnHelp];

        string RuntimeAssignable.DisplayName => (MyRole as DefinedRole).GetDisplayName(MyAbility);
        string RuntimeAssignable.DisplayColoredName => (this as RuntimeAssignable).DisplayName.Color(MyRole.Color);

        bool RuntimeRole.CheckGuessAbility(DefinedRole abilityRole)
        {
            if (abilityRole == MyRole) return true;
            if (CanBeGuessedAsLoadedRolesOption && MyAbility.GetSubRoles().Contains(abilityRole)) return true;
            return false;
        }
    }

    static bool CheckAssignable(DefinedRole role) => /*role.IsSpawnable &&*/ RoleFilterOption.Contains(role);

    [NebulaRPCHolder]
    public class Ability : AbstractPlayerUsurpableAbility, IPlayerAbility
    {
        int[] IPlayerAbility.AbilityArguments => [IsUsurped.AsInt(), ..abilities.Select<(DefinedRole role, IPlayerAbility ability), int[]>(a => {
            int[] args = a.ability.AbilityArguments;
            return [a.role.Id, args.Length, ..args];
        }).Smooth()];
        List<(DefinedRole role, IPlayerAbility ability)> abilities = [];
        public IEnumerable<IPlayerAbility> GetSubAbilities()
        {
            foreach (var entry in abilities) yield return entry.ability;
        }
        public IEnumerable<DefinedRole> GetSubRoles()
        {
            foreach (var entry in abilities) yield return entry.role;
        }

        IEnumerable<int> GetSubAbilityArguments()
        {
            foreach (var entry in abilities)
            {
                yield return entry.role.Id;
                var args = entry.ability.AbilityArguments ?? [];
                yield return args.Length;
                foreach (var arg in args) yield return arg;
            }
        }

        void ParseAndLoadSubAbilityArguments(IEnumerable<int> args)
        {
            var enumerator = args.GetEnumerator();
            bool TryGet(out int num)
            {
                var result = enumerator.MoveNext();
                num = enumerator.Current;
                return result;
            }

            while(TryGet(out var roleId) && TryGet(out var argLength))
            {
                int[] subArgs = new int[argLength];
                for(int i = 0; i < argLength; i++) TryGet(out subArgs[i]);
                var role = Roles.GetRole(roleId);
                if(role != null) AddAbility(role, subArgs);
            }
        }

        IEnumerable<IPlayerAbility> IPlayerAbility.SubAbilities => GetSubAbilities();
        IEnumerable<DefinedAssignable> IPlayerAbility.SubAssignableOnHelp => GetSubRoles();

        void AddAbility(DefinedRole role, int[] args) {
            abilities.Add((role, role.GetAbilityOnRole(MyPlayer, AbilityAssignmentStatus.CanLoadToImpostor, args).Register(this)));
            if (AmOwner && abilities.Count == 2) new StaticAchievementToken("amalgam.common1");
        }

        int GetLeftNum() => MaxRolesOption.GetValue() - abilities.Count;
        bool IsAssignable(DefinedRole role) => CheckAssignable(role) && !abilities.Any(entry => entry.role == role);
        public Ability(GamePlayer player, bool isUsurped, IEnumerable<int>? subAbilities) : base(player, isUsurped)
        {
            //融合した能力のボタンのキーを隠す。
            if (AmOwner)
            {
                NebulaGameManager.Instance?.RegisterInputMapper(input =>
                {
                    if (input == Virial.Compat.VirtualKeyInput.Ability) return Virial.Compat.VirtualKeyInput.None;
                    if (input == Virial.Compat.VirtualKeyInput.SecondaryAbility) return Virial.Compat.VirtualKeyInput.None;
                    return input;
                }, this);
            }

            if (subAbilities != null) ParseAndLoadSubAbilityArguments(subAbilities);

            if (AmOwner /*&& !RandomAssignmentOption*/)
            {
                var selectButton = NebulaAPI.Modules.AbilityButton(this, MyPlayer, Virial.Compat.VirtualKeyInput.None,
                        0f, "select", buttonSprite, null, _ => GetLeftNum() > 0, canUseEvenWhileDiving: true);
                selectButton.ShowUsesIcon(0, GetLeftNum().ToString());
                selectButton.OnClick = _ =>
                {
                    MetaScreen window = null!;
                    Predicate<DefinedRole> GetRoleFilter(MultipleAssignmentType type) => r => r.MultipleAssignment == type && IsAssignable(r);
                    List<(string?, Predicate<DefinedRole>?)> roleTabs = [];

                    if (abilities.All(a => a.role.MultipleAssignment != MultipleAssignmentType.AsUniqueKillAbility))
                    {
                        roleTabs.Add((Language.Translate("role.amalgam.tabs.kill"), GetRoleFilter(MultipleAssignmentType.AsUniqueKillAbility)));
                    }
                    if (abilities.All(a => a.role.MultipleAssignment != MultipleAssignmentType.AsUniqueMapAbility))
                    {
                        roleTabs.Add((Language.Translate("role.amalgam.tabs.map"), GetRoleFilter(MultipleAssignmentType.AsUniqueMapAbility)));
                    }
                    roleTabs.Add((Language.Translate("role.amalgam.tabs.others"), GetRoleFilter(MultipleAssignmentType.Allowed)));

                    window = MeetingRoleSelectWindow.OpenRoleSelectWindowUsingTabs(Roles.AllRoles, roleTabs.ToArray(), true, "", r =>
                    {
                        RpcAddRole.Invoke((MyPlayer, r));
                        selectButton.UpdateUsesIcon(GetLeftNum().ToString());
                        window.CloseScreen();
                    });
                };
                selectButton.SetAsUsurpableButton(this);
            }
        }

        [Local]
        void OnGameEnd(GameEndEvent ev)
        {
            if (abilities.Count > 0) StatsFused.Progress(abilities.Count);
        }

        public override bool Usurp()
        {
            var result = base.Usurp();
            abilities.Do(a => (a.ability as IUsurpableAbility)?.Usurp());
            return true;
        }

        GUIWidget? IPlayerAbility.ProgressWidget => abilities.Count == 0 ? null : ProgressGUI.Holder(abilities.Select(ability => ProgressGUI.Holder(
                ProgressGUI.SmallAssignableNameText(ability.role, "-"),
                ability.ability.ProgressWidget?.Move(new(0.14f, 0f))
                )));

        string? IPlayerAbility.MoreInformation => string.Join(", ", abilities.Select(a => a.role.GetRoleIconTag() + a.role.DisplayColoredShort));

        static RemoteProcess<(GamePlayer amalgam, DefinedRole role)> RpcAddRole = new("AddRoleAmalgam", (message, _) =>
        {
            if(message.amalgam.TryGetAbility<Ability>(out var ability))
            {
                ability.AddAbility(message.role, []);
            }
        });
    }

    static string GetTabText(MultipleAssignmentType type)
    {
        return type switch
        {
            MultipleAssignmentType.AsUniqueKillAbility => Language.Translate("role.amalgam.tabs.kill"),
            MultipleAssignmentType.AsUniqueMapAbility => Language.Translate("role.amalgam.tabs.map"),
            _ => Language.Translate("role.amalgam.tabs.others")
        };
    }

    static RemoteProcess<DefinedRole[]> RpcAmalgamBreakdown = new("AmalgamBreakdown", (message, _) =>
    {
        var roles = message.Select(role => role.DisplayColoredName).ToArray();
            NebulaAPI.CurrentGame?.GetModule<MeetingOverlayHolder>()?.RegisterOverlay(GUI.API.VerticalHolder(Virial.Media.GUIAlignment.Left,
                new NoSGUIText(Virial.Media.GUIAlignment.Left, GUI.API.GetAttribute(Virial.Text.AttributeAsset.OverlayTitle), new TranslateTextComponent("role.amalgam.ui.title")),
                new NoSGUIText(Virial.Media.GUIAlignment.Left, GUI.API.GetAttribute(Virial.Text.AttributeAsset.OverlayContent), new RawTextComponent(string.Join("<br>", roles)))
            ), MeetingOverlayHolder.IconsSprite[7], MyRole.RoleColor);
    });
}