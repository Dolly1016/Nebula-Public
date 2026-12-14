using Nebula.Player;
using Virial.Assignable;
using Virial.Game;
using Virial.Media;
using Virial.Text;

namespace Nebula.Modules;

internal class KnowledgeBaseImpl : Virial.Media.KnowledgeBase
{
    static public KnowledgeBaseImpl Instance { get; } = new();

    private readonly List<HelpColumnEntry> helpColumns = [];
    private readonly List<DeathCauseEntry> deathCauses = [];
    private readonly List<ExtraWinPhaseEntry> extraWinPhases = [];
    private readonly List<MapObjectEntry> mapObjects = [];

    private KnowledgeBaseImpl()
    {
        TranslatableTag[] builtInDeathCauses = [
            PlayerState.Dead, PlayerState.Exiled, PlayerState.Guessed, PlayerState.Misguessed, PlayerState.Misfired, PlayerState.Suicide,
            PlayerState.Sniped, PlayerState.Beaten, PlayerState.Embroiled, PlayerState.Trapped, PlayerState.Cursed, PlayerState.Crushed,
            PlayerState.Frenzied, PlayerState.Gassed, PlayerState.Bubbled, PlayerState.Balloon, PlayerState.Laser, PlayerState.Drill,
            PlayerState.Dissolved, PlayerState.Poisoned, PlayerState.Deranged, PlayerState.Starved, PlayerState.Lost, PlayerState.Layoff,
            PlayerState.Punished, PlayerState.SelfSacrifice, PlayerState.Pseudocide, PlayerState.Meteor,
            ];
        foreach (var tag in builtInDeathCauses)
            RegisterDeathCause(tag, new TranslateTextComponent(tag.TranslateKey + ".detail"));
    }

    public void RegisterHelpColumn(string id, TextComponent title, IDocument document)
    {
        helpColumns.RemoveAll(c => c.Id == id);
        helpColumns.Add(new(id, title, document));
    }

    public IEnumerable<HelpColumnEntry> HelpColumns => helpColumns;

    public void RegisterDeathCause(CommunicableTextTag tag, TextComponent? detail = null)
    {
        deathCauses.RemoveAll(c => c.Tag.TranslationKey == tag.TranslationKey);
        deathCauses.Add(new(tag, detail));
    }

    public IEnumerable<DeathCauseEntry> DeathCauses => deathCauses;

    public void RegisterExtraWinPhase(DefinedAssignable assignable, ExtraWinCheckPhase phase)
    {
        extraWinPhases.RemoveAll(e => e.Assignable == assignable);
        extraWinPhases.Add(new(assignable, phase));
    }

    public IEnumerable<ExtraWinPhaseEntry> ExtraWinPhases => extraWinPhases;

    public void RegisterMapObject(string id, TextComponent name, Image image, MapObjectType type)
    {
        mapObjects.RemoveAll(o => o.Id == id);
        mapObjects.Add(new(id, name, image, type));
    }

    public IEnumerable<MapObjectEntry> MapObjects => mapObjects;

    public IEnumerable<byte> MapIds => [0, 1, 2, 4, 5];

    public string GetMapName(byte mapId) => NebulaAsset.MapNamesConsideredInMapId[mapId][NebulaAsset.GetInMapId(mapId)];

    public IEnumerable<Virial.Compat.Vector2> GetMapObjectPoints(byte mapId, MapObjectType type) =>
        Nebula.Map.MapData.GetMapData(mapId).MapObjectPoints.Where(p => (p.Type & type) != 0).Select(p => p.Point);

    public IEnumerable<GameEnd> GameEnds => GameEnd.AllEndConditions;
}
