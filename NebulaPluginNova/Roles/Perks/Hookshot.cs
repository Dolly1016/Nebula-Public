using Nebula.Roles.Crewmate;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Virial;
using Virial.Assignable;
using Virial.Components;
using Virial.Events.Game;
using Virial.Game;
using Nebula.Modules.ScriptComponents;
using Nebula.Roles.Abilities;
using static Nebula.Roles.Crewmate.Climber;

namespace Nebula.Roles.Perks;

internal class Hookshot : PerkFunctionalInstance
{
    static PerkFunctionalDefinition Def = new("hookshot", PerkFunctionalDefinition.Category.Standard, new PerkDefinition("hookshot", 8, 57, Crewmate.Climber.MyRole.Color), (def, instance) => new Hookshot(def, instance));

    bool used = false;
    public Hookshot(PerkDefinition def, PerkInstance instance) : base(def, instance)
    {
        GamePlayer.LocalPlayer?.AttachAbility(new UseActionBlocker(GamePlayer.LocalPlayer, this));
    }

    public override bool HasAction => true;
    public override void OnClick()
    {
        if (used || !MyPlayer.CanMove || MyPlayer.IsDead || Climber.Hookshot.LocalIsActive) return;

        Climber.SearchPointAndSendJump();
        used = true;
    }

    void OnUpdate(GameHudUpdateEvent ev)
    {
        PerkInstance.SetDisplayColor(used ? Color.gray : Color.white);
    }

    internal class UseActionBlocker : AbstractPlayerAbility, IPlayerAbility
    {
        public UseActionBlocker(GamePlayer player, PerkFunctionalInstance hookshotPerk) : base(player)
        {
            this.Bind(hookshotPerk);
        }

        private Crewmate.Climber.Hookshot? hookshot = null;
        public void SetHookshot(Crewmate.Climber.Hookshot hookshot)
        {
            this.hookshot = hookshot;
        }

        bool IPlayerAbility.BlockUsingUtility => hookshot != null && !hookshot.IsDeadObject && !hookshot.IsDisappearing;
    }
}

internal class ClimberHookshot : PerkFunctionalInstance
{
    static internal readonly PerkFunctionalDefinition Def = new("climberHookshot", PerkFunctionalDefinition.Category.RoleOnly,
        new PerkDefinition("climberHookshot", 8, 57, Crewmate.Climber.MyRole.Color).CooldownText("%CD%", () => GustCooldownOption),
        (def, instance) => new ClimberHookshot(def, instance),
        users: () => [ClimberModifier.MyRole]);

    private readonly GameTimer cooldownTimer;
    private ClimberHookshot(PerkDefinition def, PerkInstance instance) : base(def, instance)
    {
        MyPlayer.AttachAbility(new Hookshot.UseActionBlocker(MyPlayer, this));

        cooldownTimer = NebulaAPI.Modules.Timer(this, GustCooldownOption).SetAsAbilityTimer();
        cooldownTimer.Start();
        PerkInstance.BindTimer(cooldownTimer);

        new GuideLineAbility(MyPlayer, () => !cooldownTimer.IsProgressing && MyPlayer.CanMove && !MyPlayer.IsDead).Register(this);
    }

    public override bool HasAction => true;
    public override void OnClick()
    {
        if (cooldownTimer.IsProgressing || !MyPlayer.CanMove || MyPlayer.IsDead || MyPlayer.WillDie || MyPlayer.IsDived || Climber.Hookshot.LocalIsActive) return;

        if (Climber.SearchPointAndSendJump()) StatsGust.Progress();
        cooldownTimer.Start();
    }

    void OnUpdate(GameHudUpdateEvent ev)
    {
        PerkInstance.SetDisplayColor(cooldownTimer.IsProgressing || MyPlayer.IsDead ? Color.gray : Color.white);
    }

    void OnGameStart(GameStartEvent ev)
    {
        cooldownTimer.Start(GeneralConfigurations.UseShortenCooldownAtGameStartOption ? Mathn.Min(cooldownTimer.Max, ModAbilityButtonImpl.CoolDownOnGameStart) : null);
    }

    void OnTaskPhaseRestart(TaskPhaseRestartEvent ev) => cooldownTimer.Start();
}
