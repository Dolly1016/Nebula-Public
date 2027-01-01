using Virial.Game;
using Virial;
using Virial.Events.Game;

namespace Nebula.Roles.Abilities;

public class TrackingArrowAbility : FlexibleLifespan, IGameOperator
{
    public GamePlayer MyPlayer => target;

    GamePlayer target;
    float interval;
    float timer;
    Arrow arrow = null!;
    VColor color;
    bool showPlayerIcon;
    Func<bool>? canTrack;
    bool isTracking = true;

    public TrackingArrowAbility(GamePlayer target, float interval, VColor color, bool showPlayerIcon = true, Func<bool>? canTrack = null)
    {
        this.target = target;
        this.interval = interval;
        this.timer = -1f;
        this.color = color;
        this.showPlayerIcon = showPlayerIcon;
        this.canTrack = canTrack;
    }

    void Update(GameUpdateEvent ev)
    {
        if (ExileController.Instance.AsBoolFast())
        {
            timer = -1f;
        }
        else
        {
            timer -= ev.DeltaTime;

            if (timer < 0f)
            {
                if (arrow == null)
                {
                    if (showPlayerIcon)
                    {
                        arrow = new Arrow(null, false, true) { IsAffectedByComms = false }.HideArrowSprite().Register(this);
                        arrow.SetSmallColor(color);
                        var playerObj = AmongUsUtil.GetPlayerIcon(target.DefaultOutfit.outfit, arrow.ArrowObject.transform, new(0f, 0f, -1f), new(0.24f, 0.24f, 1f));
                        playerObj.gameObject.ForEachAllChildren(obj => obj.layer = LayerExpansion.GetArrowLayer());
                    }
                    else
                    {
                        arrow = new Arrow(null, true) { IsAffectedByComms = false }.SetColor(color).Register(this);
                    }
                }

                isTracking = canTrack?.Invoke() ?? true;
                if (isTracking) arrow.TargetPos = target.Position;

                timer = interval;
            }
        }

        if (arrow != null) arrow.IsActive = isTracking && !target.IsDead && !MeetingHud.Instance.AsBoolFast() && !ExileController.Instance.AsBoolFast();
    }
}
