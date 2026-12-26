using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Nebula.Utilities;

internal static class CosmeticsHelpers
{
    static public void ChangeBodyTypeAndWrapUp(this GamePlayer player, PlayerBodyTypes bodyType)
    {
        ChangeBodyType(player, bodyType);
        player.VanillaCosmetics.SetBodyCosmeticsVisible(true);
        player.VanillaCosmetics.UpdateVisibility();
    }

    static public void ChangeBodyType(this GamePlayer player, PlayerBodyTypes bodyType)
    {
        var physics = player.VanillaPlayer.MyPhysics;
        var lastFlipX = physics.FlipX;
        physics.SetBodyType(bodyType);
        physics.FlipX = lastFlipX;
    }

    static public void SetSkinWithAnimation(this CosmeticsLayer cosmetics, PlayerAnimations animations, string skinId, int colorId, Func<bool> onZipline)
    {
        cosmetics.SetSkin(skinId, colorId, (Il2CppSystem.Action)(() => cosmetics.SyncSkinAnimation(animations, onZipline.Invoke())));
    }

    static private void SyncSkinAnimation(this CosmeticsLayer cosmetics, PlayerAnimations animations, bool onZipline)
    {
        var skin = cosmetics.skin;
        var group = animations.group;
        var body = animations.Animator;
        var current = body.GetCurrentAnimation();
        if (current == null) return;

        if (current == group.GhostIdleAnim || current == group.GhostGuardianAngelAnim)
        {
            cosmetics.SetGhost();
            return;
        }

        if (current == group.ClimbUpAnim || current == group.ClimbDownAnim)
        {
            bool down = current == group.ClimbDownAnim;
            if (cosmetics.hat.IsLoaded) cosmetics.hat.SetClimbAnim();
            if (cosmetics.visor.IsLoaded) cosmetics.visor.SetClimbAnim(cosmetics.bodyType);
            if (!(down ? skin.skin.ClimbDownAnim : skin.skin.ClimbAnim)) return;
            skin.SetClimb(down);
            skin.Flipped = cosmetics.FlipX;
        }
        else if (current == group.EnterVentAnim)
        {
            if (onZipline)
                cosmetics.AnimateSkinJump();
            else
                cosmetics.AnimateSkinEnterVent();
        }
        else if (current == group.ExitVentAnim)
            cosmetics.AnimateSkinExitVent();
        else if (current == group.SpawnAnim)
            cosmetics.AnimateSkinSpawn();
        else
        {
            cosmetics.AnimateSkinIdle();
            return;
        }

        skin.animator.SetTime(body.GetTime());
        skin.animator.SetSpeed(body.GetSpeed());
    }
}
