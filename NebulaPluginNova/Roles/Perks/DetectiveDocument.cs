using Nebula.Behavior;
using Virial;
using Virial.Assignable;
using Virial.Game;

namespace Nebula.Roles.Perks;

internal class DetectiveDocument : PerkFunctionalInstance
{
    static PerkFunctionalDefinition Def = new("detectiveDocument", PerkFunctionalDefinition.Category.Standard, new PerkDefinition("detectiveDocument", 0, 10049, new(150, 120, 80)), (def, instance) => new DetectiveDocument(def, instance));

    private const float OverlayDuration = 3f;

    private DetectiveDocument(PerkDefinition def, PerkInstance instance) : base(def, instance)
    {
        var candidates = GamePlayer.AllOrderedPlayers.Where(p => !p.AmOwner && !p.IsDead).ToArray();
        var text = candidates.Length == 0 ?
            Language.Translate("perk.detectiveDocument.ui.nothing") :
            Language.Translate("perk.detectiveDocument.ui.found").Replace("%ROLE%", candidates[System.Random.Shared.Next(candidates.Length)].Role.Role.DisplayColoredName);

        Virial.Media.GUIWidget GetWidget() => GUI.API.VerticalHolder(Virial.Media.GUIAlignment.Left,
            GUI.API.LocalizedText(Virial.Media.GUIAlignment.Left, GUI.API.GetAttribute(Virial.Text.AttributeAsset.OverlayTitle), "perk.detectiveDocument.ui.title"),
            GUI.API.RawText(Virial.Media.GUIAlignment.Left, GUI.API.GetAttribute(Virial.Text.AttributeAsset.OverlayContent), text));

        GUI.API.ShowStickerOverlay(GUI.API.RawText(Virial.Media.GUIAlignment.Left, GUI.API.GetAttribute(Virial.Text.AttributeAsset.OverlayContent), text), OverlayDuration, MyPlayer.Position);

        NebulaAPI.CurrentGame?.GetModule<MeetingOverlayHolder>()?.RegisterOverlay(GetWidget(), MeetingOverlayHolder.IconsSprite[9], new(PerkDefinition.perkColor.RGBMultiplied(0.7f)));
    }
}
