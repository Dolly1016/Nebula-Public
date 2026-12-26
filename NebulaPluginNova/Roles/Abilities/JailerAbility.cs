using Nebula.Behavior;
using Virial;
using Virial.Events.Game.Minimap;
using Virial.Game;

namespace Nebula.Roles.Abilities;

public class JailerAbility : IGameOperator, ILifespan
{
    bool canIdentifyImpostors, canIdentifyDeadBodies;
    bool canMoveWithMapWatching, canUseAdminOnMeeting;
    bool isShowingJailerMap = false, isShowingTasks = false;

    public List<Func<bool>> parents = [];
    public bool IsDeadObject => parents.Count > 0 && parents.All(p => !p.Invoke());
    public void AddParent(Func<bool> lifespan) => parents.Add(lifespan);

    private static JailerAbility AddAndRegisterAbility(Func<bool> lifespan)
    {
        var ability = new JailerAbility(Impostor.Jailer.CanIdentifyImpostorsOption, Impostor.Jailer.CanIdentifyDeadBodiesOption, Impostor.Jailer.CanMoveWithMapWatchingOption, Impostor.Jailer.CanUseAdminOnMeetingOption);
        ability.Register(ability);
        ability.AddParent(lifespan);
        return ability;
    }

    public static JailerAbility TryAddAndBind(Func<bool> lifespan)
    {
        if(GameOperatorManager.Instance?.AllOperators.Find(op => op is JailerAbility, out var ability) ?? false)
        {
            var jAbility = (ability as JailerAbility)!;
            jAbility.AddParent(lifespan);
            return jAbility;
        }
        else
        {
            return AddAndRegisterAbility(lifespan);
        }
    }

    private JailerAbility(bool canIdentifyImpostors,bool canIdentifyDeadBodies, bool canMoveWithMapWatching,bool canUseAdminOnMeeting)
    {
        this.canIdentifyImpostors = canIdentifyImpostors;
        this.canIdentifyDeadBodies = canIdentifyDeadBodies;
        this.canMoveWithMapWatching = canMoveWithMapWatching;
        this.canUseAdminOnMeeting = canUseAdminOnMeeting;

        var map = MapBehaviour.Instance;
        if (map.AsBoolFast()) GameObject.Destroy(map.gameObject);

        var switchButton = NebulaAPI.Modules.AbilityButton(this, alwaysShow: true)
            .BindKey(Virial.Compat.VirtualKeyInput.Ability, "jailer.switchMap")
            .SetLabel("switchMap")
            .SetImage(new WrapSpriteLoader(() => HudManager.Instance.SabotageButton.graphic.sprite));
        switchButton.Visibility = _ => isShowingJailerMap && AmongUsUtil.MapIsOpen;
        switchButton.OnClick = _ =>
        {
            isShowingTasks = !isShowingTasks;
            UpdateOverlay();
        };
    }

    private void UpdateOverlay()
    {
        var map = MapBehaviour.Instance;
        if (isShowingTasks)
        {
            map.countOverlay.gameObject.SetActive(false);
            map.taskOverlay.Show();
        }
        else
        {
            ShowJailerAdmin(MeetingHud.Instance.AsBoolFast());
        }
    }

    private void ShowJailerAdmin(bool inMeeting)
    {
        var map = MapBehaviour.Instance;
        var countOverlay = map.countOverlay;
        MapBehaviourExtension.InitializeModOption();
        countOverlay.gameObject.SetActive(true);
        if (inMeeting)
            countOverlay.SetModOption(canIdentifyImpostors && (GamePlayer.LocalPlayer?.IsImpostor ?? false), canIdentifyDeadBodies, false, false, mapColor: new Color(0.05f, 0.2f, 1f, 1f));
        else
            countOverlay.SetModOption(canIdentifyImpostors && (GamePlayer.LocalPlayer?.IsImpostor ?? false), canIdentifyDeadBodies, false, false, true, Palette.ImpostorRed);
        countOverlay.SetOptions(true, true);
        ConsoleTimer.MarkAsNonConsoleMinigame();

        map.taskOverlay.Hide();

        if (!inMeeting)
        {
            map.countOverlayAllowsMovement = canMoveWithMapWatching;
            if (!map.countOverlayAllowsMovement) AmongUsLLImpl.LocalPlayer.NetTransform.Halt();
        }
    }

    void OnCloseMap(MapCloseEvent ev)
    {
        isShowingJailerMap = false;
    }

    void OnOpenNormalMap(MapOpenNormalEvent ev)
    {
        if (MeetingHud.Instance.AsBoolFast())
        {
            if (canUseAdminOnMeeting) OpenJailerMap(true);
        }
        else
        {
            OpenJailerMap(false);
        }
    }

    void OnOpenSabotageMap(MapOpenSabotageEvent ev) => OpenJailerMap(false);

    private void OpenJailerMap(bool inMeeting)
    {
        ShowJailerAdmin(inMeeting);
        isShowingJailerMap = true;
        isShowingTasks = false;
    }

    void IGameOperator.OnReleased()
    {
        var map = MapBehaviour.Instance;
        if (map.AsBoolFast()) GameObject.Destroy(map.gameObject);
    }

    void OnMapInstantiated(MapInstantiateEvent ev)
    {
        Transform roomNames;
        if (NebulaAPI.AmongUs.MapId == 0) roomNames = MapBehaviour.Instance.transform.FindChild("RoomNames (1)");
        else roomNames = MapBehaviour.Instance.transform.FindChild("RoomNames");

        OptimizeMap(roomNames, MapBehaviour.Instance.countOverlay, MapBehaviour.Instance.infectedOverlay);
    }

    public static void OptimizeMap(Transform roomNames, MapCountOverlay countOverlay, InfectedOverlay infectedOverlay)
    {
        for (int i = 0; i < infectedOverlay.transform.childCount; i++) infectedOverlay.transform.GetChild(i).transform.localScale *= 0.8f;
        foreach (var c in countOverlay.CountAreas) c.YOffset *= -1f;

        switch (NebulaAPI.AmongUs.MapId)
        {
            case 0:
                OptimizeMapSkeld(roomNames, countOverlay, infectedOverlay);
                break;
            case 1:
                OptimizeMapMira(roomNames, countOverlay, infectedOverlay);
                break;
            case 2:
                OptimizeMapPolus(roomNames, countOverlay, infectedOverlay);
                break;
            case 4:
                OptimizeMapAirship(roomNames, countOverlay, infectedOverlay);
                break;
        }
    }

    private static void OptimizeMapSkeld(Transform roomNames, MapCountOverlay countOverlay, InfectedOverlay infectedOverlay)
    {
        roomNames.GetChild(13).localPosition += new Vector3(0f, 0.1f, 0f);

        infectedOverlay.transform.GetChild(4).localPosition += new Vector3(0.07f, 0.2f, 0f);

        countOverlay.transform.GetChild(0).localPosition += new Vector3(0f, -0.75f, 0f);
        countOverlay.transform.GetChild(1).localPosition += new Vector3(0f, -0.75f, 0f);
        countOverlay.transform.GetChild(2).localPosition += new Vector3(0f, -0.75f, 0f);
        countOverlay.transform.GetChild(3).localPosition += new Vector3(0f, -0.75f, 0f);
        countOverlay.transform.GetChild(4).localPosition += new Vector3(0f, -0.75f, 0f);
        countOverlay.transform.GetChild(5).localPosition += new Vector3(0f, -0.75f, 0f);
        countOverlay.transform.GetChild(9).localPosition += new Vector3(0f, -0.55f, 0f);
        countOverlay.transform.GetChild(10).localPosition += new Vector3(0f, -0.75f, 0f);
        countOverlay.transform.GetChild(12).localPosition += new Vector3(0f, -0.75f, 0f);
        countOverlay.transform.GetChild(13).localPosition += new Vector3(0f, -0.42f, 0f);
    }

    private static void OptimizeMapMira(Transform roomNames, MapCountOverlay countOverlay, InfectedOverlay infectedOverlay)
    {
        roomNames.GetChild(2).localPosition += new Vector3(0f, 0.15f, 0f);
        roomNames.GetChild(7).localPosition += new Vector3(0f, 0.15f, 0f);

        infectedOverlay.transform.GetChild(0).localPosition += new Vector3(0f, 0.24f, 0f);
        infectedOverlay.transform.GetChild(1).localPosition += new Vector3(0.45f, 0.5f, 0f);
        infectedOverlay.transform.GetChild(2).localPosition += new Vector3(-0.1f, 0.43f, 0f);
        infectedOverlay.transform.GetChild(3).localPosition += new Vector3(0.6f, 0.25f, 0f);

        countOverlay.transform.GetChild(3).localPosition += new Vector3(0f, -0.2f, 0f);
        countOverlay.transform.GetChild(5).localPosition += new Vector3(0f, -0.6f, 0f);
        countOverlay.transform.GetChild(9).localPosition += new Vector3(0f, -0.45f, 0f);
        countOverlay.transform.GetChild(10).localPosition += new Vector3(0.05f, -0.3f, 0f);
    }

    private static void OptimizeMapPolus(Transform romeNames, MapCountOverlay countOverlay, InfectedOverlay infectedOverlay)
    {
        romeNames.GetChild(1).localPosition += new Vector3(0f, 0.35f, 0f);
        romeNames.GetChild(3).localPosition += new Vector3(0f, 0.35f, 0f);
        romeNames.GetChild(7).localPosition += new Vector3(0f, 0.35f, 0f);

        infectedOverlay.transform.GetChild(0).localPosition += new Vector3(0f, 0.4f, 0f);
        infectedOverlay.transform.GetChild(1).localPosition += new Vector3(-1f, 0.4f, 0f);
        infectedOverlay.transform.GetChild(3).localPosition += new Vector3(0.6f, 0.3f, 0f);
        infectedOverlay.transform.GetChild(4).localPosition += new Vector3(-0.5f, 0.3f, 0f);
        infectedOverlay.transform.GetChild(5).localPosition += new Vector3(0f, 0.28f, 0f);
        infectedOverlay.transform.GetChild(6).localPosition += new Vector3(0f, 0.4f, 0f);

        countOverlay.transform.GetChild(0).localPosition += new Vector3(0f, 0.1f, 0f);
        countOverlay.transform.GetChild(1).localPosition += new Vector3(0.55f, -0.9f, 0f);
        countOverlay.transform.GetChild(2).localPosition += new Vector3(0f, -0.1f, 0f);
        countOverlay.transform.GetChild(3).localPosition += new Vector3(0f, -0.2f, 0f);
        countOverlay.transform.GetChild(4).localPosition += new Vector3(0.0f, 0f, 0f);
        countOverlay.transform.GetChild(5).localPosition += new Vector3(0.0f, -0.15f, 0f);
        countOverlay.transform.GetChild(6).localPosition += new Vector3(0.0f, -0.15f, 0f);
        countOverlay.transform.GetChild(7).localPosition += new Vector3(0.0f, 0f, 0f);
        countOverlay.transform.GetChild(8).localPosition += new Vector3(0.0f, -0.15f, 0f);
        countOverlay.transform.GetChild(9).localPosition += new Vector3(0f, 0.1f, 0f);
        countOverlay.transform.GetChild(10).localPosition += new Vector3(0f, -0.1f, 0f);
    }

    private static void OptimizeMapAirship(Transform romeNames, MapCountOverlay countOverlay, InfectedOverlay infectedOverlay)
    {
        romeNames.GetChild(0).localPosition += new Vector3(0f, 0.2f, 0f);
        romeNames.GetChild(2).localPosition += new Vector3(0f, 0.2f, 0f);
        romeNames.GetChild(3).localPosition += new Vector3(0f, 0.25f, 0f);
        romeNames.GetChild(8).localPosition += new Vector3(0f, 0.3f, 0f);
        romeNames.GetChild(11).localPosition += new Vector3(0f, 0.1f, 0f);
        romeNames.GetChild(15).localPosition += new Vector3(0f, 0.1f, 0f);

        infectedOverlay.transform.GetChild(0).localPosition += new Vector3(0f, -0.15f, 0f);
        infectedOverlay.transform.GetChild(1).localPosition += new Vector3(-0.12f, 0.35f, 0f);
        infectedOverlay.transform.GetChild(2).localPosition += new Vector3(0f, 0.15f, 0f);
        infectedOverlay.transform.GetChild(3).localPosition += new Vector3(0f, 0.15f, 0f);
        infectedOverlay.transform.GetChild(4).localPosition += new Vector3(0.02f, 0.3f, 0f);
        infectedOverlay.transform.GetChild(5).localPosition += new Vector3(0.06f, 0.12f, 0f);
        infectedOverlay.transform.GetChild(6).localPosition += new Vector3(0f, 0.35f, 0f);
        infectedOverlay.transform.GetChild(7).localPosition += new Vector3(0f, 0.25f, 0f);

        countOverlay.transform.GetChild(2).localPosition += new Vector3(-0.2f, -0.4f, 0f);
        countOverlay.transform.GetChild(3).localPosition += new Vector3(0.05f, -0.2f, 0f);
        countOverlay.transform.GetChild(5).localPosition += new Vector3(0.06f, -0.25f, 0f);
        countOverlay.transform.GetChild(6).localPosition += new Vector3(0f, -0.28f, 0f);
        if (GeneralConfigurations.AirshipLoungeDoorOption.Value || GeneralConfigurations.AirshipLoungeStorageDoorOption.Value) countOverlay.transform.GetChild(7).localPosition += new Vector3(0f, 0.55f, 0f);
        if (GeneralConfigurations.AirshipSecurityDeckDoorOption.Value || GeneralConfigurations.AirshipSecurityKitchenDoorOption.Value || GeneralConfigurations.AirshipSecurityElecDoorOption.Value) countOverlay.transform.GetChild(15).localPosition += new Vector3(0f, -0.47f, 0f);
        countOverlay.transform.GetChild(16).localPosition += new Vector3(0.15f, -0.3f, 0f);
        countOverlay.transform.GetChild(17).localPosition += new Vector3(-0.1f, -0.5f, 0f);
        if (GeneralConfigurations.AirshipVentilationDoorOption.Value) countOverlay.transform.GetChild(18).localPosition += new Vector3(0f, -0.18f, 0f);

        if (SelectiveBlackout.IsEnabled)
        {
            romeNames.GetChild(7).localPosition += new Vector3(0f, 0.09f, 0f);
            romeNames.GetChild(13).localPosition += new Vector3(0f, 0.3f, 0f);
            countOverlay.transform.GetChild(12).localPosition += new Vector3(0f, -0.25f, 0f);
            countOverlay.transform.GetChild(14).localPosition += new Vector3(0f, -0.15f, 0f);
            if (infectedOverlay.transform.TryFindChild(out var cargoBay, "BlackoutCargoBay")) cargoBay.localPosition += new Vector3(0f, 0.24f, 0f);
            if (infectedOverlay.transform.TryFindChild(out var viewingDeck, "BlackoutViewingDeck")) viewingDeck.localPosition += new Vector3(0f, 0.27f, 0f);
        }
    }
}
