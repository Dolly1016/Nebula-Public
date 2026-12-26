using Nebula.Modules.Cosmetics;
using Nebula.Behavior;
using Nebula.Game.Statistics;
using Nebula.Modules.Logging;
using Nebula.Roles.Modifier;
using System.Reflection;
using UnityEngine.AI;
using UnityEngine.Rendering;
using Virial;
using Virial.Assignable;
using Virial.Events.Game;
using Virial.Game;
using Virial.Media;
using Virial.Runtime;
using Virial.Text;

namespace Nebula.Game;

[NebulaRPCHolder]
[NebulaPreprocess(PreprocessPhase.PostRoles)]
public class NebulaGameEnd
{
    static private VColor InvalidColor = new VColor(72f / 255f, 78f / 255f, 84f / 255f);
    static public readonly GameEnd CrewmateWin = new(16, "crewmate", VColor.CrewmateColor, 16);
    static public readonly GameEnd ImpostorWin = new(17, "impostor", VColor.ImpostorColor, 16);
    static public readonly GameEnd JackalWin = new(26, "jackal", Roles.Neutral.Jackal.MyRole.Color, 18);
    static public readonly GameEnd VultureWin = new(24, "vulture", Roles.Neutral.Vulture.MyRole.Color, 32);
    static public readonly GameEnd JesterWin = new(25, "jester", Roles.Neutral.Jester.MyRole.Color, 32);
    static public readonly GameEnd ArsonistWin = new(27, "arsonist", Roles.Neutral.Arsonist.MyRole.Color, 32);
    static public readonly GameEnd LoversWin = new(28, "lover", Roles.Modifier.Lover.MyRole.Color, 19);
    static public readonly GameEnd PaparazzoWin = new(29, "paparazzo", Roles.Neutral.Paparazzo.MyRole.Color, 31);
    static public readonly GameEnd AvengerWin = new(30, "avenger", Roles.Neutral.Avenger.MyRole.Color, 64);
    static public readonly GameEnd DancerWin = new(31, "dancer", Roles.Neutral.Dancer.MyRole.Color, 30);
    static public readonly GameEnd ScarletWin = new(32, "scarlet", Roles.Neutral.Scarlet.MyRole.Color, 63);
    static public readonly GameEnd SpectreWin = new(33, "spectre", Roles.Neutral.Spectre.MyRole.Color, 62);
    static public readonly GameEnd TrilemmaWin = new(34, "trilemma", Roles.Modifier.Trilemma.MyRole.Color, 61);
    static public readonly GameEnd GamblerWin = new(35, "gambler", Roles.Neutral.Gambler.MyRole.Color, 29);
    static public readonly GameEnd TyrantWin = new(36, "tyrant", Roles.Neutral.Tyrant.MyRole.Color, 20);
    static public readonly GameEnd VanityWin = new(37, "vanity", Roles.Neutral.Vanity.MyRole.Color, 18);
    static public readonly GameEnd PlagueWin = new(38, "plague", Roles.Neutral.Plague.MyRole.Color, 31);
    static public readonly GameEnd HavocWin = new(39, "havoc", Roles.Neutral.Havoc.MyRole.Color, 18);
    static public readonly GameEnd SuperstarWin = new(40, "superstar", Roles.Neutral.Superstar.MyRole.Color, 32);
    static public readonly GameEnd NemesisWin = new(41, "nemesis", Roles.Neutral.Nemesis.MyRole.Color, 32);
    static public readonly GameEnd GameEnd = new(62, "gameEnd", VColor.CrewmateColor, 128) { AlternativeClip = () => NebulaAsset.GetAudioClip(NebulaAudioClip.AeroGuesserGameEnd)};
    static public readonly GameEnd NoGame = new(63, "nogame", InvalidColor, 128) { AllowWin = false };

    static public readonly ExtraWin ExtraLoversWin = new(0, "lover", Roles.Modifier.Lover.MyRole.Color);
    static public readonly ExtraWin ExtraObsessionalWin = new(1, "obsessional", Roles.Modifier.Obsessional.MyRole.Color);
    static public readonly ExtraWin ExtraGrudgeWin = new(2, "grudge", Roles.Ghost.Neutral.Grudge.MyRole.Color);
    static public readonly ExtraWin ExtraTrilemmaWin = new(3, "trilemma", Roles.Modifier.Trilemma.MyRole.Color);
    static public readonly ExtraWin ExtraVanityWin = new(4, "vanity", Roles.Neutral.Vanity.MyRole.Color);
    static public readonly ExtraWin ExtraOpportunistWin = new(5, "opportunist", Roles.Neutral.Opportunist.MyRole.Color);

    static internal CommunicableTextTag PhaseCheckWin = null!, PhaseBlockWin = null!;
    static internal CommunicableTextTag[] PhaseExtraWin = null!;

    static void Preprocess(NebulaPreprocessor preprocessor)
    {
        PhaseCheckWin = preprocessor.RegisterCommunicableText("end.phase.checkWin");
        PhaseBlockWin = preprocessor.RegisterCommunicableText("end.phase.blockWin");
        PhaseExtraWin = Enumerable.Range(0, (int)ExtraWinCheckPhase.PhaseMax)
            .Select(i => preprocessor.RegisterCommunicableText("end.phase.extraWin" + i)).ToArray();

        NebulaAPI.KnowledgeBase.RegisterSpecialGameEnd(ScarletWin, Roles.Neutral.Scarlet.PriorityOnOverwritingAvenger);

        //Tipsの追加
        string ImpostorTeam(string text) => text.Replace("%IMPOSTOR%", Language.Translate("document.tip.winCond.teams.impostor").Color(Roles.Impostor.Impostor.MyTeam.Color));
        string JackalTeam(string text) => text.Replace("%JACKAL%", Language.Translate("document.tip.winCond.teams.jackal").Color(Roles.Neutral.Jackal.MyTeam.Color));
        string LoverTeam(string text) => text.Replace("%LOVER%", Language.Translate("document.tip.winCond.teams.lover").Color((Roles.Modifier.Lover.MyRole as DefinedAssignable).Color));
        RegisterWinCondTip(CrewmateWin, () => true, "crewmate.task");
        RegisterWinCondTip(CrewmateWin, () => true, "crewmate.exile", text => ImpostorTeam(JackalTeam(text)));
        RegisterWinCondTip(ImpostorWin, () => true, "impostor.kill", text => ImpostorTeam(JackalTeam(LoverTeam(text))));
        //RegisterWinCondTip(ImpostorWin, () => true, "impostor.extinction", text => LoverTeam(text));
        RegisterWinCondTip(ImpostorWin, () => true, "impostor.sabotage");
        RegisterWinCondTip(JackalWin, () => (Roles.Neutral.Jackal.MyRole as ISpawnable).CanSpawnInCurrentGame, "jackal.kill", text => ImpostorTeam(JackalTeam(LoverTeam(text))));
        RegisterWinCondTip(JackalWin, () => (Roles.Neutral.Jackal.MyRole as ISpawnable).CanSpawnInCurrentGame, "jackal.extinction", text => LoverTeam(text));
        RegisterWinCondTip(JesterWin, () => (Roles.Neutral.Jester.MyRole as ISpawnable).CanSpawnInCurrentGame, "jester");
        RegisterWinCondTip(GamblerWin, () => (Roles.Neutral.Gambler.MyRole as ISpawnable).CanSpawnInCurrentGame, "gambler", text => text.Replace("%NUM%", Roles.Neutral.Gambler.GoalChipsOption.GetValue().ToString()));
        RegisterWinCondTip(VultureWin, () => GeneralConfigurations.NeutralSpawnable && (Roles.Neutral.Vulture.MyRole as ISpawnable).CanSpawnInCurrentGame, "vulture");
        RegisterWinCondTip(ArsonistWin, () => GeneralConfigurations.NeutralSpawnable && (Roles.Neutral.Arsonist.MyRole as ISpawnable).CanSpawnInCurrentGame, "arsonist");
        RegisterWinCondTip(PaparazzoWin, () => GeneralConfigurations.NeutralSpawnable && (Roles.Neutral.Paparazzo.MyRole as ISpawnable).CanSpawnInCurrentGame, "paparazzo");
        RegisterWinCondTip(ScarletWin, () => GeneralConfigurations.NeutralSpawnable && (Roles.Neutral.Scarlet.MyRole as ISpawnable).CanSpawnInCurrentGame, "scarlet");
        RegisterWinCondTip(LoversWin, () => (Roles.Modifier.Lover.MyRole as ISpawnable).CanSpawnInCurrentGame || (Roles.Impostor.Cupid.MyRole as ISpawnable).CanSpawnInCurrentGame, "lovers.normal");
        RegisterWinCondTip(LoversWin, () => ((Roles.Modifier.Lover.MyRole as ISpawnable).CanSpawnInCurrentGame || (Roles.Impostor.Cupid.MyRole as ISpawnable).CanSpawnInCurrentGame) && Roles.Modifier.Lover.AllowExtraWinOption, "lovers.extra");
        RegisterWinCondTip(AvengerWin, () => ((Roles.Modifier.Lover.MyRole as ISpawnable).CanSpawnInCurrentGame || (Roles.Impostor.Cupid.MyRole as ISpawnable).CanSpawnInCurrentGame) && Roles.Modifier.Lover.AvengerModeOption, "avenger");
        RegisterWinCondTip(DancerWin, () => GeneralConfigurations.NeutralSpawnable && (Roles.Neutral.Dancer.MyRole as ISpawnable).CanSpawnInCurrentGame, "dancer");
        RegisterWinCondTip(SpectreWin, () => (Roles.Neutral.Spectre.MyRole as ISpawnable).CanSpawnInCurrentGame, "spectre");
        RegisterWinCondTip(TrilemmaWin, () => (Roles.Modifier.Trilemma.MyRole as ISpawnable).CanSpawnInCurrentGame && Roles.Modifier.Trilemma.WinConditionOption.GetValue() == 2, "trilemma");
        RegisterWinCondTip(TyrantWin, () => (Roles.Neutral.Tyrant.MyRole as ISpawnable).CanSpawnInCurrentGame, "tyrant", text => text.Replace("%NUM%", Roles.Neutral.Tyrant.RequiredKillingToWin.ToString()));
        RegisterWinCondTip(VanityWin, () => (Roles.Neutral.Vanity.MyRole as ISpawnable).CanSpawnInCurrentGame && Roles.Neutral.Vanity.IndependentTeamOption, "vanity.kill");
        RegisterWinCondTip(VanityWin, () => (Roles.Neutral.Vanity.MyRole as ISpawnable).CanSpawnInCurrentGame && Roles.Neutral.Vanity.IndependentTeamOption, "vanity.extra.crewOnly", text => { if (!Roles.Neutral.Vanity.CanExtraWinEvenIfVanityDied) text += "<br>" + Language.Translate("document.tip.winCond.vanity.extra.surviveCond"); return text; });
        RegisterWinCondTip(VanityWin, () => (Roles.Neutral.Vanity.MyRole as ISpawnable).CanSpawnInCurrentGame && !Roles.Neutral.Vanity.IndependentTeamOption, "vanity.extra", text => { if (!Roles.Neutral.Vanity.CanExtraWinEvenIfVanityDied) text += "<br>" + Language.Translate("document.tip.winCond.vanity.extra.surviveCond"); return text; });
        RegisterWinCondTip(PlagueWin, () => (Roles.Neutral.Plague.MyRole as ISpawnable).CanSpawnInCurrentGame, "plague");
        RegisterWinCondTip(HavocWin, () => (Roles.Neutral.Havoc.MyRole as ISpawnable).CanSpawnInCurrentGame, "havoc");
        RegisterWinCondTip(SuperstarWin, () => GeneralConfigurations.NeutralSpawnable && (Roles.Neutral.Superstar.MyRole as ISpawnable).CanSpawnInCurrentGame, "superstar");
        RegisterWinCondTip(NemesisWin, () => GeneralConfigurations.NeutralSpawnable && (Roles.Neutral.Nemesis.MyRole as ISpawnable).CanSpawnInCurrentGame, "nemesis", text => text.Replace("%NUM%", Roles.Neutral.Nemesis.NumOfGuessToWinOption.GetValue().ToString()));
    }

    private static void RegisterWinCondTip(GameEnd gameEnd, Func<bool> predicate, string name, Func<string,string>? decorator = null)
    {
        NebulaAPI.RegisterTip(new WinConditionTip(gameEnd, predicate, () => Language.Translate("document.tip.winCond." + name + ".title"), () =>
        {
            string text = Language.Translate("document.tip.winCond." + name);
            return decorator?.Invoke(text) ?? text;
        }));
    }

    private readonly static RemoteProcess<((byte conditionId, int winnersMask,ulong extraWinMask, GameEndReason endReason, GameEndDetail detail)[] stages, float transitionDelay)> RpcEndGame = new(
       "EndGame",
       (message, isCalledByMe) =>
       {
           if (NebulaGameManager.Instance != null)
           {
               var stages = message.stages.Select(info =>
               {
                   var end = GameEnd.TryGet(info.conditionId, out var e) ? e : NebulaGameEnd.NoGame;

                   EditableBitMask<ExtraWin> extraWin = new HashSetMask<ExtraWin>();
                   foreach (var exW in ExtraWin.AllExtraWins) if ((exW.ExtraWinMask & info.extraWinMask) != 0) extraWin.Add(exW);

                   return new GameEndStage(end, info.endReason, BitMasks.AsPlayer((uint)info.winnersMask), extraWin, info.detail);
               }).ToArray();

               NebulaGameManager.Instance.EndState ??= new EndState(stages) { TransitionDelay = message.transitionDelay };
               try
               {
                   NebulaGameManager.Instance.OnGameEnd();
               }catch(Exception ex)
               {
                   LogUtils.WriteToConsole(ex.ToString());
               }
               GameOperatorManager.Instance?.Run(new GameEndEvent(NebulaGameManager.Instance, NebulaGameManager.Instance.EndState));
               NebulaGameManager.Instance.ToGameEnd();
           }
       }
       );

    public static bool RpcSendGameEnd(IEnumerable<(byte winConditionId, int winnersMask, ulong extraWinMask, GameEndReason endReason, GameEndDetail detail)> endInfo, float transitionDelay = 0f)
    {
        if (NebulaGameManager.Instance?.EndState != null) return false;
        RpcEndGame.Invoke((endInfo.ToArray(), transitionDelay));
        return true;
    }
}

public class LastGameHistory
{
    static public MetaWidgetOld? LastWidget = null;
    static public IArchivedGame? ArchivedGame = null;

    public static void SetHistory(TMPro.TMP_FontAsset font, IMetaWidgetOld roleWidget, string endCondition, IArchivedGame archivedGame)
    {
        LastWidget = new MetaWidgetOld(new MetaWidgetOld.Text(new(TextAttributeOld.BoldAttrLeft) { Font = font }) { RawText = endCondition }, new MetaWidgetOld.VerticalMargin(0.15f), roleWidget);
        ArchivedGame = archivedGame;
    }

    public static Texture2D GenerateTexture()
    {
        var gameObject = UnityHelper.CreateObject("History", null, VVector3.Zero, 30);

        float height = LastWidget!.Generate(gameObject, VVector2.Zero,new VVector2(10f,10f),out var width);

        gameObject.ForEachAllChildren(obj => obj.layer = 30);

        var camObject = UnityHelper.CreateObject("Cam", null, new((width.min + width.max) * 0.5f, -height * 0.5f, -10f));

        Camera cam = camObject.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = (height + 0.35f) * 0.5f;
        cam.transform.localScale = Vector3.one;
        cam.clearFlags = CameraClearFlags.Color;
        cam.backgroundColor = Color.black;
        cam.cullingMask = 1 << 30;
        cam.enabled = true;

        RenderTexture rt = new RenderTexture((int)((width.max - width.min) * 100f), (int)(height * 100f), 16);
        rt.Create();

        cam.targetTexture = rt;
        cam.Render();

        RenderTexture.active = cam.targetTexture;
        Texture2D texture2D = new Texture2D(rt.width, rt.height, TextureFormat.ARGB32, false, false);
        texture2D.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        texture2D.Apply(false, false);

        RenderTexture.active = null;
        cam.targetTexture = null;
        GameObject.Destroy(rt);
        GameObject.Destroy(gameObject);
        GameObject.Destroy(camObject);

        return texture2D;
    }

    public static void SaveResult(string path)
    {
        File.WriteAllBytesAsync(path, GenerateTexture().EncodeToPNG());
    }

    private static MetaScreen lastStatisticsScreen = null!;
    public static bool ScreenIsVisible => lastStatisticsScreen;
    public static void ShowLastGameStatistics()
    {
        if (ArchivedGame == null) return;

        HudManager hud = HudManager.Instance;
        var window = MetaScreen.GenerateWindow(new(6.7f, 4.2f), hud.transform, VVector3.Zero, true, false, false, false);
        window.GetComponent<SortingGroup>().enabled = false;
        lastStatisticsScreen = window;

        var viewer = UnityHelper.CreateObject<GameStatisticsViewer>("Statistics", window.transform, new(0f, 2.5f, -20f), LayerExpansion.GetUILayer());
        var mapAsset = VanillaAsset.MapAsset[ArchivedGame.MapId];
        viewer.Initialize(ArchivedGame, hud.IntroPrefab.PlayerPrefab, mapAsset.MapPrefab, mapAsset.MapScale, hud.IntroPrefab.TeamTitle, true, 0f);

        if (LastWidget != null)
        {
            {
                var buttonRenderer = UnityHelper.CreateObject<SpriteRenderer>("InfoButton", window.transform, new(-2.9f, 2.5f, -50f), out var buttonRendererObj, LayerExpansion.GetUILayer());
                buttonRenderer.sprite = EndGameManagerSetUpPatch.InfoButtonSprite.GetSprite(0);
                var button = buttonRendererObj.SetUpButton(false, buttonRenderer);
                button.OnMouseOver.AddListener(() => NebulaManager.Instance.SetHelpWidget(button, LastWidget));
                button.OnMouseOut.AddListener(() => NebulaManager.Instance.HideHelpWidgetIf(button));
                buttonRendererObj.AddComponent<BoxCollider2D>().size = new(0.3f, 0.3f);
            }

#if PC
            {
                var buttonRenderer = UnityHelper.CreateObject<SpriteRenderer>("BrowserButton", window.transform, new(-3.27f, 2.5f, -50f), out var buttonRendererObj, LayerExpansion.GetUILayer());
                buttonRenderer.sprite = EndGameManagerSetUpPatch.InfoButtonSprite.GetSprite(1);
                var button = buttonRendererObj.SetUpButton(false, buttonRenderer);
                EndGameManagerSetUpPatch.SetUpAsHistoryBrowserButton(button);
                buttonRendererObj.AddComponent<BoxCollider2D>().size = new(0.3f, 0.3f);
            }
#endif
        }
    }
}


[HarmonyPatch(typeof(EndGameManager), nameof(EndGameManager.SetEverythingUp))]
public class EndGameManagerSetUpPatch
{
#if PC
    static private bool SendDiscordWebhook(byte[] pngImage)
    {
        try
        {
            using MultipartFormDataContent content = new()
            {
                // { new FormUrlEncodedContent([new("content", "テスト")]) },
                { new ByteArrayContent(pngImage), "file", "image.png" }
            };
            var awaiter = NebulaPlugin.HttpClient.PostAsync(Helpers.ConvertUrl(ClientOption.WebhookOption.url), content).GetAwaiter();
            awaiter.GetResult();
            return true;
        }catch(Exception e)
        {
            NebulaLogger.Instance.Error("Failed to send webhook. \n" + e.ToString());
            return false;
        }
    }
#endif


    static internal MultiImage InfoButtonSprite = DividedSpriteLoader.FromResource("Nebula.Resources.InformationButton.png", 100f, 2, 1);
    static Image DiscordButtonSprite = SpriteLoader.FromResource("Nebula.Resources.DiscordIcon.png", 100f);

    private static IMetaWidgetOld GetRoleContent(TMPro.TMP_FontAsset font, bool showWebAnnouncement = false)
    {
        MetaWidgetOld widget = new();

        NebulaGameManager.Instance?.ChangeToSpectator();

        string? alternativeText = NebulaGameManager.Instance?.GameMode?.GetAlternativePlayerStatusText();
        List<(string name, string state, string task, string role)> players = [];
        foreach (var p in NebulaGameManager.Instance!.AllPlayerInfo)
        {
            //Name Text
            string nameText = p.Name.Color(NebulaGameManager.Instance.EndState!.Winners.Test(p) ? VColor.Yellow : VColor.White);
            if (p.TryGetModifier<ExtraMission.Instance>(out var mission)) nameText += (" <size=60%>(" + (mission.target?.Name ?? "ERROR") + ")</size>").Color(ExtraMission.MyRole.Color);
            if (p.TryGetModifier<Obsessional.Instance>(out var obsessional)) nameText += (" <size=60%>(" + (obsessional.Obsession?.Name ?? "ERROR") + ")</size>").Color(Obsessional.MyRole.Color);

            string stateText = p.Unbox().GetStateText();
            
            string taskText = ResultText.TaskText(p);

            //Role Text
            string roleText = "\u200B" + ResultText.RoleText(NebulaGameManager.Instance.RoleHistory, p.PlayerId);
            players.Add((nameText, stateText, taskText, roleText));
        }

        widget.Append(new MetaWidgetOld.VariableText(new TextAttributeOld(TextAttributeOld.BoldAttr) { Font = font, Size = new(8f, 5f), Alignment = TMPro.TextAlignmentOptions.Left }.EditFontSize(1.1f, 1.1f, 1.1f))
        { Alignment = IMetaWidgetOld.AlignmentOption.Left,
        PreResizeBuilder = t =>
        {
            t.fontSizeMax = 1.4f;
            t.fontSize = 1.4f;

            if(alternativeText != null)
            {
                t.text = alternativeText;
                return;
            }

            (float nameMax, float stateMax, float taskMax, float roleMax) = (0f, 0f, 0f, 0f);

            float coeff = t.fontSize / t.font.faceInfo.pointSize * t.font.faceInfo.scale * 10f;
            foreach (var p in players)
            {
                nameMax = Mathn.Max(t.GetPreferredValues(p.name).x / coeff, nameMax);
                stateMax = Mathn.Max(t.GetPreferredValues(p.state).x / coeff, stateMax);
                taskMax = Mathn.Max(t.GetPreferredValues(p.task).x / coeff, taskMax);
                roleMax = Mathn.Max(t.GetPreferredValues(p.role).x / coeff, roleMax);
            }

            float indent = 0;
            indent += (float)(nameMax) + 5.5f;
            string afterNameIndent = $"<indent={indent:F3}em>";
            indent += (float)(taskMax) + 2.3f;
            string afterTaskIndent = $"<indent={indent:F3}em>";
            indent += (float)(stateMax) + 6f;
            string afterStateIndent = $"<indent={indent:F3}em>";

            t.fontSizeMax = 1.4f;
            t.fontSize = 1.4f;
            t.text = string.Join("\n", players.Select(p => $"{p.name}{afterNameIndent}{p.task}</indent>{afterTaskIndent}{p.state}</indent>{afterStateIndent}{p.role}</indent>"));
        }
        });

        return widget;
    }

#if PC
    internal static void SetUpAsHistoryBrowserButton(PassiveButton button)
    {
        var isSteam = Constants.GetPlatformType() == Platforms.StandaloneSteamPC;
        var nebulaPreloader = isSteam ? Type.GetType("Nebula.Preloader.SteamOverlay, NebulaPreloader") : null;
        var method = nebulaPreloader?.GetMethod("OpenWebPage", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        var canUseInGameBrowser = method != null;

        button.OnMouseOver.AddListener(() => NebulaManager.Instance.SetHelpWidget(button, Language.Translate(canUseInGameBrowser ?  "end.browser.steam" : "end.browser")));
        button.OnMouseOut.AddListener(() => NebulaManager.Instance.HideHelpWidgetIf(button));
        button.OnClick.AddListener(() => { if (Nebula.Http.NebulaHttpServer.Start())
            {
                if (canUseInGameBrowser && Input.GetKey(KeyCode.LeftShift))
                {
                    method?.Invoke(null, new object[] { Nebula.Http.NebulaHttpServer.Url });
                }
                else
                {
                    Application.OpenURL(Nebula.Http.NebulaHttpServer.Url);
                }
            }
        });
    }
#endif

    public static void Postfix(EndGameManager __instance)
    {
        if (NebulaGameManager.Instance == null) return;
        var endState = NebulaGameManager.Instance.EndState;
        var endCondition = endState?.EndCondition;

        if (endState == null) return;

        var altAudio = endState.EndCondition.AlternativeClip?.Invoke();
        if (altAudio != null) AmongUsLLImpl.SoundManagerInstance.PlayDynamicSound("Stinger", altAudio, false, (DynamicSound.GetDynamicsFunction)((v1, v2) => __instance.GetStingerVol(v1, v2)), AmongUsLLImpl.SoundManagerInstance.MusicChannel);

        /*
        foreach(var h in NebulaGameManager.Instance.RoleHistory)
        {
            NebulaPlugin.Log.Print("ID: " + h.PlayerId + ", " + h.Assignable.GetType().Name + ", Dead: " + h.Dead + ", IsModifier: " + h.IsModifier + ", IsSet: " + h.IsSet + ", Time: " + h.Time);
        }
        */

        //元の勝利チームを削除する
        foreach (PoolablePlayer pb in __instance.transform.GetComponentsInChildren<PoolablePlayer>()) UnityEngine.Object.Destroy(pb.gameObject);


        //勝利メンバーを載せる
        List<byte> winners = [];
        bool amWin = false;
        foreach(var p in NebulaGameManager.Instance.AllPlayerInfo)
        {
            if (endState.Winners.Test(p))
            {
                if (p.AmOwner)
                {
                    amWin = true;
                    winners.Insert(0, p.PlayerId);
                }
                else
                {
                    winners.Add(p.PlayerId);
                }
            }
        }

        int num = Mathn.CeilToInt(7.5f);
        for (int i = 0; i < winners.Count; i++)
        {
            int num2 = (i % 2 == 0) ? -1 : 1;
            int num3 = (i + 1) / 2;
            float num4 = (float)num3 / (float)num;
            float num5 = Mathn.Lerp(1f, 0.75f, num4);
            float num6 = (float)((i == 0) ? -8 : -1);
            PoolablePlayer poolablePlayer = UnityEngine.Object.Instantiate<PoolablePlayer>(__instance.PlayerPrefab, __instance.transform);
            poolablePlayer.transform.localPosition = new Vector3(1f * (float)num2 * (float)num3 * num5, FloatRange.SpreadToEdges(-1.125f, 0f, num3, num), num6 + (float)num3 * 0.01f) * 0.9f;
            float num7 = Mathn.Lerp(1f, 0.65f, num4) * 0.9f;
            VVector3 vector = new(num7, num7, 1f);
            poolablePlayer.transform.localScale = vector;

            var player = NebulaGameManager.Instance.GetPlayer(winners[i])!;

            if (player.IsDead)//死んでいる場合
            {
                poolablePlayer.SetBodyAsGhost();
                poolablePlayer.SetDeadFlipX(i % 2 == 0);
            }
            else
            {
                poolablePlayer.SetFlipX(i % 2 == 0);
            }
            poolablePlayer.UpdateFromPlayerOutfit(player.DefaultOutfit.outfit, PlayerMaterial.MaskType.None, player.IsDead, true);

            poolablePlayer.SetName(player.Name, new Vector3(1f / vector.x, 1f / vector.y, 1f / vector.z), Color.white, -15f); ;
            poolablePlayer.SetNamePosition(new Vector3(0f, -1.31f, -0.5f));

            poolablePlayer.gameObject.AddComponent<ModTitleShower>();
        }

        // テキストを追加する
        GameObject bonusText = UnityEngine.Object.Instantiate(__instance.WinText.gameObject);
        bonusText.transform.SetParent(null);
        var winTextPos = __instance.WinText.transform.position;
        bonusText.transform.position = new Vector3(winTextPos.x, winTextPos.y - 0.5f, winTextPos.z);
        bonusText.transform.localScale = new Vector3(0.7f, 0.7f, 1f);
        TMPro.TMP_Text textRenderer = bonusText.GetComponent<TMPro.TMP_Text>();

        var endColor = (endCondition?.Color ?? VColor.White);
        var endUnityColor = (endCondition?.Color ?? VColor.White).ToUnityColor();

        string extraText = "";
        var wins = NebulaGameManager.Instance.EndState!.ExtraWins;
        ExtraWin.AllExtraWins.Where(e => wins.Test(e)).Do(e => extraText += e.DisplayText.GetString());
        textRenderer.text = endCondition?.DisplayText.GetString().Replace("%EXTRA%", extraText) ?? "Error";
        textRenderer.color = endUnityColor;

        __instance.BackgroundBar.material.SetColor("_Color", endUnityColor);

        var customWinText = NebulaGameManager.Instance?.GameMode?.GetAlternativeWinOrLoseText();
        if (customWinText == null)
        {
            __instance.WinText.text = (winners.Count == 0 && (endCondition?.SpecifyNobodyWins ?? true)) ? Language.Translate("end.status.noWinners") : VanillaTranslationCache.GetString(amWin ? StringNames.Victory : StringNames.Defeat);
            __instance.WinText.color = amWin ? new Color(0f, 0.549f, 1f, 1f) : new Color(1f, 0f, 0f);
        }
        else
        {
            __instance.WinText.text = customWinText;
            __instance.WinText.color = Color.white;
        }

        var archivedGame = ArchivedGameImpl.FromCurrentGame();
        LastGameHistory.SetHistory(__instance.WinText.font, GetRoleContent(__instance.WinText.font), textRenderer.text.Color(endColor), archivedGame);

        GameRecordStore.Save(archivedGame);

#if PC
        GameStatisticsViewer? viewer;

        IEnumerator CoShowStatistics()
        {
            yield return new WaitForSeconds(0.4f);
            viewer = UnityHelper.CreateObject<GameStatisticsViewer>("Statistics", __instance.transform, new(0f, 2.5f, -20f), LayerExpansion.GetUILayer());
            viewer.Initialize(NebulaGameManager.Instance!, __instance.PlayerPrefab, NebulaGameManager.Instance!.RuntimeAsset.MinimapPrefab, NebulaGameManager.Instance!.RuntimeAsset.MapScale,__instance.WinText, false);
        }

        if(NebulaGameManager.Instance?.GameMode?.ShowStatistics ?? false) __instance.StartCoroutine(CoShowStatistics().WrapToIl2Cpp());
#endif

        {
            var buttonRenderer = UnityHelper.CreateObject<SpriteRenderer>("InfoButton", __instance.transform, new(-2.9f, 2.5f, -50f), out var buttonObj, LayerExpansion.GetUILayer());
            buttonRenderer.sprite = InfoButtonSprite.GetSprite(0);
            var button = buttonRenderer.gameObject.SetUpButton(false, buttonRenderer);
            button.OnMouseOver.AddListener(() => NebulaManager.Instance.SetHelpWidget(button, GetRoleContent(__instance.WinText.font, true)));
            button.OnMouseOut.AddListener(() => NebulaManager.Instance.HideHelpWidgetIf(button));
            buttonObj.AddComponent<BoxCollider2D>().size = new(0.3f, 0.3f);
        }

#if PC
        {
            var buttonRenderer = UnityHelper.CreateObject<SpriteRenderer>("WebButton", __instance.transform, new(-3.27f, 2.5f, -50f), out var buttonObj, LayerExpansion.GetUILayer());
            buttonRenderer.sprite = InfoButtonSprite.GetSprite(1);
            var button = buttonRenderer.gameObject.SetUpButton(false, buttonRenderer);
            SetUpAsHistoryBrowserButton(button);
            buttonObj.AddComponent<BoxCollider2D>().size = new(0.3f, 0.3f);
        }
#endif

#if PC
        if (NebulaPlugin.AllowHttpCommunication)
        {
            if (!AmongUsLLImpl.AmongUsClientInstance.AmHost || ClientOption.WebhookOption.urlEntry.Value.Length == 0 || !ClientOption.WebhookOption.autoSendEntry.Value)
            {
                var discordButtonRenderer = UnityHelper.CreateObject<SpriteRenderer>("WebhookButton", __instance.transform, new Vector3(-3.9f, 2.5f, -50f), out var discordButtonObj, LayerExpansion.GetUILayer());
                discordButtonRenderer.sprite = DiscordButtonSprite.GetSprite();
                var discordButton = discordButtonObj.SetUpButton(true, discordButtonRenderer);
                discordButton.OnClick.AddListener(() =>
                {
                    var data = LastGameHistory.GenerateTexture().EncodeToPNG();
                    if (ClientOption.WebhookOption.urlEntry.Value.Length == 0 || !SendDiscordWebhook(data))
                        ClientOption.ShowWebhookSetting(() => SendDiscordWebhook(data));
                });
                discordButtonObj.AddComponent<ExtraPassiveBehaviour>().OnRightClicked = () => ClientOption.ShowWebhookSetting(() => SendDiscordWebhook(LastGameHistory.GenerateTexture().EncodeToPNG()));
                discordButtonObj.AddComponent<BoxCollider2D>().size = new(0.3f, 0.3f);
            }
            else
            {
                SendDiscordWebhook(LastGameHistory.GenerateTexture().EncodeToPNG());
            }
        }
#endif

        //Achievements
        NebulaAchievementManager.ClearHistory();
        //称号を獲得できるゲームモードで廃村でない、かつOP権限が誰にも付与されていないゲームの場合
        if ((NebulaGameManager.Instance?.GameMode?.CanGetTitle ?? false) && endCondition != NebulaGameEnd.NoGame && !GeneralConfigurations.AssignOpToHostOption)
        {
            NebulaManager.Instance.StartCoroutine(NebulaAchievementManager.CoShowAchievements(NebulaManager.Instance, NebulaAchievementManager.UniteAll()).WrapToIl2Cpp());

            ModCurrency.GrantAndShow(__instance);
        }
    }
}


[HarmonyPatch(typeof(AmongUsClient._CoEndGame_d__35), nameof(AmongUsClient._CoEndGame_d__35.MoveNext))]
public class EndGamePatch
{

    public static bool Prefix(AmongUsClient._CoEndGame_d__35 __instance, ref bool __result)
    {
        __result = false;
        if (NebulaGameManager.Instance == null) return false;
        NebulaGameManager.Instance.ReceiveVanillaGameResult();
        NebulaGameManager.Instance.ToGameEnd();
        return false;
    }
}

