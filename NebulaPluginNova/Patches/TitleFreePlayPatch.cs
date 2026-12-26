using AmongUs.Data;
using AmongUs.GameOptions;
using InnerNet;
using Virial.Events.Lobby;

namespace Nebula.Patches;

internal static class TitleFreePlay
{
    static internal bool IsActive { get; private set; } = false;

    static private byte selectedMapId = 0;
    static private byte lastMapId = 0;
    static private bool isStarting = false;

    static internal void Begin(HostLocalGameButton button, byte mapId)
    {
        if (IsActive) return;

        IsActive = true;
        isStarting = false;
        selectedMapId = mapId;
        MainMenuSetUpPatch.IsLocalGame = true;

        GameOptionsManager.Instance.SwitchGameMode(AmongUs.GameOptions.GameModes.Normal);
        lastMapId = GameOptionsManager.Instance.GameHostOptions.MapId;
        ConfigurationValues.RestoreAll();

        if (!NameTextBehaviour.IsValidName(DataManager.Player.Customization.Name))
        {
            DataManager.Player.Customization.Name = "";
            DataManager.Player.Save();
        }

        button.StartCoroutine(CoConnect(button).WrapToIl2Cpp());
    }

    static internal void End()
    {
        if (!IsActive) return;
        IsActive = false;
        HideCurtain();

        AmongUsClient.Instance.MenuTarget = AmongUsClient.MainMenuTarget.None;

        var current = AmongUsUtil.GetCurrentNormalOption();
        if (current != null) current.MapId = lastMapId;

        var hostOptions = GameOptionsManager.Instance.GameHostOptions;
        if (hostOptions.MapId != lastMapId)
        {
            hostOptions.SetByte(ByteOptionNames.MapId, lastMapId);
            GameOptionsManager.Instance.GameHostOptions = hostOptions;
        }
    }

    static private IEnumerator CoConnect(HostLocalGameButton button)
    {
        var auClient = AmongUsClient.Instance;

        SoundManager.Instance.StopAllSound();
        auClient.NetworkMode = NetworkModes.LocalGame;
        DestroyableSingleton<InnerNetServer>.Instance.StartAsLocalServer();
        auClient.SetEndpoint("127.0.0.1", 22023, false);
        auClient.MainMenuScene = "MainMenu";
        auClient.OnlineScene = "OnlineGame";

        yield return new WaitForSeconds(0.1f);

        var fill = button.FillScreen;
        if (fill)
        {
            fill.gameObject.SetActive(true);
            yield return Effects.ColorFade(fill, Color.clear, Color.black, 0.25f);
        }

        auClient.Connect(MatchMakerModes.HostAndClient, null);
        yield return auClient.WaitForConnectionOrFail();

        if (auClient.mode != MatchMakerModes.None) yield break;

        End();
        SoundManager.Instance.CrossFadeSound("MainBG", button.IntroMusic, 0.5f);
        if (fill) yield return Effects.ColorFade(fill, Color.black, Color.clear, 0.25f);
    }

    private const float MaxLobbyWait = 10f;
    static private GameObject? curtain = null;

    static internal void ShowCurtain()
    {
        if (!IsActive || curtain) return;

        curtain = new GameObject("TitleFreePlayCurtain");
        GameObject.DontDestroyOnLoad(curtain);
        var camera = curtain.AddComponent<Camera>();
        camera.orthographic = true;
        camera.cullingMask = 0;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.depth = 1000f;

        CoWaitIntro(curtain).StartOnProcess();
    }

    static private void HideCurtain()
    {
        if (curtain) GameObject.Destroy(curtain);
        curtain = null;
    }

    static private IEnumerator CoWaitIntro(GameObject myCurtain)
    {
        float lobbyTime = 0f;
        while (myCurtain)
        {
            if (HudManager.InstanceExists && HudManager.Instance.IsIntroDisplayed) break;

            //開始できなければロビーを見せる
            if (!ShipStatus.Instance) lobbyTime += Time.deltaTime;
            if (lobbyTime > MaxLobbyWait) break;
            yield return null;
        }
        if (myCurtain && myCurtain == curtain) HideCurtain();
    }

    static internal void OnLobbyStart() => isStarting = false;

    static internal void OnLobbyUpdate(GameStartManager manager)
    {
        if (!IsActive || isStarting || !GameStartManagerUpdatePatch.LastChecked) return;
        if (!PlayerControl.LocalPlayer.AsBoolFast() || manager.startState != GameStartManager.StartingStates.NotStarting) return;

        isStarting = true;
        manager.StartCoroutine(CoStartGame(manager).WrapToIl2Cpp());
    }

    static private IEnumerator CoStartGame(GameStartManager manager)
    {
        var options = GameOptionsManager.Instance.CurrentGameOptions;
        options.SetByte(ByteOptionNames.MapId, selectedMapId);
        GameManager.Instance.LogicOptions.SyncOptions();

        if (GameStartManagerBeginGame.SpawnDummies()) yield return new WaitForSeconds(0.5f);

        GameOperatorManager.Instance?.Run<LobbyCountdownStartHostEvent>(new(NebulaGameManager.Instance!.GameParameter));
        manager.startState = GameStartManager.StartingStates.Countdown;
        manager.FinallyBegin();
    }
}

[HarmonyPatch(typeof(HostLocalGameButton), nameof(HostLocalGameButton.OnClick))]
file static class TitleFreePlayButtonPatch
{
    static bool Prefix(HostLocalGameButton __instance)
    {
        if (__instance.NetworkMode != NetworkModes.FreePlay) return true;
        TitleFreePlay.Begin(__instance, (byte)AmongUsClient.Instance.TutorialMapId);
        return false;
    }
}

[HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnGameJoined))]
file static class TitleFreePlayJoinedPatch
{
    static void Prefix()
    {
        TitleFreePlay.OnLobbyStart();
        TitleFreePlay.ShowCurtain();
    }
}

[HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.Start))]
file static class TitleFreePlayLobbyStartPatch
{
    static void Postfix() => TitleFreePlay.OnLobbyStart();
}

[HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.Update))]
file static class TitleFreePlayLobbyUpdatePatch
{
    static void Postfix(GameStartManager __instance) => TitleFreePlay.OnLobbyUpdate(__instance);
}

//LANの部屋一覧に載せない
[HarmonyPatch(typeof(InnerDiscover), nameof(InnerDiscover.StartAsServer))]
file static class TitleFreePlayBroadcastPatch
{
    static bool Prefix() => !TitleFreePlay.IsActive;
}
