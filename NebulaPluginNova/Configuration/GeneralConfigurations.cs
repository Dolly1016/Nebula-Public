using Nebula.Behavior;
using Nebula.Map;
using Nebula.Modules.Cosmetics;
using Nebula.Modules.GUIWidget;
using Nebula.Roles;
using Nebula.Roles.Assignment;
using Nebula.SpecialModes.PaintQuiz;
using System.Linq;
using Unity.IL2CPP.CompilerServices;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using Virial;
using Virial.Assignable;
using Virial.Configuration;
using Virial.Game;
using Virial.Media;
using Virial.Runtime;
using Virial.Text;
using static Nebula.Modules.HelpScreen;

namespace Nebula.Configuration;

[NebulaPreprocess(PreprocessPhase.PostRoles)]
public static class GeneralConfigurations
{
    public enum MapOptionType
    {
        Vent = 0,
        Console = 1,
        Blueprint = 2,
        Wiring = 3,
        Light = 4,
        BlackOut = 6,
        Door = 7,
        Float = -1,
        InMapId = -2,
    }

    static GeneralConfigurations()
    {
        for(int i = 0; i < NebulaPreSpawnLocation.Locations.Length; i++)
        {
            var mapName = NebulaPreSpawnLocation.MapName[i].HeadLower();
            var locs = NebulaPreSpawnLocation.Locations[i];
            locs.Do(l => l.Configuration = NebulaAPI.Configurations.SharableVariable("location." + mapName + "." + l.LocationName.HeadLower(), true));
        }
    }

    static private void Preprocess(NebulaPreprocessor preprocessor)
    {
        exclusiveAssignmentOptions.Do(preprocessor.RegisterExclusiveAssignmentRule);
    }

    static private GroupConfiguration Group(string id, params IEnumerable<IConfiguration> configurations) => new GroupConfiguration(id, configurations, GroupConfigurationColor.Gray);
    

    static public GameModeDefinition CurrentGameMode => Patches.TitleFreePlay.IsActive ? GameModes.FreePlay : GameModes.GetGameMode(GameModeOption.GetValue());
    static public IntegerConfiguration GameModeOption = NebulaAPI.Configurations.Configuration("options.gamemode", Helpers.Sequential(GameModes.AllGameModes.Count()), 0);

    private const string OptionValueNonCrew = "options.switch.nonCrewmate";
    private const string OptionValueImpostor = "options.switch.impostor";
    private static string[] OptionValuesForNonCrew = ["options.switch.off", OptionValueImpostor, OptionValueNonCrew];
    static public bool NeutralSpawnable => AssignmentNeutralOption > 0;
    static internal IntegerConfiguration AssignmentCrewmateOption = new RoleCountConfiguration("options.assignment.crewmate", 24 + 1, -1);
    static internal IntegerConfiguration AssignmentImpostorOption = new RoleCountConfiguration("options.assignment.impostor", 6 + 1, -1);
    static internal IntegerConfiguration AssignmentNeutralOption = NebulaAPI.Configurations.Configuration("options.assignment.neutral", (0,24), 0);
    static internal BoolConfiguration AssignOpToHostOption = new BoolConfigurationImpl("options.assignment.assignOpToHost", false);
    static internal ValueConfiguration<int> GhostAssignmentOption = NebulaAPI.Configurations.Configuration("options.assignment.ghostAssignmentMethod", ["options.assignment.ghostAssignmentMethod.normal", "options.assignment.ghostAssignmentMethod.thrilling"], 0);
    static internal IConfigurationHolder AssignmentOptions = NebulaAPI.Configurations.Holder("options.assignment", [ConfigurationTab.Settings], [GameModes.FreePlay, GameModes.Standard]).AppendConfigurations([
        new GroupConfiguration("options.assignment.group.assignment", [
            AssignmentCrewmateOption, AssignmentImpostorOption, AssignmentNeutralOption,
            NebulaAPI.Configurations.Configuration(()=>null, ()=>GUI.API.VerticalHolder(GUIAlignment.Center,
                GUI.API.HorizontalMargin(5.5f),
                GUI.API.LocalizedText(GUIAlignment.Center, GUI.API.GetAttribute(AttributeAsset.DocumentStandard), "options.assignment.preview"),
                HelpScreen.GetPreviewIconsWidget(out _, l => l >= 20 ? 0.26f : l >= 15 ? 0.32f : l >= 7 ? 0.38f : 0.44f, true),
                GUI.API.HorizontalHolder(GUIAlignment.Right,
                    GUI.API.RawButton(GUIAlignment.Center, GUI.API.GetAttribute(AttributeAsset.SmallArrowButtonMasked), "<<", _ =>
                    {
                        HelpScreen.ChangePreviewSimulation(HelpScreen.GetNextSimulatePlayerArgument(false));
                        NebulaAPI.Configurations.RequireUpdateSettingScreen();
                    }),
                    new NoSGUIText(GUIAlignment.Right, GUI.API.GetAttribute(AttributeAsset.SmallWideButtonMasked),
                    HelpScreen.PreviewSimulation == -1 ?
                    new TranslateTextComponent("help.overview.pattern.realCount") :
                    new RawTextComponent(Language.Translate("help.overview.pattern.custom").Replace("%NUM%", HelpScreen.PreviewSimulation.ToString()))),
                    GUI.API.RawButton(GUIAlignment.Center, GUI.API.GetAttribute(AttributeAsset.SmallArrowButtonMasked), ">>", _ =>
                    {
                        HelpScreen.ChangePreviewSimulation(HelpScreen.GetNextSimulatePlayerArgument(true));
                        NebulaAPI.Configurations.RequireUpdateSettingScreen();
                    })
                ),
                GUI.API.Text(GUIAlignment.Center, GUI.API.GetAttribute(AttributeAsset.DocumentStandard), GUI.API.FunctionalTextComponent(()=>{
                    int vanillaImpostors = AmongUsUtil.NumOfImpostors;
                    int modImpostors = AssignmentImpostorOption;
                    if(modImpostors < 0) modImpostors = vanillaImpostors;
                    int modCrewmates = AssignmentCrewmateOption;
                    return Language.Translate(modCrewmates < 0 ? "options.assignment.preview.withoutCrewmate" : "options.assignment.preview.withCrewmate")
                        .Replace("%IMP%", vanillaImpostors.ToString())
                        .Replace("%RIMP%", modImpostors.ToString())
                        .Replace("%NEU%", AssignmentNeutralOption.GetValue().ToString())
                        .Replace("%CREW%", modCrewmates.ToString())
                        + "<br>" + Language.Translate("options.assignment.preview.hint").Sized(80).Color(new VColor(0.8f,0.8f,0.8f));
                })
            )))],GroupConfigurationColor.Gray
        ),
        AssignOpToHostOption, GhostAssignmentOption
        ]);

    static internal IntegerConfiguration NumOfDummiesOption = NebulaAPI.Configurations.Configuration("options.soloFreePlay.numOfDummies",(0, 23), 0);
    static internal IConfigurationHolder SoloFreePlayOptions = NebulaAPI.Configurations.Holder("options.soloFreePlay", [ConfigurationTab.Settings], [GameModes.FreePlay]).AppendConfigurations([
        NumOfDummiesOption
        ]);

    static internal ValueConfiguration<int> SpawnMethodOption = NebulaAPI.Configurations.Configuration("options.map.spawnMethod", ["options.map.spawnMethod.default", "options.map.spawnMethod.selective", "options.map.spawnMethod.random"], 0);
    static internal IntegerConfiguration SpawnCandidatesOption = NebulaAPI.Configurations.Configuration("options.map.spawnCandidates", (1, 8), 1, () => (SpawnMethodOption.GetValue() == 1));
    static internal IConfiguration SpawnCandidateFilterOption = NebulaAPI.Configurations.Configuration(() => null, () => NebulaAPI.GUI.LocalizedButton(Virial.Media.GUIAlignment.Center, NebulaAPI.GUI.GetAttribute(Virial.Text.AttributeAsset.OptionsTitleHalf), "options.map.spawnCandidatesFilter", _ => OpenCandidatesFilter(null)),() => SpawnMethodOption.GetValue() > 0);
    static internal BoolConfiguration SilentVentOption = NebulaAPI.Configurations.Configuration("options.map.silentVents", false);
    static internal BoolConfiguration SilentDoorOption = NebulaAPI.Configurations.Configuration("options.map.silentDoors", false);
    static internal ValueConfiguration<int> SilentDoorAppearanceOption = NebulaAPI.Configurations.Configuration("options.map.silentDoorAppearance", ["options.map.silentDoorAppearance.closed", "options.map.silentDoorAppearance.mist"], 1, () => SilentDoorOption);
    static internal BoolConfiguration SilentOnlyObstructedDoorOption = NebulaAPI.Configurations.Configuration("options.map.silentOnlyObstructedDoors", true, () => SilentDoorOption && SilentDoorAppearanceOption.GetValue() == 1);
    static internal ValueConfiguration<int> CanOpenMapWhileUsingUtilityOption = NebulaAPI.Configurations.Configuration("options.map.canOpenMapWhileUsingUtility", ["options.switch.off", "options.switch.nonCrewmateOnly", "options.switch.on"], 0);
    static internal IntegerConfiguration NumOfTeleportationPortalOption = NebulaAPI.Configurations.Configuration("options.map.numOfTeleporter", (0, TeleportationSystem.MaxTeleporterKind), 0);
    static internal BoolConfiguration NonCrewmateCanUseTeleporterImmediatelyOption = NebulaAPI.Configurations.Configuration("options.map.nonCrewmateCanUseTeleporterImmediately", true, () => NumOfTeleportationPortalOption > 0);
    static internal FloatConfiguration LadderCoolDownOption = NebulaAPI.Configurations.Configuration("options.map.ladderCoolDown", (0f, 20f, 1f), 3f, FloatConfigurationDecorator.Second);
    static internal FloatConfiguration ZiplineCoolDownOption = NebulaAPI.Configurations.Configuration("options.map.ziplineCoolDown", (0f, 20f, 1f), 3f, FloatConfigurationDecorator.Second);
    static internal FloatConfiguration PlatformCooldownOption = NebulaAPI.Configurations.Configuration("options.map.platformCooldown", (0f, 20f, 1f), 0f, FloatConfigurationDecorator.Second);
    static internal IConfiguration MapEditorOption = NebulaAPI.Configurations.Configuration(() => null, () => NebulaAPI.GUI.LocalizedButton(Virial.Media.GUIAlignment.Center, NebulaAPI.GUI.GetAttribute(Virial.Text.AttributeAsset.OptionsTitleHalf), "options.map.customization", _ => OpenMapEditor(null, considerInMapId: false)));
    static internal BoolConfiguration MapFlipXOption = NebulaAPI.Configurations.Configuration("options.map.flipX", false);
    static internal BoolConfiguration MapFlipYOption = NebulaAPI.Configurations.Configuration("options.map.flipY", false);
    static internal BoolConfiguration CanHearOthersFootstepOption = NebulaAPI.Configurations.Configuration("options.map.canHearOthersFootstep", false);
    static internal FloatConfiguration OthersFootstepRangeOption = NebulaAPI.Configurations.Configuration("options.map.othersFootstepRange", (float[])[1f, 2.5f, 5f, 7.5f, 10f, 15f, 20f], 5f, FloatConfigurationDecorator.Ratio, () => CanHearOthersFootstepOption);
    static internal BoolConfiguration SelectiveBlackoutOption = NebulaAPI.Configurations.Configuration("options.map.selectiveBlackout", false);
    static internal BoolConfiguration HideFarKillerOption = NebulaAPI.Configurations.Configuration("options.map.hideFarKiller", false);
    static internal BoolConfiguration RandomMapOption = NebulaAPI.Configurations.Configuration("options.map.randomMap", false);

    internal class RandomMapEntry
    {
        public byte MapId { get; }
        private readonly ISharableVariable<bool> enabled;
        public bool IsEnabled => enabled.CurrentValue;
        public IConfiguration Configuration { get; }

        public RandomMapEntry(byte mapId)
        {
            MapId = mapId;
            string configId = "options.map.randomMap." + AmongUsUtil.ToMapName(mapId);
            enabled = NebulaAPI.Configurations.SharableVariable(configId, true);

            Configuration = NebulaAPI.Configurations.Configuration(
                () => RandomMapOption ? "  " + AmongUsUtil.ToLocalizedMapName(mapId) + ": " + BoolConfigurationImpl.GetDisplayValue(IsEnabled) : null,
                () => GUI.API.HorizontalHolder(GUIAlignment.Left,
                    GetMapNameWidget(),
                    ConfigurationAssets.Semicolon,
                    new NoSGUIMargin(GUIAlignment.Center, new(0.1f, 0f)),
                    new GUIButton(GUIAlignment.Center, GUI.API.GetAttribute(AttributeAsset.OptionsButtonMedium), new LazyTextComponent(() => BoolConfigurationImpl.GetDisplayValue(IsEnabled)))
                    {
                        OnClick = _ => { enabled.CurrentValue = !enabled.CurrentValue; NebulaAPI.Configurations.RequireUpdateSettingScreen(); },
                        Color = Virial.Color.Lerp(Virial.Color.White, IsEnabled ? Virial.Color.Cyan : Virial.Color.Red, 0.65f)
                    }),
                () => RandomMapOption);
        }

        private GUIWidget GetMapNameWidget()
        {
            Sprite? nameImage = null;
            if (VanillaAsset.MapImages != null && VanillaAsset.MapImages.Find(info => (int)info.Name == MapId, out var found)) nameImage = found.NameImage;
            if (nameImage == null) return ConfigurationAssets.GetOptionTitle(GUI.API.RawTextComponent(AmongUsUtil.ToLocalizedMapName(MapId)), "options.map.randomMap." + AmongUsUtil.ToMapName(MapId));

            return GUI.API.HorizontalHolder(GUIAlignment.Right,
                new NoSGUIMargin(GUIAlignment.Center, new(0.05f, 0f)),
                GUI.API.VerticalHolder(GUIAlignment.Right,
                    GUI.API.HorizontalMargin(1.5f),
                    new NoSGUIImage(GUIAlignment.Center, new WrapSpriteLoader(() => nameImage), new(1.5f, 0.34f)) { IsMasked = true }
                    ),
                new NoSGUIMargin(GUIAlignment.Center, new(0.05f, 0f))
                );
        }
    }

    //Dleks(3)は選択できないマップなので含めない
    static internal readonly RandomMapEntry[] RandomMapEntries = [new(0), new(1), new(2), new(4), new(5)];

    static internal IConfigurationHolder MapOptions = NebulaAPI.Configurations.Holder("options.map", [ConfigurationTab.Settings], [GameModes.FreePlay, GameModes.Standard]).AppendConfigurations([
        Group("options.map.group.spawning",SpawnMethodOption, SpawnCandidatesOption, SpawnCandidateFilterOption),
        Group("options.map.group.utilities", CanOpenMapWhileUsingUtilityOption, LadderCoolDownOption, ZiplineCoolDownOption, PlatformCooldownOption),
        Group("options.map.group.outOfSight", SilentVentOption, SilentDoorOption, SilentDoorAppearanceOption, SilentOnlyObstructedDoorOption),
        SelectiveBlackoutOption,
        Group("options.map.group.randomMap", [RandomMapOption, ..RandomMapEntries.Select(e => e.Configuration)]),
        Group("options.map.group.footstep", CanHearOthersFootstepOption, OthersFootstepRangeOption),
        Group("options.map.group.teleporter", NumOfTeleportationPortalOption, NonCrewmateCanUseTeleporterImmediatelyOption),
        Group("options.map.group.flip", MapFlipXOption, MapFlipYOption),
        HideFarKillerOption,
        MapEditorOption
        ]);

    static private T MapCustomization<T>(byte mapId, MapOptionType mapOptionType, Vector2 pos,T config, int adminIndex = -1, bool requiresReopening = false, int inMapMask = 0xFFFFFF) where T : ISharableEntry
    {
        MapCustomizations[mapId].Add(new(config, pos, mapOptionType, adminIndex, requiresReopening, inMapMask));
        return config;
    }

    internal static List<MapConfiguration>[] MapCustomizations = [[], [], [], [], [], []];

    internal record MapConfiguration(ISharableEntry Entry, Vector2 Position, MapOptionType OptionType, int AdminIndex = -1, bool RequiresReopening = false, int InMapMask = 0xFFFFFF);
        
    static internal ISharableVariable<bool> SkeldAdminOption = MapCustomization(0, MapOptionType.Console, new(4.7f,-8.6f), NebulaAPI.Configurations.SharableVariable("options.map.customization.skeld.useAdmin", true), 0);
    static internal ISharableVariable<bool> SkeldCafeVentOption = MapCustomization(0, MapOptionType.Vent, new(-2.4f, 5f), NebulaAPI.Configurations.SharableVariable("options.map.customization.skeld.cafeVent", false));
    static internal ISharableVariable<bool> SkeldStorageVentOption = MapCustomization(0, MapOptionType.Vent, new(-1f, -16.7f), NebulaAPI.Configurations.SharableVariable("options.map.customization.skeld.storageVent", false));
    static internal ISharableVariable<bool> SkeldShadowOption = MapCustomization(0, MapOptionType.Blueprint, new(-10f, 4f), NebulaAPI.Configurations.SharableVariable("options.map.customization.skeld.wholeShipInShadow", true));

    static internal ISharableVariable<bool> MiraAdminOption = MapCustomization(1, MapOptionType.Console, new(20f, 19f), NebulaAPI.Configurations.SharableVariable("options.map.customization.mira.useAdmin", true), 0);
    
    static internal ISharableVariable<bool> PolusAdminOption = MapCustomization(2, MapOptionType.Console, new(24f, -21.5f), NebulaAPI.Configurations.SharableVariable("options.map.customization.polus.useAdmin", true), 0);
    static internal ISharableVariable<bool> PolusSpecimenVentOption = MapCustomization(2, MapOptionType.Vent, new(37f, -22f), NebulaAPI.Configurations.SharableVariable("options.map.customization.polus.specimenVent", false));
    
    static internal ISharableVariable<bool> AirshipCockpitAdminOption = MapCustomization(4, MapOptionType.Console, new(-22f, 1f), NebulaAPI.Configurations.SharableVariable("options.map.customization.airship.useCockpitAdmin", true), 0);
    static internal ISharableVariable<bool> AirshipRecordAdminOption = MapCustomization(4, MapOptionType.Console, new(19.9f, 12f), NebulaAPI.Configurations.SharableVariable("options.map.customization.airship.useRecordsAdmin", true), 1);
    static internal ISharableVariable<bool> AirshipMeetingVentOption = MapCustomization(4, MapOptionType.Vent, new(6.6f, 14f), NebulaAPI.Configurations.SharableVariable("options.map.customization.airship.meetingVent", false));
    static internal ISharableVariable<bool> AirshipElectricalVentOption = MapCustomization(4, MapOptionType.Vent, new(16.3f, -8.8f), NebulaAPI.Configurations.SharableVariable("options.map.customization.airship.electricalVent", false));
    static internal ISharableVariable<bool> AirshipOneWayMeetingRoomOption = MapCustomization(4, MapOptionType.Blueprint, new(13.5f, 12.5f), NebulaAPI.Configurations.SharableVariable("options.map.customization.airship.oneWayMeetingRoom", false));
    static internal ISharableVariable<bool> AirshipArmoryWireOption = MapCustomization(4, MapOptionType.Wiring, new(-11.3f, -7.4f), NebulaAPI.Configurations.SharableVariable("options.map.customization.airship.armoryWiring", false));
    static internal ISharableVariable<bool> AirshipVaultWireOption = MapCustomization(4, MapOptionType.Wiring, new(-11.5f, 12.5f), NebulaAPI.Configurations.SharableVariable("options.map.customization.airship.vaultWiring", false));
    static internal ISharableVariable<bool> AirshipHallwayWireOption = MapCustomization(4, MapOptionType.Wiring, new(-10.3f, -0.25f), NebulaAPI.Configurations.SharableVariable("options.map.customization.airship.hallwayWiring", false));
    static internal ISharableVariable<bool> AirshipMedicalWireOption = MapCustomization(4, MapOptionType.Wiring, new(27f, -5f), NebulaAPI.Configurations.SharableVariable("options.map.customization.airship.medicalWiring", false));
    static internal ISharableVariable<bool> AirshipHarderDownloadOption = MapCustomization(4, MapOptionType.Blueprint, new(15.4f, 7.3f), NebulaAPI.Configurations.SharableVariable("options.map.customization.airship.harderDownload", false));
    static internal ISharableVariable<bool> AirshipBetterImpostorVisonOption = MapCustomization(4, MapOptionType.Light, new(7.2f, 7.3f), NebulaAPI.Configurations.SharableVariable("options.map.customization.airship.betterImpostorVision", false));
    static internal ISharableVariable<bool> AirshipShadedLowerFloorOption = MapCustomization(4, MapOptionType.Light, new(11.3f, 7.3f), NebulaAPI.Configurations.SharableVariable("options.map.customization.airship.shadedLowerFloor", false));
    static internal ISharableVariable<bool> AirshipMainHallDoorOption = MapCustomization(4, MapOptionType.Door, new(7f, 0f), NebulaAPI.Configurations.SharableVariable("options.map.customization.airship.mainHallDoor", false));
    static internal ISharableVariable<bool> AirshipMainElecDoorOption = MapCustomization(4, MapOptionType.Door, new(12.5f, -4f), NebulaAPI.Configurations.SharableVariable("options.map.customization.airship.mainElecDoor", false));
    static internal ISharableVariable<bool> AirshipShowerDoorOption = MapCustomization(4, MapOptionType.Door, new(20f, 2f), NebulaAPI.Configurations.SharableVariable("options.map.customization.airship.showerDoor", false));
    static internal ISharableVariable<bool> AirshipVentilationDoorOption = MapCustomization(4, MapOptionType.Door, new(27f, 0f), NebulaAPI.Configurations.SharableVariable("options.map.customization.airship.ventilationDoor", false));
    static internal ISharableVariable<bool> AirshipLoungeDoorOption = MapCustomization(4, MapOptionType.Door, new(26f, 5.572f), NebulaAPI.Configurations.SharableVariable("options.map.customization.airship.loungeDoor", false));
    static internal ISharableVariable<bool> AirshipLoungeStorageDoorOption = MapCustomization(4, MapOptionType.Door, new(35f, 4.1328f), NebulaAPI.Configurations.SharableVariable("options.map.customization.airship.loungeStorageDoor", false));
    static internal ISharableVariable<bool> AirshipMedicalDoorOption = MapCustomization(4, MapOptionType.Door, new(26.57f, -10f), NebulaAPI.Configurations.SharableVariable("options.map.customization.airship.medicalDoor", false));
    static internal ISharableVariable<bool> AirshipSecurityKitchenDoorOption = MapCustomization(4, MapOptionType.Door, new(2.4975f, -12.0855f), NebulaAPI.Configurations.SharableVariable("options.map.customization.airship.securityKitchenDoor", false));
    static internal ISharableVariable<bool> AirshipSecurityDeckDoorOption = MapCustomization(4, MapOptionType.Door, new(9.09f, -13.8182f), NebulaAPI.Configurations.SharableVariable("options.map.customization.airship.securityDeckDoor", false));
    static internal ISharableVariable<bool> AirshipSecurityElecDoorOption = MapCustomization(4, MapOptionType.Door, new(11.4955f, -10.1808f), NebulaAPI.Configurations.SharableVariable("options.map.customization.airship.securityElecDoor", false));
    static internal ISharableVariable<bool> AirshipMeetingDoorOption = MapCustomization(4, MapOptionType.Door, new(14.595f, 17f), NebulaAPI.Configurations.SharableVariable("options.map.customization.airship.meetingDoor", false));
    static internal ISharableVariable<bool> AirshipMeetingLeftDoorOption = MapCustomization(4, MapOptionType.Door, new(7.62f, 17f), NebulaAPI.Configurations.SharableVariable("options.map.customization.airship.meetingLeftDoor", false));

    // Fungle InMapId 0: normal, 1: normal + labo, 2: classic, 3: classic + labo, 4: midnight, 5: midnight + labo, 6: poisoned, 7: poisoned + labo
    static internal ISharableVariable<bool> FungleSimpleLaboratoryOption = MapCustomization(5, MapOptionType.Blueprint, new(-3.2f, -11f), NebulaAPI.Configurations.SharableVariable("options.map.customization.fungle.simpleLaboratory", false), requiresReopening: true);
    static internal ISharableVariable<bool> FungleThinFogOption = MapCustomization(5, MapOptionType.Blueprint, new(3.1f, -14f), NebulaAPI.Configurations.SharableVariable("options.map.customization.fungle.thinFog", false));
    static internal ISharableVariable<bool> FungleGlowingCampfireOption = MapCustomization(5, MapOptionType.Light, new(-9.8f, 1.5f), NebulaAPI.Configurations.SharableVariable("options.map.customization.fungle.glowingCampfire", false), inMapMask: 0x3F);
    static internal ISharableVariable<bool> FungleGlowingMushroomOption = MapCustomization(5, MapOptionType.Light, new(14.7f, -12.5f), NebulaAPI.Configurations.SharableVariable("options.map.customization.fungle.glowingMushroom", false), inMapMask: 0xCF);
    static internal ISharableVariable<bool> FungleQuickPaceDoorMinigameOption = MapCustomization(5, MapOptionType.Console, new(-21f, -15f), NebulaAPI.Configurations.SharableVariable("options.map.customization.fungle.quickPaceDoorMinigame", false));
    static internal ISharableVariable<bool> FungleLightDropshipOption = MapCustomization(5, MapOptionType.BlackOut, new(-7.8f, 13.46f), NebulaAPI.Configurations.SharableVariable("options.map.customization.fungle.blackOutDropship", false), inMapMask: 0x3F);
    static internal ISharableVariable<bool> FungleLightJungleOption = MapCustomization(5, MapOptionType.BlackOut, new(-6.9618f, -5.9982f), NebulaAPI.Configurations.SharableVariable("options.map.customization.fungle.blackOutJungle", false));
    static internal ISharableVariable<bool> FungleLightMiningPitOption = MapCustomization(5, MapOptionType.BlackOut, new(13.68f, 7.83f), NebulaAPI.Configurations.SharableVariable("options.map.customization.fungle.blackOutMiningPit", false), inMapMask: 0xCF);
    static internal ISharableVariable<bool> FungleForClassicGameOption = MapCustomization(5, MapOptionType.Blueprint, new(11.0f, -4.5f), NebulaAPI.Configurations.SharableVariable("options.map.customization.fungle.forClassicGame", false), requiresReopening: true, inMapMask: 0x0F);
    static private ISharableVariable<int> FungleInMapIdOption = MapCustomization(5, MapOptionType.InMapId, new(-26.0f, 15.0f), NebulaAPI.Configurations.SharableVariable("options.map.customization.fungle.inMapId", 0, 3), requiresReopening: true);
    static internal int FungleVariation => FungleInMapIdOption.CurrentValue;

    static IEnumerable<float> SabotageSelections()
    {
        yield return 10f;
        float time = 10f;
        while (time < 30f)
        {
            time += 1f;
            yield return time;
        }
        while (time < 60f)
        {
            time += 2.5f;
            yield return time;
        }
        while (time < 120f)
        {
            time += 5f;
            yield return time;
        }
    }
    static private float[] SabotageCoolDown = SabotageSelections().ToArray();

    static public ISharableVariable<float> SkeldReactorDurationOption = MapCustomization(0, MapOptionType.Float, new(-21.2f, -5.2f), NebulaAPI.Configurations.SharableVariable("options.map.customization.skeld.reactorDuration", SabotageCoolDown, 30f));
    static public ISharableVariable<float> SkeldO2DurationOption = MapCustomization(0, MapOptionType.Float, new(6.4f, -4.7f), NebulaAPI.Configurations.SharableVariable("options.map.customization.skeld.lifeSupportDuration", SabotageCoolDown, 30f));
    static public ISharableVariable<float> MiraReactorDurationOption = MapCustomization(1, MapOptionType.Float, new(2.5f, 13.5f), NebulaAPI.Configurations.SharableVariable("options.map.customization.mira.reactorDuration", SabotageCoolDown, 45f));
    static public ISharableVariable<float> MiraO2DurationOption = MapCustomization(1, MapOptionType.Float, new(17.8f, 24.2f), NebulaAPI.Configurations.SharableVariable("options.map.customization.mira.lifeSupportDuration", SabotageCoolDown, 45f));
    static public ISharableVariable<float> PolusReactorDurationOption = MapCustomization(2, MapOptionType.Float, new(23f, -2.7f), NebulaAPI.Configurations.SharableVariable("options.map.customization.polus.reactorDuration", SabotageCoolDown, 60f));
    static public ISharableVariable<float> AirshipHeliDurationOption = MapCustomization(4, MapOptionType.Float, new(1.7f, 6.2f), NebulaAPI.Configurations.SharableVariable("options.map.customization.airship.heliDuration", SabotageCoolDown, 60f));
    static public ISharableVariable<float> FungleReactorDurationOption = MapCustomization(5, MapOptionType.Float, new(22.4f, -6.8f), NebulaAPI.Configurations.SharableVariable("options.map.customization.fungle.reactorDuration", SabotageCoolDown, 60f), inMapMask: 0xCF);
    static public ISharableVariable<float> FungleMovedReactorDurationOption = MapCustomization(5, MapOptionType.Float, new(4.4f, -10.0f), FungleReactorDurationOption, inMapMask: 0x30);
    static public ISharableVariable<float> FungleMushroomMixupDurationOption = MapCustomization(5, MapOptionType.Float, new(8.5f, -14f), NebulaAPI.Configurations.SharableVariable("options.map.customization.fungle.mushroomMixupDuration", (float[])[5f, 10f, 15f, 20f, 25f, 30f], 10f));

    static internal BoolConfiguration RandomizedWiringOption = NebulaAPI.Configurations.Configuration("options.map.randomizedWiring", false);
    static internal IntegerConfiguration StepsOfWiringGameOption = NebulaAPI.Configurations.Configuration("options.map.stepsOfWiringGame", (1, 12), 3);
    static internal BoolConfiguration NoGuideWiringOption = NebulaAPI.Configurations.Configuration("options.task.noGuide.wiring", false);
    static internal BoolConfiguration NoGuideUploadOption = NebulaAPI.Configurations.Configuration("options.task.noGuide.upload", false);
    static internal BoolConfiguration NoGuideDivertPowerOption = NebulaAPI.Configurations.Configuration("options.task.noGuide.divertPower", false);
    static internal BoolConfiguration NoGuideGarbageOption = NebulaAPI.Configurations.Configuration("options.task.noGuide.garbage", false);
    static internal BoolConfiguration NoGuideSortRecordsOption = NebulaAPI.Configurations.Configuration("options.task.noGuide.sortRecords", false);
    static internal BoolConfiguration NoGuideMarshmallowOption = NebulaAPI.Configurations.Configuration("options.task.noGuide.marshmallow", false);
    static internal BoolConfiguration NoGuideHelpCritterOption = NebulaAPI.Configurations.Configuration("options.task.noGuide.helpCritter", false);
    static internal BoolConfiguration NoGuideReplacePartsOption = NebulaAPI.Configurations.Configuration("options.task.noGuide.replaceParts", false);
    static internal BoolConfiguration NoGuideCollectSamplesOption = NebulaAPI.Configurations.Configuration("options.task.noGuide.collectSamples", false);
    static internal BoolConfiguration FakeScanOption = NebulaAPI.Configurations.Configuration("options.task.fakeScan", false);
    static internal BoolConfiguration FakeTaskOption = NebulaAPI.Configurations.Configuration("options.task.fakeTask", false);
    static internal IConfigurationHolder TaskOptions = NebulaAPI.Configurations.Holder("options.task", [ConfigurationTab.Settings], [GameModes.FreePlay, GameModes.Standard]).AppendConfigurations([
        Group("options.task.group.wiring", RandomizedWiringOption, StepsOfWiringGameOption),
        Group("options.task.group.noGuide", NoGuideWiringOption, NoGuideUploadOption, NoGuideDivertPowerOption, NoGuideGarbageOption, NoGuideSortRecordsOption, NoGuideMarshmallowOption, NoGuideHelpCritterOption, NoGuideReplacePartsOption, NoGuideCollectSamplesOption),
        FakeScanOption,
        FakeTaskOption
        ]);

    static internal ValueConfiguration<int> ReportRangeOption = NebulaAPI.Configurations.Configuration("options.report.reportRange", ["options.report.reportRange.default", "options.report.reportRange.fixed", "options.report.reportRange.eyesight"], 0);
    static internal FloatConfiguration ReportFixedRangeOption = NebulaAPI.Configurations.Configuration("options.report.reportRange.fixed.range", (1f, 8f, 1f), 5f, FloatConfigurationDecorator.Ratio, () => ReportRangeOption.GetValue() == 1);
    static internal IConfigurationHolder ReportOptions = NebulaAPI.Configurations.Holder("options.report", [ConfigurationTab.Settings], [GameModes.FreePlay, GameModes.Standard]).AppendConfigurations([
        Group("options.report.group.range", ReportRangeOption, ReportFixedRangeOption),
    ]);

    static public IntegerConfiguration NumOfPlantsOption = NebulaAPI.Configurations.Configuration("options.perk.numOfPlants", (0, 5), 0);
    static public IntegerConfiguration NumOfWarpedPlantsOption = NebulaAPI.Configurations.Configuration("options.perk.numOfWarpedPlants", (0, 5), 0);
    static public IntegerConfiguration MaxBloomsPerPlantOption = NebulaAPI.Configurations.Configuration("options.perk.maxBloomsPerPlant", (1, 5), 3);
    static public IntegerConfiguration GrowSpeedOption = NebulaAPI.Configurations.Configuration("options.perk.growSpeed", (1, 8), 3);
    static public BoolConfiguration MovementRestrictionPerksAlsoAffectCastersOption = NebulaAPI.Configurations.Configuration("options.perk.movementRestrictionPerksAlsoAffectCasters", true);
    static public BoolConfiguration MovementRotationPerksAlsoAffectCastersOption = NebulaAPI.Configurations.Configuration("options.perk.movementRotationPerksAlsoAffectCasters", true);
    static private Virial.Media.GUIWidget GeneratePerkShortcutButton(string translationKey, Action action) => GUI.API.LocalizedButton(GUIAlignment.Center, GUI.API.GetAttribute(AttributeAsset.OptionsButtonLonger), translationKey, _ => { action.Invoke(); NebulaAPI.Configurations.RequireUpdateSettingScreen(); });
    static internal IConfigurationHolder PerkOptions = NebulaAPI.Configurations.Holder("options.perk", [ConfigurationTab.Settings], [GameModes.FreePlay, GameModes.Standard]).AppendConfigurations([
        NumOfPlantsOption, NumOfWarpedPlantsOption, MaxBloomsPerPlantOption, GrowSpeedOption,
        MovementRestrictionPerksAlsoAffectCastersOption, MovementRotationPerksAlsoAffectCastersOption,
        /*ショートカットボタン*/
        NebulaAPI.Configurations.Configuration(()=>null, () => NebulaAPI.GUI.VerticalHolder(GUIAlignment.Left,
             NumOfPlantsOption > 0 ? GUI.API.HorizontalHolder(GUIAlignment.Left,
                 GUI.API.LocalizedText(GUIAlignment.Center, GUI.API.GetAttribute(AttributeAsset.OptionsTitleHalf), "options.perk.shortcut.standard"),
                 ConfigurationAssets.Semicolon,
                 GUI.API.HorizontalMargin(0.1f),
                 GeneratePerkShortcutButton("options.perk.shortcut.standard.0", () => Roles.Roles.AllPerks.Where(p => p.PerkCategory is PerkFunctionalDefinition.Category.Standard).Do(p => p.SpawnRate.CurrentValue = 0)),
                 GeneratePerkShortcutButton("options.perk.shortcut.standard.100", () => Roles.Roles.AllPerks.Where(p => p.PerkCategory is PerkFunctionalDefinition.Category.Standard).Do(p => p.SpawnRate.CurrentValue = 100))
                 ) : GUI.API.EmptyWidget,
             NumOfWarpedPlantsOption > 0 ? GUI.API.HorizontalHolder(GUIAlignment.Left,
                 GUI.API.LocalizedText(GUIAlignment.Center, GUI.API.GetAttribute(AttributeAsset.OptionsTitleHalf), "options.perk.shortcut.warped"),
                 ConfigurationAssets.Semicolon,
                 GUI.API.HorizontalMargin(0.1f),
                 GeneratePerkShortcutButton("options.perk.shortcut.warped.0", () => Roles.Roles.AllPerks.Where(p => p.PerkCategory is PerkFunctionalDefinition.Category.NoncrewmateOnly).Do(p => p.SpawnRate.CurrentValue = 0)),
                 GeneratePerkShortcutButton("options.perk.shortcut.warped.100", () => Roles.Roles.AllPerks.Where(p => p.PerkCategory is PerkFunctionalDefinition.Category.NoncrewmateOnly).Do(p => p.SpawnRate.CurrentValue = 100))
                 ) : GUI.API.EmptyWidget
            ), () => NumOfPlantsOption > 0 || NumOfWarpedPlantsOption > 0),
        ..Roles.Roles.AllPerks.Where(p => p.PerkCategory is PerkFunctionalDefinition.Category.Standard).Select(p => p.SpawnRateConfiguration),
        ..Roles.Roles.AllPerks.Where(p => p.PerkCategory is PerkFunctionalDefinition.Category.NoncrewmateOnly).Select(p => p.SpawnRateConfiguration)
        ]);


    static private bool TaskTrackerIsOff() => AmongUsUtil.GetCurrentNormalOption().TaskBarMode == AmongUs.GameOptions.TaskBarMode.Invisible;

    static public FloatConfiguration EarlyDiscussionReductionOption = NebulaAPI.Configurations.Configuration("options.meeting.earlyDiscussionReduction", (0f, 180f, 15f), 0f, FloatConfigurationDecorator.Second);
    static public FloatConfiguration DeathPenaltyOption = NebulaAPI.Configurations.Configuration("options.meeting.deathPenalty", (0f, 20f, 0.5f), 0f, FloatConfigurationDecorator.Second);
    static public IntegerConfiguration NumOfMeetingsOption = NebulaAPI.Configurations.Configuration("options.meeting.numOfMeeting", (0, 15), 10);
    static public BoolConfiguration EmergencyCooldownAtGameStart = NebulaAPI.Configurations.Configuration("options.meeting.emergencyCooldownAtGameStart", false);
    
    static public FloatConfiguration EarlyExtraEmergencyCoolDownOption = NebulaAPI.Configurations.Configuration("options.meeting.extraEmergencyCooldownInTheEarly", (0f, 20f, 2.5f), 0f, FloatConfigurationDecorator.Second);
    static public IntegerConfiguration EarlyExtraEmergencyCoolDownCondOption = NebulaAPI.Configurations.Configuration("options.meeting.extraEmergencyCooldownInTheEarlyCondition", (1, 10), 2, () => EarlyExtraEmergencyCoolDownOption > 0f || EarlyDiscussionReductionOption > 0f);
    static public BoolConfiguration ShowVoteStateOption = NebulaAPI.Configurations.Configuration("options.meeting.showVoteState", true);
    static public BoolConfiguration ProhibitMeetingTool = NebulaAPI.Configurations.Configuration("options.meeting.prohibitMeetingTool", false);
    static public BoolConfiguration UseShortenCooldownAtGameStartOption = NebulaAPI.Configurations.Configuration("options.meeting.shortenCooldownAtGameStart", true);
    static public FloatConfiguration ShortenCooldownAtGameStartOption = NebulaAPI.Configurations.Configuration("options.meeting.shortenCooldown", (0f, 30f, 2.5f), 10f, FloatConfigurationDecorator.Second, () => UseShortenCooldownAtGameStartOption);
    static public ValueConfiguration<int> NonCrewmateCanSeeTaskTrackerOption = NebulaAPI.Configurations.Configuration("options.meeting.nonCrewCanSeeTaskTracker", OptionValuesForNonCrew, 0, TaskTrackerIsOff);
    static public ValueConfiguration<int> NonCrewmateCanSeeSabotageStatusOption = NebulaAPI.Configurations.Configuration("options.meeting.nonCrewCanSeeSabotageStatus", OptionValuesForNonCrew, 0);
    static public BoolConfiguration VoteAbandonmentPenaltyOption = NebulaAPI.Configurations.Configuration("options.meeting.abandonmentPenalty", false);
    static public FloatConfiguration KillCooldownPenaltyOption = NebulaAPI.Configurations.Configuration("options.meeting.abandonmentPenalty.killCooldown", (0f, 30f, 2.5f), 10f, FloatConfigurationDecorator.Second, () => VoteAbandonmentPenaltyOption);
    static public BoolConfiguration KillCooldownPenaltyElseImpostorOption = NebulaAPI.Configurations.Configuration("options.meeting.abandonmentPenalty.killCooldownElseImpostors", false, () => VoteAbandonmentPenaltyOption && KillCooldownPenaltyOption > 0f);
    static public FloatConfiguration DecelerationPenaltyRateOption = NebulaAPI.Configurations.Configuration("options.meeting.abandonmentPenalty.decelerationRate", (0.125f, 1f, 0.125f), 0.75f, FloatConfigurationDecorator.Ratio, () => VoteAbandonmentPenaltyOption);
    static public FloatConfiguration DecelerationPenaltyDurationOption = NebulaAPI.Configurations.Configuration("options.meeting.abandonmentPenalty.decelerationDuration", (5f, 60f, 5f), 20f, FloatConfigurationDecorator.Second, () => VoteAbandonmentPenaltyOption && DecelerationPenaltyRateOption < 1f);
    static internal IConfigurationHolder MeetingOptions = NebulaAPI.Configurations.Holder("options.meeting", [ConfigurationTab.Settings], [GameModes.FreePlay, GameModes.Standard]).AppendConfigurations([
        NumOfMeetingsOption, DeathPenaltyOption,EmergencyCooldownAtGameStart, ShowVoteStateOption,
        Group("options.meeting.group.gameStart", UseShortenCooldownAtGameStartOption, ShortenCooldownAtGameStartOption), 
        Group("options.meeting.group.earlySettings", EarlyExtraEmergencyCoolDownOption, EarlyDiscussionReductionOption, EarlyExtraEmergencyCoolDownCondOption),
        Group("options.meeting.group.nonCrewmateInformation", NonCrewmateCanSeeTaskTrackerOption, NonCrewmateCanSeeSabotageStatusOption),
        Group("options.meeting.group.abandonmentPenalty", VoteAbandonmentPenaltyOption, KillCooldownPenaltyOption, KillCooldownPenaltyElseImpostorOption, DecelerationPenaltyRateOption, DecelerationPenaltyDurationOption),
        ProhibitMeetingTool
        ]);

    static private bool ConfirmEjectIsEnable() => AmongUsUtil.GetCurrentNormalOption().ConfirmImpostor;
    static public BoolConfiguration ShowRoleOfExiled = NebulaAPI.Configurations.Configuration("options.meeting.showRoleOfExiled", false, ConfirmEjectIsEnable);
    static public BoolConfiguration NoticeExtraVictimsOption = NebulaAPI.Configurations.Configuration("options.meeting.noticeExtraVictims", false);
    static public ValueConfiguration<int> ConfirmEjectConditionOption = NebulaAPI.Configurations.Configuration("options.exile.confirmEjectCondition", [
        "options.exile.confirmEject.all",
        "options.exile.confirmEject.impostors",
        "options.exile.confirmEject.killers",
        "options.exile.confirmEject.nonCrewmates"
    ], 0, ConfirmEjectIsEnable);
    static public ValueConfiguration<int> ConfirmEjectTargetOption = NebulaAPI.Configurations.Configuration("options.exile.confirmEjectTarget", [
        "options.exile.confirmEject.impostors",
        "options.exile.confirmEject.killers",
        "options.exile.confirmEject.nonCrewmates"
    ], 0, ConfirmEjectIsEnable);
    static internal IConfigurationHolder ExileOptions = NebulaAPI.Configurations.Holder("options.exile", [ConfigurationTab.Settings], [GameModes.FreePlay, GameModes.Standard]).AppendConfigurations([
            NoticeExtraVictimsOption, 
            new GroupConfiguration("options.exile.group.confirmEject", [ShowRoleOfExiled, ConfirmEjectConditionOption, ConfirmEjectTargetOption], GroupConfigurationColor.Gray, ConfirmEjectIsEnable)
        ]);

    static public bool IsInEarlyPhase => (NebulaGameManager.Instance?.AllPlayerInfo.Count(p => p.IsDead) ?? 0) < EarlyExtraEmergencyCoolDownCondOption;

    static public SimpleRoleFilterConfiguration[] exclusiveAssignmentOptions = Helpers.Sequential(10).Select(i => new SimpleRoleFilterConfiguration("options.exclusiveAssignment.category." + i) { PreviewOnlySpawnableRoles = true }).ToArray();
    static public IConfigurationHolder ExclusiveAssignmentOptions = NebulaAPI.Configurations.Holder("options.exclusiveAssignment", [ConfigurationTab.Settings], [GameModes.FreePlay, GameModes.Standard]).AppendConfigurations(exclusiveAssignmentOptions);

    static public readonly BoolConfiguration RpcPlayerSyncOption = NebulaAPI.Configurations.Configuration("options.quality.rpcPlayerSync", true);
    static internal readonly IConfigurationHolder QualityOptions = NebulaAPI.Configurations.Holder("options.quality", [ConfigurationTab.Settings], [GameModes.FreePlay, GameModes.Standard]).AppendConfigurations([
        RpcPlayerSyncOption
        ]);
    static IEnumerable<float> RestrictionSelections()
    {
        yield return -1f;
        yield return 0f;
        float time = 0f;
        while (time < 10f)
        {
            time += 1f;
            yield return time;
        }
        while (time < 120f)
        {
            time += 5f;
            yield return time;
        }
    }
    static string RestrictionDecorator(float val)
    {
        if (val < 0f) return Language.Translate("options.consoleRestriction.unlimited");
        return val + Language.Translate("options.sec");
    }

    static public readonly BoolConfiguration ResetRestrictionsOption = NebulaAPI.Configurations.Configuration("options.consoleRestriction.resetRestrictions", true);
    static public readonly FloatConfiguration AdminRestrictionOption = NebulaAPI.Configurations.Configuration("options.consoleRestriction.adminRestriction", RestrictionSelections().ToArray(), -1f, RestrictionDecorator);
    static public readonly FloatConfiguration VitalsRestrictionOption = NebulaAPI.Configurations.Configuration("options.consoleRestriction.vitalsRestriction", RestrictionSelections().ToArray(), -1f, RestrictionDecorator);
    static public readonly FloatConfiguration CameraRestrictionOption = NebulaAPI.Configurations.Configuration("options.consoleRestriction.cameraRestriction", RestrictionSelections().ToArray(), -1f, RestrictionDecorator);
    static public readonly BoolConfiguration ShowDeadBodiesOnAdminOption = NebulaAPI.Configurations.Configuration("options.consoleRestriction.showDeadBodiesOnAdmin", true);
    static public readonly IConfigurationHolder ConsoleRestrictionOptions = NebulaAPI.Configurations.Holder("options.consoleRestriction", [ConfigurationTab.Settings], [GameModes.FreePlay, GameModes.Standard]).AppendConfigurations([
        ResetRestrictionsOption, AdminRestrictionOption, VitalsRestrictionOption, CameraRestrictionOption, ShowDeadBodiesOnAdminOption
        ]);

    static public FloatConfiguration GuessTimeOption = NebulaAPI.Configurations.Configuration("options.aeroGuesser.guessTime", (5f, 60f, 5f), 20f, FloatConfigurationDecorator.Second);
    static public IntegerConfiguration NumOfAeroQuizOption = NebulaAPI.Configurations.Configuration("options.aeroGuesser.numOfQuiz", (1, 10), 5);
    static public BoolConfiguration MonochromeModeOption = NebulaAPI.Configurations.Configuration("options.aeroGuesser.monochromeMode", false);
    static public BoolConfiguration HurryTimerOption = NebulaAPI.Configurations.Configuration("options.aeroGuesser.hurryTimer", false);
    static public FloatConfiguration HurryTimerDurationOption = NebulaAPI.Configurations.Configuration("options.aeroGuesser.hurryTimerDuration", (10f, 40f, 5f), 10f, FloatConfigurationDecorator.Second, () => HurryTimerOption);
    static public IntegerConfiguration AeroGuesserSkeldOption = NebulaAPI.Configurations.Configuration("options.aeroGuesser.skeld", (0, 10, 1), 1, decorator: num => num + "x");
    static public IntegerConfiguration AeroGuesserMIRAOption = NebulaAPI.Configurations.Configuration("options.aeroGuesser.mira", (0, 10, 1), 1, decorator: num => num + "x");
    static public IntegerConfiguration AeroGuesserPolusOption = NebulaAPI.Configurations.Configuration("options.aeroGuesser.polus", (0, 10, 1), 1, decorator: num => num + "x");
    static public IntegerConfiguration AeroGuesserAirshipOption = NebulaAPI.Configurations.Configuration("options.aeroGuesser.airship", (0, 10, 1), 1, decorator: num => num + "x");
    static public IntegerConfiguration AeroGuesserFungleOption = NebulaAPI.Configurations.Configuration("options.aeroGuesser.fungle", (0, 10, 1), 1, decorator: num => num + "x");
    static public IntegerConfiguration AeroGuesserNormalOption = NebulaAPI.Configurations.Configuration("options.aeroGuesser.normal", (0, 10, 1), 1, decorator: num => num + "x");
    static public IntegerConfiguration AeroGuesserHardOption = NebulaAPI.Configurations.Configuration("options.aeroGuesser.hard", (0, 10, 1), 1, decorator: num => num + "x");
    static internal IConfigurationHolder AeroGuesserOption = NebulaAPI.Configurations.Holder("options.aeroGuesser", [ConfigurationTab.Settings], [GameModes.AeroGuesser]).AppendConfigurations([
        GuessTimeOption, NumOfAeroQuizOption, MonochromeModeOption,
        Group("options.aeroGuesser.group.hurryTimer",
            HurryTimerOption,
            HurryTimerDurationOption
            ),
        Group("options.aeroGuesser.group.filter.difficulty",
            AeroGuesserNormalOption,
            AeroGuesserHardOption
            ),
        Group("options.aeroGuesser.group.filter.map", 
            AeroGuesserSkeldOption,
            AeroGuesserMIRAOption,
            AeroGuesserPolusOption,
            AeroGuesserAirshipOption,
            AeroGuesserFungleOption
            ),

        ]);

    public static IntegerConfiguration NumOfPaintQuizOption = NebulaAPI.Configurations.Configuration("options.paintQuiz.numOfQuiz", (1, 10), 5);
    public static ValueConfiguration<int> PaintQuizCategoryOption = NebulaAPI.Configurations.Configuration("options.paintQuiz.category", ["options.paintQuiz.category.blurbToRole", "options.paintQuiz.category.roleToIcon", "options.paintQuiz.category.titleToRole", "options.paintQuiz.category.challengeToRole", "options.paintQuiz.category.roleToBlurb", "options.paintQuiz.category.roleToChallenge", "options.paintQuiz.category.playerToBlurb", "options.paintQuiz.category.playerToTitle"], 0, useSelectionWindow: true);
    public static BoolConfiguration RestrictToSpawnablesOption = NebulaAPI.Configurations.Configuration("options.paintQuiz.restrictToSpawnables", true, () => {
        return PaintQuizCategoryOption.GetValue() switch
        {
            0 or 1 or 4 => true,
            _ => false
        };
    });
    static internal IConfigurationHolder PaintQuizOptions = NebulaAPI.Configurations.Holder(
    "options.paintQuiz", [ConfigurationTab.Settings], [GameModes.PaintQuiz]).AppendConfigurations([
            NumOfPaintQuizOption, PaintQuizCategoryOption, RestrictToSpawnablesOption,
            Group("options.paintQuiz.group.stamps", [
                MakeStampConfig(4, "+2pt"),
                MakeStampConfig(3, "+1pt"),
                MakeStampConfig(2, "+0.5pt"),
                MakeStampConfig(1, "-1pt"),
                ])
    ]);
    private static IConfiguration MakeStampConfig(byte grade, string displayLabel)
        => NebulaAPI.Configurations.Configuration(
            () => null,
            () =>
            {
                var currentStamp = PaintQuizStampConfig.GetStamp(grade);
                GUIWidget preview = currentStamp != null
                    ? currentStamp.GetStampWidget(null, PlayerControl.LocalPlayer?.PlayerId ?? 0, GUIAlignment.Center, true, 0.36f)
                    : GUI.API.RawText(GUIAlignment.Center, GUI.API.GetAttribute(AttributeAsset.SmallWideButtonMasked), "未設定");

                byte capturedGrade = grade;
                return GUI.API.HorizontalHolder(GUIAlignment.Left,
                    GUI.API.RawText(GUIAlignment.Left, GUI.API.GetAttribute(AttributeAsset.OptionsTitleHalf), displayLabel),
                    GUI.API.HorizontalMargin(0.15f),
                    preview,
                    GUI.API.HorizontalMargin(0.15f),
                    GUI.API.RawButton(GUIAlignment.Center, GUI.API.GetAttribute(AttributeAsset.SmallWideButtonMasked), "変更",
                        _ => OpenStampPicker(capturedGrade))
                );
            });

    private static void OpenStampPicker(byte grade)
    {
        var window = MetaScreen.GenerateWindow(new(7.5f, 4.5f),
            AmongUsLLImpl.TryGetHudManager(out _, out var bridge) ? bridge.MyTransform : null,
            Vector3.zero, true, true, withMask: true);

        List<GUIWidget> widgets = [GUI.API.HorizontalMargin(7.4f)];

        var allStamps = MoreCosmic.AllStamps.Values.Where(s => !(s.IsHidden ?? false));
        var groups = allStamps.GroupBy(s => s.Package);

        foreach (var package in MoreCosmic.AllPackages.OrderBy(p => p.Value.Priority))
        {
            if (!groups.Find(g => g.Key == package.Key, out var group)) continue;
            if (widgets.Count > 1) widgets.Add(GUI.API.VerticalMargin(0.15f));
            widgets.Add(GUI.API.RawText(GUIAlignment.Left, GUI.API.GetAttribute(AttributeAsset.DocumentBold), package.Value.DisplayName));
            widgets.Add(GUI.API.Arrange(GUIAlignment.Left,
                group.Select<CosmicStamp, GUIWidget>(s =>
                    s.GetStampWidget(s.ProductId, PlayerControl.LocalPlayer?.PlayerId ?? 0, GUIAlignment.Center, true, 0.55f,
                        _ =>
                        {
                            PaintQuizStampConfig.SetStampId(grade, s.ProductId);
                            NebulaAPI.Configurations.RequireUpdateSettingScreen();
                            window.CloseScreen();
                        }).WithRoom(new(0.08f, 0.08f))), 11));
        }

        window.SetWidget(new GUIScrollView(GUIAlignment.Center, new(7.5f, 4.5f),
            new VerticalWidgetsHolder(GUIAlignment.Left, [.. widgets])), out _);
    }

    static private readonly XOnlyDividedSpriteLoader mapCustomizationSprite = XOnlyDividedSpriteLoader.FromResource("Nebula.Resources.MapCustomizations.png", 100f, 50, true);
    
    static MetaScreen OpenMapConfigurationEditor(MetaScreen? screen, byte? mapId, Func<byte,IEnumerable<(IMetaParallelPlacableOld button, Vector2 pos)>> widgetBuilder, int mapMask = 0xFFFFFFF, string? altanativeText = null, bool considerInMapId = true)
    {
        if (screen == null) screen = MetaScreen.GenerateWindow(new(7.5f, 4.5f), HudManager.Instance.transform, Vector3.zero, true, false);

        mapId ??= NebulaAPI.AmongUs.MapId;

        MetaWidgetOld widget = new();

        byte Lessen()
        {
            byte id = mapId.Value;
            while (true)
            {
                if (id == 0)
                    id = (byte)(MapCustomizations.Length - 1);
                else
                    id--;
                if (id != 3) return id;//反転マップをスキップ
            }
        }

        byte Increase()
        {
            byte id = mapId.Value;
            while (true)
            {
                if (id == (byte)(MapCustomizations.Length - 1))
                    id = 0;
                else
                    id++;
                if (id != 3) return id;//反転マップをスキップ
            }
        }


        if (altanativeText == null)
        {
            var mapName = Constants.MapNames[mapId.Value];
            if (considerInMapId)
            {
                var inMapId = NebulaAsset.GetInMapId(mapId.Value);
                mapName = NebulaAsset.MapNamesConsideredInMapId[mapId.Value][inMapId];
            }

            widget.Append(new CombinedWidgetOld(
                new MetaWidgetOld.Button(() => OpenMapConfigurationEditor(screen, Lessen(), widgetBuilder, considerInMapId: considerInMapId), new(TextAttributeOld.BoldAttr) { Size = new(0.2f, 0.2f) }) { RawText = "<<" },
                new MetaWidgetOld.Text(TextAttributeOld.BoldAttr) { RawText = mapName },
                new MetaWidgetOld.Button(() => OpenMapConfigurationEditor(screen, Increase(), widgetBuilder, considerInMapId: considerInMapId), new(TextAttributeOld.BoldAttr) { Size = new(0.2f, 0.2f) }) { RawText = ">>" }
                ));
        }
        else
        {
            widget.Append(new MetaWidgetOld.Text(TextAttributeOld.BoldAttr) { RawText = altanativeText, Alignment = IMetaWidgetOld.AlignmentOption.Center });
        }
        if (mapId.Value is 0 or 4) widget.Append(new MetaWidgetOld.VerticalMargin(0.35f));

        widget.Append(MetaWidgetOld.Image.AsMapImage(mapId.Value, 5.6f, widgetBuilder.Invoke(mapId.Value), mapMask));

        screen.SetWidget(widget);

        return screen;
    }

    static public void OpenMapEditor(MetaScreen? screen, byte? mapId = null, bool asEditor = true, bool considerInMapId = true)
    {
        screen = OpenMapConfigurationEditor(screen, mapId, mapId =>
        {
            var inMapId = NebulaAsset.GetInMapId(mapId);
            return MapCustomizations[mapId].Where(c => (c.InMapMask & (1 << inMapId)) != 0).Select(
                c =>
                {
                    if (c.OptionType is MapOptionType.Float)
                    {
                        TMPro.TextMeshPro valueText = null!;
                        IOrderedSharableVariable<float> variable = (c.Entry as IOrderedSharableVariable<float>)!;
                        return ((IMetaParallelPlacableOld)new CombinedWidgetOld(new MetaWidgetOld(
                            new MetaWidgetOld.Text(new(TextAttributeOld.BoldAttrLeft) { Size = new(0.55f, 0.15f) }) { TranslationKey = c.Entry.Name },
                            new MetaWidgetOld.Text(new(TextAttributeOld.BoldAttr) { Size = new(0.55f, 0.28f) }) { RawText = variable.Value.ToString() + Language.Translate("options.sec"), PostBuilder = text => valueText = text }
                            ), asEditor ? MetaWidgetOld.Button.GetTwoWayButton(increment => { variable.ChangeValue(increment); valueText.text = variable.Value.ToString() + Language.Translate("options.sec"); }) : new MetaWidgetOld.VerticalMargin(0f))
                        { PostBuilder = obj => obj.AddComponent<SortingGroup>().sortingOrder = 12 }, c.Position);
                    }
                    else if (c.OptionType is MapOptionType.InMapId)
                    {
                        IOrderedSharableVariable<int> variable = (c.Entry as IOrderedSharableVariable<int>)!;
                        return ((IMetaParallelPlacableOld)new CombinedWidgetOld(
                            new MetaWidgetOld.Text(new(TextAttributeOld.BoldAttr) { Size = new(1.2f, 0.28f) }) { TranslationKey = c.Entry.Name },
                            new MetaWidgetOld.Text(new(TextAttributeOld.BoldAttr) { Size = new(0.2f, 0.28f) }) { RawText = ": " },
                            asEditor ? new MetaWidgetOld.Button(() => { variable.ChangeValue(true); OpenMapEditor(screen, mapId, asEditor, considerInMapId: considerInMapId); }, new(TextAttributeOld.BoldAttr) { Size = new(1.2f, 0.28f) }) { TranslationKey = c.Entry.Name + "." + c.Entry.RpcValue } : new MetaWidgetOld.Text(new(TextAttributeOld.BoldAttr) { Size = new(1.2f, 0.28f) }) { TranslationKey = c.Entry.Name + "." + c.Entry.RpcValue })
                        { PostBuilder = obj => obj.AddComponent<SortingGroup>().sortingOrder = 12 }, c.Position);
                    }
                    else
                    {
                        IOrderedSharableVariable<bool> variable = (c.Entry as IOrderedSharableVariable<bool>)!;
                        return ((IMetaParallelPlacableOld)new MetaWidgetOld.Image(mapCustomizationSprite.GetSprite((int)c.OptionType))
                        {
                            Width = 0.5f,
                            PostBuilder = (renderer) =>
                            {
                                renderer.color = variable.CurrentValue ? Color.white : Color.red.RGBMultiplied(0.45f);
                                var button = renderer.gameObject.SetUpButton(true);
                                button.OnMouseOver.AddListener(() =>
                                {
                                    MetaWidgetOld widget = new();
                                    widget.Append(new MetaWidgetOld.VariableText(TextAttributeOld.BoldAttr) { Alignment = IMetaWidgetOld.AlignmentOption.Left, TranslationKey = c.Entry.Name });
                                    widget.Append(new MetaWidgetOld.WrappedWidget(ConfigurationAssets.GetOptionOverlay(c.Entry.Name)?.Invoke() ?? new GUIEmptyWidget()));
                                    if (c.AdminIndex != -1) widget.Append(new MetaWidgetOld.VariableText(TextAttributeOld.ContentAttr) { Alignment = IMetaWidgetOld.AlignmentOption.Left, TranslationKey = "options.map.customization.admin." + (asEditor ? "editor" : "viewer") });
                                    NebulaManager.Instance.SetHelpWidget(button, widget);
                                });
                                button.OnMouseOut.AddListener(() => NebulaManager.Instance.HideHelpWidgetIf(button));
                                if (asEditor)
                                {
                                    button.OnClick.AddListener(() =>
                                    {
                                        variable.ChangeValue(true);
                                        if (c.RequiresReopening)
                                        {
                                            OpenMapEditor(screen, mapId, asEditor, considerInMapId: considerInMapId);
                                        }
                                        else
                                        {
                                            renderer.color = variable.CurrentValue ? Color.white : Color.red.RGBMultiplied(0.45f);
                                        }
                                    });

                                    if (c.AdminIndex != -1)
                                    {
                                        button.gameObject.AddComponent<ExtraPassiveBehaviour>().OnRightClicked = () =>
                                        {
                                            OpenAdminEditor(null, mapId, c.AdminIndex, true);
                                        };
                                    }
                                }
                                else
                                {
                                    if (c.AdminIndex != -1)
                                    {
                                        button.OnClick.AddListener(() => { OpenAdminEditor(null, mapId, c.AdminIndex, false); });
                                    }
                                }
                                var collider = button.gameObject.AddComponent<BoxCollider2D>();
                                collider.isTrigger = true;
                                collider.size = new(0.5f, 0.5f);


                            }
                        }, c.Position);
                    }
                    ;
                });
        }, considerInMapId: considerInMapId);
    }

    static public readonly ISharableVariable<int>[][] AdminRoomOptions = [
        [NebulaAPI.Configurations.SharableVariable("options.map.customization.skeld.adminRooms", 0xFFFFFFF, 0xFFFFFFF)],
        [NebulaAPI.Configurations.SharableVariable("options.map.customization.mira.adminRooms", 0xFFFFFFF, 0xFFFFFFF)],
        [NebulaAPI.Configurations.SharableVariable("options.map.customization.polus.adminRooms", 0xFFFFFFF, 0xFFFFFFF)],
        [],
        [
            NebulaAPI.Configurations.SharableVariable("options.map.customization.airship.adminRooms.cockpit", 0xFFFFFFF, 0xFFFFFFF),
            NebulaAPI.Configurations.SharableVariable("options.map.customization.airship.adminRooms.record", 0xFFFFFFF, 0xFFFFFFF),
        ],
        [],
        ];
    static public void OpenAdminEditor(MetaScreen? screen, byte mapId, int adminIndex, bool asEditor = true)
    {
        screen = OpenMapConfigurationEditor(screen, mapId, mapId =>
            {
                var rooms = MapData.GetMapData(mapId).AdminRooms;
                var option = AdminRoomOptions[mapId][adminIndex];
                var inMapId = NebulaAsset.GetInMapId(mapId);
                var inMapIdMaskTester = 1 << inMapId;
                if (asEditor)
                {
                    return Helpers.Sequential(rooms.Length).Where(i => (rooms[i].inMapIdMask & inMapIdMaskTester) != 0).Select(i => ((IMetaParallelPlacableOld button, Vector2 pos))(new MetaWidgetOld.WrappedWidget(GUI.API.Button(GUIAlignment.Center, GUI.API.GetAttribute(AttributeAsset.OverlayContent), GUI.API.RawTextComponent(TranslationController.Instance.GetString(rooms[i].room)),
                        _ =>
                        {
                            option.CurrentValue ^= 1 << i;
                            OpenAdminEditor(screen, mapId, adminIndex, asEditor);
                        }, margin: 0.14f)), rooms[i].pos));
                }
                else
                {
                    return Helpers.Sequential(rooms.Length).Where(i => (rooms[i].inMapIdMask & inMapIdMaskTester) != 0 && (option.Value & (1 << i)) != 0).Select(i => ((IMetaParallelPlacableOld button, Vector2 pos))(new MetaWidgetOld.WrappedWidget(GUI.API.RawText(GUIAlignment.Center, GUI.API.GetAttribute(AttributeAsset.OverlayContent), TranslationController.Instance.GetString(rooms[i].room))), rooms[i].pos));
                }
            }, (AdminRoomOptions[mapId][adminIndex].Value << 1), Language.Translate("options.map.admin." + AmongUsUtil.ToMapName(mapId) + "." + adminIndex)
            );
    }
    

    static public void OpenCandidatesFilter(MetaScreen? screen, byte? mapId = null, bool asEditor = true) => OpenMapConfigurationEditor(screen, mapId, mapId => {
        var inMapId = NebulaAsset.GetInMapId(mapId);
        var inMapIdMask = 1 << inMapId;
        return NebulaPreSpawnLocation.Locations[mapId].Where(l => (asEditor || l.Configuration.Value) && (l.InMapIdMask & inMapIdMask) != 0).Select(
            l => ((IMetaParallelPlacableOld)new MetaWidgetOld.Image(mapCustomizationSprite.GetSprite(5))
            {
                Width = 0.5f,
                PostBuilder = (renderer) =>
                {
                    renderer.color = l.Configuration.Value ? Color.white : Color.red.RGBMultiplied(0.65f);
                    var button = renderer.gameObject.SetUpButton(true);
                    button.OnMouseOver.AddListener(() =>
                    {
                        MetaWidgetOld widget = new();
                        widget.Append(new MetaWidgetOld.VariableText(TextAttributeOld.BoldAttr) { Alignment = IMetaWidgetOld.AlignmentOption.Left, TranslationKey = l.GetDisplayName(mapId) });
                        NebulaManager.Instance.SetHelpWidget(button, widget);
                    });
                    button.OnMouseOut.AddListener(() => NebulaManager.Instance.HideHelpWidgetIf(button));
                    if (asEditor) button.OnClick.AddListener(() => { l.Configuration.ChangeValue(true); renderer.color = l.Configuration.Value ? Color.white : Color.red.RGBMultiplied(0.65f); });
                    var collider = button.gameObject.AddComponent<BoxCollider2D>();
                    collider.isTrigger = true;
                    collider.size = new(0.5f, 0.5f);
                }
            }, l.FixedPosition!.Value));
    }
    );
}

/*
[HarmonyPatch(typeof(GameOptionsData), nameof(GameOptionsData.Serialize))]
public static class GameOptionsSerializePatch
{
    static private int NumImpostors = GameOptionsManager.Instance.CurrentGameOptions.NumImpostors;
    public static bool Prefix(GameOptionsData __instance)
    {
        try
        {
            NumImpostors = GameOptionsManager.Instance.CurrentGameOptions.NumImpostors;
            if (NumImpostors == 0)
            {
                GameOptionsManager.Instance.CurrentGameOptions.SetInt(Int32OptionNames.NumImpostors, 1);
            }
            else if (NumImpostors > 3)
            {
                GameOptionsManager.Instance.CurrentGameOptions.SetInt(Int32OptionNames.NumImpostors, 3);
            }
        }
        catch { }
        return true;
    }

    public static void Postfix(GameOptionsData __instance)
    {
        try
        {
            GameOptionsManager.Instance.CurrentGameOptions.SetInt(Int32OptionNames.NumImpostors, NumImpostors);
        }
        catch { }
    }
}
*/