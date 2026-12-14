
using JetBrains.Annotations;
using Nebula.Dev;
using Nebula.Modules.GUIWidget;
using Nebula.Modules.Logging;
using Nebula.Roles;
using Nebula.Scripts;
using System.Reflection;
using Virial;
using Virial.Achievements;
using Virial.Assignable;
using Virial.Components;
using Virial.Configuration;
using Virial.Events.Player;
using Virial.Game;
using Virial.Internal;
using Virial.Text;
using Virial.Utilities;
using static TMPro.SpriteAssetUtilities.TexturePacker_JsonArray;

namespace Nebula;

public class NebulaImpl : INebula
{
    public static NebulaImpl Instance = null!;

    private static List<object> allModules = new();
    private static Dictionary<Type, object> moduleFastMap = new();
    private static NebulaModuleFactory factory = new();

    

    public NebulaImpl()
    {
        Instance = this;

        allModules.AddRange([Nebula.Modules.Language.API, GUI.API, ConfigurationsAPI.API, NebulaHasher.API, Roles.Roles.API, LoggingImpl.API]);
    }

#if ANDROID
    static private readonly Version VirialVersion = Version.Parse(typeof(NebulaAPI).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().First(a => a.Key == "VirialVersion").Value!);
    public Version APIVersion => VirialVersion;
#else
    public Version APIVersion => typeof(NebulaAPI).Assembly.GetName().Version!;
#endif

    public Virial.Media.IResourceAllocator NebulaAsset => NebulaResourceManager.NebulaNamespace;

    public Virial.Media.IResourceAllocator InnerslothAsset => NebulaResourceManager.InnerslothNamespace;

    public Virial.Media.IResourceAllocator? GetAddonResource(string addonId) => NebulaAddon.GetAddon(addonId);

    public Virial.Media.IResourceAllocator GetCallingAddonResource(Assembly assembly) => AddonScriptManager.ScriptAssemblies.FirstOrDefault(a => a.Assembly == assembly)?.Addon!;


    T? INebula.Get<T>() where T : class
    {
        var type = typeof(T);
        if (moduleFastMap.TryGetValue(type, out var module))
            return module as T;
        var result = allModules.FirstOrDefault(m => m.GetType().IsAssignableTo(type));
        if (result != null) moduleFastMap[type] = result;
        return result as T;
    }

    Virial.Game.Game? INebula.CurrentGame => NebulaGameManager.Instance;

    E INebula.RunEvent<E>(E ev) => GameOperatorManager.Instance?.Run(ev)!;
    void INebula.RegisterExtension<T, E>(Action<T, E> operation, int priority) => GameOperatorManager.RegisterExtension(operation, priority);
    GameStatsEntry INebula.CreateStatsEntry(string id, GameStatsCategory category, DefinedAssignable? assignable, TextComponent? displayTitle, int innerPriority, GameStatsAnnotation annotation, GameStatsUnit unit) => NebulaAchievementManager.RegisterStats(id, category, assignable, displayTitle, innerPriority, annotation: annotation, unit: unit);
    DecimalGameStatsEntry INebula.CreateDecimalStatsEntry(string id, GameStatsCategory category, DefinedAssignable? assignable, TextComponent? displayTitle, int innerPriority, GameStatsAnnotation annotation, int digits, GameStatsUnit unit) => NebulaAchievementManager.RegisterDecimalStats(id, category, assignable, displayTitle, innerPriority, digits, annotation: annotation, unit: unit);
    void INebula.IncrementDecimalStatsEntry(DecimalGameStatsEntry entry, float value)
    {
        if (entry is DecimalGameStatsEntryImpl impl) impl.Increment(value);
    }

    void INebula.IncrementStatsEntry(string id, int num) {
        if (num == 1)
            new StaticAchievementToken(id);
        else if(num > 0)
            new AchievementToken<int>(id, num, (num, _) => num); 
    }

    void INebula.RegisterTip(IDocumentTip tip) => DocumentTipManager.Register(tip);

    IDisposable INebula.CreateRPCSection(string? label) => RPCRouter.CreateSection(label);

    //ショートカット
    Virial.Configuration.Configurations INebula.Configurations => ConfigurationsAPI.API;
    Virial.Media.GUI INebula.GUILibrary => GUI.API;
    Virial.Media.Translator INebula.Language => Nebula.Modules.Language.API;
    Virial.Utilities.IHasher INebula.Hasher => NebulaHasher.API;
    Virial.Assignable.Assignables INebula.Assignables => Nebula.Roles.Roles.API;
    Virial.Logging.Logging INebula.Logging => LoggingImpl.API;
    Virial.Media.KnowledgeBase INebula.KnowledgeBase => KnowledgeBaseImpl.Instance;

    IModuleFactory INebula.Modules => factory;

    bool INebula.IsAndroid =>  NebulaPlugin.IsAndroid;

    AmongUsLL INebula.AmongUs => AmongUsLLImpl.Instance;

    IEnumerator INebula.CoCompileDirectory(string moduleName, string sourceDir, IEnumerable<string> extraReferences, string outputPath, bool useHiddenMembers, Action<bool> callback)
        => AddonScriptManager.CoCompileDirectory(moduleName, sourceDir, extraReferences, outputPath, useHiddenMembers, callback);
}

internal static class UnboxExtension
{
    internal static PlayerModInfo Unbox(this Virial.Game.Player player) => (PlayerModInfo)player;
    internal static PlayerTaskState Unbox(this Virial.Game.PlayerTasks taskInfo) => (PlayerTaskState)taskInfo;
}

public class NebulaHasher : Virial.Utilities.IHasher
{
    internal static NebulaHasher API = new();
    int IHasher.GetIntegerHash(string text) => text.ComputeConstantHash();

    long IHasher.GetLongHash(string text) => text.ComputeConstantLongHash();
}

internal class NebulaModuleFactory : IModuleFactory
{
    Virial.Components.ModAbilityButton IModuleFactory.AbilityButton(ILifespan lifespan) => new ModAbilityButtonImpl().Register(lifespan);
    Virial.Components.ModAbilityButton IModuleFactory.AbilityButton(ILifespan lifespan, bool isLeftSideButton, bool isArrangedAsKillButton, int priority, bool alwaysShow) => new ModAbilityButtonImpl(isLeftSideButton, isArrangedAsKillButton, priority, alwaysShow).Register(lifespan);
    Virial.Components.GameTimer IModuleFactory.Timer(ILifespan lifespan, float max) => new TimerImpl(max).Register(lifespan);
    Virial.Components.IVisualTimer IModuleFactory.CombinedTimer(IVisualTimer primaryTimer, IVisualTimer secondaryTimer, bool allowPrimaryTimerToStart, bool allowSecondaryTimerToStart) => new CombinedTimer(primaryTimer, secondaryTimer, allowPrimaryTimerToStart, allowSecondaryTimerToStart);

    Virial.Components.IVisualTimer IModuleFactory.VanillaKillTimer() => new VanillaKillTimer();
    Virial.Components.IVisualTimer IModuleFactory.CurrentKillTimer() => new CurrentKillTimer();

    private Virial.Components.ObjectTracker<GamePlayer> GetPlayerTracker(ILifespan lifespan, GamePlayer player, Predicate<GamePlayer> predicate, Func<GamePlayer, bool>? filter, Func<GamePlayer, bool>? filterHeavier, bool canTrackInVentPlayer)
    {
        Predicate<GamePlayer>? predicateHeavier = filterHeavier == null ? null : filterHeavier.Invoke;
        if (filter == null)
            return ObjectTrackers.ForPlayer(lifespan, null, player, predicate, predicateHeavier, null, canTrackInVentPlayer);
        else
        {
            return ObjectTrackers.ForPlayer(lifespan, null, player, (p) => predicate.Invoke(p) && filter(p), predicateHeavier, null, canTrackInVentPlayer);
        }
    }
    Virial.Components.ObjectTracker<GamePlayer> IModuleFactory.KillTracker(ILifespan lifespan, GamePlayer player, Func<GamePlayer, bool>? filter, Func<GamePlayer, bool>? filterHeavier, bool canTrackInVentPlayer)
        => GetPlayerTracker(lifespan, player, ObjectTrackers.KillablePredicate(player), filter, filterHeavier, canTrackInVentPlayer);

    Virial.Components.ObjectTracker<GamePlayer> IModuleFactory.PlayerTracker(ILifespan lifespan, GamePlayer player, Func<GamePlayer, bool>? filter, Func<GamePlayer, bool>? filterHeavier, bool canTrackInVentPlayer)
        => GetPlayerTracker(lifespan, player, ObjectTrackers.StandardPredicate, filter, filterHeavier, canTrackInVentPlayer);

    private Virial.Components.ObjectTracker<Virial.Game.DeadBody> GetDeadBodyTracker(ILifespan lifespan, GamePlayer player, Predicate<Virial.Game.DeadBody> predicate, Func<Virial.Game.DeadBody, bool>? filter, Func<Virial.Game.DeadBody, bool>? filterHeavier)
    {
        Predicate<Virial.Game.DeadBody>? predicateHeavier = filterHeavier == null ? null : filterHeavier.Invoke;
        if (filter == null)
            return ObjectTrackers.ForDeadBody(lifespan, null, player, predicate, predicateHeavier, null);
        else
        {
            return ObjectTrackers.ForDeadBody(lifespan, null, player, (p) => predicate.Invoke(p) && filter(p), predicateHeavier, null);
        }
    }

    Virial.Components.ObjectTracker<Virial.Game.DeadBody> IModuleFactory.DeadBodyTracker(ILifespan lifespan, GamePlayer player, Func<Virial.Game.DeadBody, bool>? filter = null, Func<Virial.Game.DeadBody, bool>? filterHeavier = null)
        => GetDeadBodyTracker(lifespan, player, _ => true, filter, filterHeavier);
    private Virial.Components.ObjectTracker<IPlayerlike> GetPlayerlikeTracker(ILifespan lifespan, GamePlayer player, Predicate<IPlayerlike> predicate, Func<IPlayerlike, bool>? filter, Func<IPlayerlike, bool>? filterHeavier, bool canTrackInVentPlayer)
    {
        Predicate<IPlayerlike>? predicateHeavier = filterHeavier == null ? null : filterHeavier.Invoke;
        if (filter == null)
            return ObjectTrackers.ForPlayerlike(lifespan, null, player, predicate, predicateHeavier, null, canTrackInVentPlayer);
        else
        {
            return ObjectTrackers.ForPlayerlike(lifespan, null, player, (p) => predicate.Invoke(p) && filter(p), predicateHeavier, null, canTrackInVentPlayer);
        }
    }
    ObjectTracker<IPlayerlike> IModuleFactory.PlayerlikeKillTracker(ILifespan lifespan, GamePlayer player, Func<IPlayerlike, bool>? filter, Func<IPlayerlike, bool>? filterHeavier, bool canTrackInVentPlayer)
        => GetPlayerlikeTracker(lifespan, player, ObjectTrackers.PlayerlikeKillablePredicate(player), filter, filterHeavier, canTrackInVentPlayer);

    ObjectTracker<IPlayerlike> IModuleFactory.PlayerlikeTracker(ILifespan lifespan, GamePlayer player, Func<IPlayerlike, bool>? filter, Func<IPlayerlike, bool>? filterHeavier, bool canTrackInVentPlayer)
        => GetPlayerlikeTracker(lifespan, player, ObjectTrackers.PlayerlikeStandardPredicate, filter, filterHeavier, canTrackInVentPlayer);

    bool IModuleFactory.CheckInteraction(GamePlayer player, IPlayerlike target, PlayerInteractParameter parameters)
    {
        return !(GameOperatorManager.Instance?.Run<PlayerInteractPlayerLocalEvent>(new PlayerInteractPlayerLocalEvent(player, target, parameters)).IsCanceled ?? false);
    }
}