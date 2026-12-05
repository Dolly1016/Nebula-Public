using Il2CppInterop.Runtime.Injection;
using LibCpp2IL;
using Nebula.Behavior;
using Virial;
using Virial.Assignable;
using Virial.Components;
using Virial.Configuration;
using Virial.Events.Game;
using Virial.Events.Game.Meeting;
using Virial.Events.Player;
using Virial.Game;
using Virial.Runtime;
using Virial.Text;

namespace Nebula.Roles.Neutral;


public class PaparazzoShot : MonoBehaviour
{
    SpriteRenderer flashRenderer = null!;
    SpriteRenderer frameRenderer = null!;
    SpriteRenderer backRenderer = null!;
    public SpriteRenderer centerRenderer = null!;
    BoxCollider2D collider = null!;

    public bool IsVert = false;
    public void ToggleDirection() => IsVert = !IsVert;
    static PaparazzoShot() => ClassInjector.RegisterTypeInIl2Cpp<PaparazzoShot>();

    private bool focus;

    public void SetLayer(int layer)
    {
        gameObject.ForEachChild((Il2CppSystem.Action<GameObject>)((obj) => obj.layer = layer));
    }

    public void Awake()
    {
        frameRenderer = transform.GetChild(0).GetComponent<SpriteRenderer>();
        flashRenderer = transform.GetChild(1).GetComponent<SpriteRenderer>();
        backRenderer = transform.GetChild(2).GetComponent<SpriteRenderer>();
        centerRenderer = transform.GetChild(3).GetComponent<SpriteRenderer>();
        collider = gameObject.AddComponent<BoxCollider2D>();
        collider.isTrigger = true;
        collider.size = frameRenderer.size;

        SetLayer(LayerExpansion.GetDefaultLayer());

        focus = true;
    }

    public void SetUpButton(Action action)
    {
        var button = gameObject.SetUpButton();
        button.OnClick.AddListener(() => { if (focus) { action.Invoke(); GameObject.Destroy(button); } });
    }

    public void Update()
    {
        if (focus)
        {
            var mouseInfo = PlayerModInfo.LocalMouseInfo;
            var dis = Mathn.Min(mouseInfo.distance, 2.4f + Mathn.Abs(Mathn.Cos(mouseInfo.angle)) * 1.7f);
            var targetPos = (GamePlayer.LocalPlayer?.Position ?? VVector2.Zero) + new VVector2(Mathn.Cos(mouseInfo.angle), Mathn.Sin(mouseInfo.angle)) * dis;

            transform.localPosition -= (transform.localPosition - targetPos.AsUnityVector3(-10f)) * Time.deltaTime * 8.6f;
            var scale = transform.localScale.x;
            //var targetScale = Mathf.Clamp((4.1f - dis) * 0.25f + 0.5f, 0.65f, 1f);

            float targetP = dis switch
            {
                < 2.1f => 0f,
                > 3.5f => 1f,
                _ => (dis - 2.1f) / (3.5f - 2.1f)
            };
            float targetScale = Mathn.Lerp(Paparazzo.WideAngleFinderSizeOption, Paparazzo.TelephotoFinderSizeOption, targetP);

            scale -= (scale - targetScale) * Time.deltaTime * 5.4f;
            transform.localScale = new(scale, scale, 1f);

            if(!Input.GetMouseButton(1))
                transform.eulerAngles = new Vector3(0, 0, mouseInfo.angle * 180f / Mathn.PI + (IsVert ? 90f : 0f));
        }
    }

    public void TakePicture(List<(Transform holder, PaparazzoShot shot,int playerMask)> shots,Action<bool>? callback = null)
    {
        focus = false;

        var scale = transform.localScale;
        
        GameObject camObj = new("CamObj");
        camObj.transform.SetParent(transform);
        camObj.transform.localScale = new Vector3(1, 1);
        camObj.transform.localPosition = new Vector3(0f, 0f, -10f);
        camObj.transform.localEulerAngles = new Vector3(0, 0, 0);
        
        //zを名前テキストより奥へ
        var pos = camObj.transform.GetPositionFast();
        pos.z = -0.4f;
        camObj.transform.position = pos;
        centerRenderer.gameObject.SetActive(false);

        Camera cam = camObj.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = transform.localScale.y * frameRenderer.size.y * 0.5f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.cullingMask = 0b10000000000001101100000001;
        cam.nearClipPlane = -100;
        cam.farClipPlane = 100;
        cam.enabled = true;
        RenderTexture rt = new((int)(frameRenderer.size.x * 100f * scale.x), (int)(frameRenderer.size.y * 100f * scale.y), 16);
        rt.Create();
        cam.targetTexture = rt;

        foreach (var usable in AmongUsLLImpl.ShipStatusInstance.GetComponentsInChildren<IUsable>()) usable.SetOutline(false, false);

        //一時的に影を無視して描画させる
        using(var ignoreShadow = AmongUsUtil.IgnoreShadow(false)) cam.Render();

        RenderTexture.active = cam.targetTexture;
        Texture2D texture2D = new Texture2D(rt.width, rt.height, TextureFormat.ARGB32, false, false);
        texture2D.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        texture2D.Apply(false, false);

        //画像を保存する
        if(ClientOption.GetValue(ClientOption.ClientOptionType.OutputPaparazzoPhoto) == 1){
            File.WriteAllBytesAsync(NebulaManager.GetPicturePath("_Original", out _), texture2D.EncodeToPNG());
            Vector2 vec1 = new Vector2(rt.width, rt.height).Rotate(transform.localEulerAngles.z), vec2 = new Vector2(rt.width, -rt.height).Rotate(transform.localEulerAngles.z);
            var rotatedWidth = (int)(Mathn.Max(Mathn.Abs(vec1.x), Mathn.Abs(vec2.x)) + 0.8f);
            var rotatedHeight = (int)(Mathn.Max(Mathn.Abs(vec1.y), Mathn.Abs(vec2.y)) + 0.8f);
            var renderer = UnityHelper.CreateSpriteRenderer("TempImage", null, Vector3.zero, 30);
            renderer.sprite = texture2D.ToSprite(100f);
            renderer.transform.localEulerAngles = transform.localEulerAngles;
            var rotatedTexture = UnityHelper.TakeCustomPicture(null, new(0f,0f,-1f), rotatedWidth, rotatedHeight, rotatedHeight * 0.5f * 0.01f, 1 << 30, Color.clear, false, false);
            File.WriteAllBytesAsync(NebulaManager.GetPicturePath("_Rotated", out _), rotatedTexture.EncodeToPNG());
            GameObject.Destroy(renderer.gameObject);
            GameObject.Destroy(rotatedTexture);
        }


        var sprite = texture2D.ToSprite(100f);

        cam.targetTexture = null;
        RenderTexture.active = null;
        GameObject.Destroy(rt);
        GameObject.Destroy(camObj);

        centerRenderer.gameObject.SetActive(true);
        centerRenderer.transform.localPosition = new(0f, 0f, 0.1f);
        centerRenderer.transform.localScale = new(1f / scale.x, 1f / scale.y, 0.1f);
        centerRenderer.sprite = sprite;
        centerRenderer.material = VanillaAsset.GetHighlightMaterial();

        NebulaAsset.PlaySE(NebulaAudioClip.Camera);

        //映っているプレイヤーを調べる
        int playerMask = 0;
        int playerNum = 0;
        foreach (var p in GamePlayer.AllPlayers)
        {
            if (p.IsDead || !p.VanillaPlayer.Visible || p.IsInvisible) continue;
            if (p.AmOwner) continue;

            if (collider.OverlapPoint(p.Position))
            {
                playerMask |= 1 << p.PlayerId;
                playerNum++;

                var animations = p.VanillaAnimations;
                var anim = animations.Animator.m_currAnim;
                if (anim == animations.group.EnterVentAnim || anim == animations.group.ExitVentAnim)
                    new StaticAchievementToken("paparazzo.common3");
            }
        }

        Paparazzo.StatsPlayers.Progress(playerNum);

        foreach (var body in ModSingleton<DeadBodyManager>.Instance.AllDeadBodies)
        {
            if (collider.OverlapPoint(body.Position))
            {
                if (body.Player.MyKiller != null && (playerMask & (1 << body.Player.MyKiller.PlayerId)) != 0)
                {
                    //死体とそのキラーが映っているならば
                    new StaticAchievementToken("paparazzo.common4");
                }
            }
        }

        //UIレイヤー上の表示に変換
        SetLayer(LayerExpansion.GetUILayer());

        var pictureScaler = UnityHelper.CreateObject("PictureScaler", AmongUsLLImpl.HudManagerBridge.MyTransform, Vector3.zero);
        transform.SetParent(pictureScaler.transform, true);
        var pictureScalerObj = pictureScaler.ModGameObject();
        pictureScalerObj.LocalScale = NebulaGameManager.Instance!.WideCamera.ViewerTransform.LocalScale;
        pictureScalerObj.LocalEulerAngles = NebulaGameManager.Instance!.WideCamera.ViewerTransform.LocalEulerAngles;

        //UI変換後のスケーラ
        IEnumerator CoScale()
        {
            float t = 5f;
            while (t > 0f)
            {
                pictureScalerObj.LocalScale -= (pictureScalerObj.LocalScale - VVector3.One).Delta(2f, 0.02f);
                pictureScalerObj.LocalEulerAngles -= (pictureScalerObj.LocalEulerAngles - VVector3.Zero).Delta(2f, 0.2f);
                transform.localPosition -= (transform.localPosition - new Vector3(0f, 0f, -10f)).Delta(8f, 0.2f);
                t -= Time.deltaTime;
                yield return null;
            }
        }

        IEnumerator CoFlash()
        {
            flashRenderer.color = Color.white;
            float a = 1f;
            while (a > 0f)
            {
                a -= Time.deltaTime * 1.4f;
                a = Mathn.Clamp01(a);
                flashRenderer.color = Color.white.AlphaMultiplied(a);
                yield return null;
            }
            flashRenderer.gameObject.SetActive(false);

            if ((playerMask & ((~(GamePlayer.LocalPlayer?.Role as Paparazzo.Instance)?.DisclosedMask) ?? 0)) == 0)
            {
                //失敗時
                callback?.Invoke(false);

                var scale = transform.localScale.x;
                while (scale > 0f)
                {
                    transform.eulerAngles += new Vector3(0f, 0f, Time.deltaTime * 480f);
                    transform.localScale = new(scale, scale, 1f);
                    scale -= Time.deltaTime * 1.2f;
                    yield return null;
                }
                GameObject.Destroy(gameObject);
                GameObject.Destroy(pictureScaler);
            }
            else
            {
                //成功時
                callback?.Invoke(true);

                NebulaManager.Instance.StartCoroutine(CoScale().WrapToIl2Cpp());

                shots.Add((pictureScaler.transform, this,playerMask));

                GameObject players = UnityHelper.CreateObject("Players", pictureScaler.transform, Vector3.zero);
                players.transform.localEulerAngles = Vector3.zero;
                players.transform.localPosition = new(0, 0, -15f);

                var paparazzo = (GamePlayer.LocalPlayer!.Role as Paparazzo.Instance)!;

                int num = 0;
                foreach (var p in PlayerControl.AllPlayerControls.GetFastEnumerator()) {
                    if (((1 << p.PlayerId) & playerMask) == 0) continue;

                    var icon = AmongUsUtil.GetPlayerIcon(p.GetModInfo()!.DefaultOutfit, players.transform, new Vector3((float)(-(playerNum - 1) + num * 2) * 0.075f, -0.3f, -0.2f), Vector3.one * 0.1f);
                    icon.transform.localEulerAngles = Vector3.zero;
                    var script = icon.gameObject.AddComponent<ScriptBehaviour>();
                    
                    script.UpdateHandler += () =>
                    {
                        icon.SetAlpha(((paparazzo.DisclosedMask & (1 << p.PlayerId)) == 0) ? 0.4f : 1f);
                    };
                    num++;
                }

                if (num >= 4) new StaticAchievementToken("paparazzo.common2");

                players.transform.localScale = new Vector3(0f, 0f, 1f);

                yield return Effects.Wait(2f);
                var playersScale = 0f;
                while (playersScale < 0.995f)
                {
                    playersScale -= (playersScale - 1f) * Time.deltaTime * 3.5f;
                    players.transform.localScale = new(playersScale, playersScale, 1f);
                    yield return null;
                }
                players.transform.localScale = Vector3.one;
                
            }
        }

        StartCoroutine(CoFlash().WrapToIl2Cpp());
    }
}


[NebulaRPCHolder]
public class Paparazzo : DefinedRoleTemplate, DefinedRole, IAssignableDocument
{
    static readonly public RoleTeam MyTeam = NebulaAPI.Preprocessor!.CreateTeam("teams.paparazzo", new(202,118,140), TeamRevealType.OnlyMe);

    private Paparazzo() : base("paparazzo", MyTeam.Color, RoleCategory.NeutralRole, MyTeam, [ShotCoolDownOption, RequiredSubjectsOption, RequiredDisclosedOption, RequiredPicturesOption, WideAngleFinderSizeOption, TelephotoFinderSizeOption, VentConfiguration])
    {
        ConfigurationHolder?.AddTags(ConfigurationTags.TagFunny, ConfigurationTags.TagDifficult);
        ConfigurationHolder!.Illustration = new NebulaSpriteLoader("Assets/NebulaAssets/Sprites/Configurations/Paparazzo.png");
    }

    RuntimeRole RuntimeAssignableGenerator<RuntimeRole>.CreateInstance(GamePlayer player, int[] arguments) => new Instance(player, arguments);

    static private FloatConfiguration ShotCoolDownOption = NebulaAPI.Configurations.Configuration("options.role.paparazzo.shotCoolDown", (2.5f, 60f, 2.5f), 20f, FloatConfigurationDecorator.Second);
    static private IntegerConfiguration RequiredSubjectsOption = NebulaAPI.Configurations.Configuration("options.role.paparazzo.requiredSubjects", (1, 15), 5);
    static private IntegerConfiguration RequiredDisclosedOption = NebulaAPI.Configurations.Configuration("options.role.paparazzo.requiredDisclosed", (1, 15), 3);
    static private IntegerConfiguration RequiredPicturesOption = NebulaAPI.Configurations.Configuration("options.role.paparazzo.requiredPhotos", (1, 15), 1);
    static internal FloatConfiguration TelephotoFinderSizeOption = NebulaAPI.Configurations.Configuration("options.role.paparazzo.telephotoFinderSize", (0.25f, 1f, 0.125f), 0.625f, FloatConfigurationDecorator.Ratio);
    static internal FloatConfiguration WideAngleFinderSizeOption = NebulaAPI.Configurations.Configuration("options.role.paparazzo.wideAngleFinderSize", (0.5f, 2.5f, 0.25f), 1f, FloatConfigurationDecorator.Ratio);
    static private IVentConfiguration VentConfiguration = NebulaAPI.Configurations.NeutralVentConfiguration("role.paparazzo.vent", true);

    static public readonly Paparazzo MyRole = new();
    static private GameStatsEntry StatsPhoto = NebulaAPI.CreateStatsEntry("stats.paparazzo.photo", GameStatsCategory.Roles, MyRole);
    static internal GameStatsEntry StatsPlayers = NebulaAPI.CreateStatsEntry("stats.paparazzo.players", GameStatsCategory.Roles, MyRole);

    bool IAssignableDocument.HasTips => true;
    bool IAssignableDocument.HasAbility => true;
    bool IAssignableDocument.HasWinCondition => true;
    IEnumerable<AssignableDocumentImage> IAssignableDocument.GetDocumentImages()
    {
        yield return new(cameraButtonSprite, "role.paparazzo.ability.camera");
    }

    IEnumerable<AssignableDocumentReplacement> IAssignableDocument.GetDocumentReplacements()
    {
        yield return new("%SUBJECT%", RequiredSubjectsOption.GetValue().ToString());
        yield return new("%DISCLOSED%", RequiredDisclosedOption.GetValue().ToString());
    }


    static private Image cameraButtonSprite = SpriteLoader.FromResource("Nebula.Resources.Buttons.CameraButton.png", 115f);
    public class Instance : RuntimeVentRoleTemplate, RuntimeRole
    {
        public override DefinedRole Role => MyRole;

        private List<(Transform holder,PaparazzoShot shot,int playerMask)> shots = [];
        private HudContent? shotsHolder = null;

        AchievementToken<(bool cleared, int? lastAlive)>? acTokenChallenge = null;

        public Instance(GamePlayer player, int[] arguments) : base(player, VentConfiguration)
        {
        }


        public int DisclosedMask = 0;
        public int CapturedMask = 0;
        public int DisclosedPhotos = 0;

        private int GetActivatedBits(int mask)
        {
            int num = 0;
            while (mask != 0)
            {
                if ((mask & 1) != 0) num++;
                mask >>= 1;
            }
            return num;
        }

        [OnlyMyPlayer]
        void CheckWins(PlayerCheckWinEvent ev)
        {
            if (ev.SetWinIf(ev.GameEnd == NebulaGameEnd.PaparazzoWin && CheckPaparazzoWin()))
            {
                ev.Recorder.AddReason(ev.Player.PlayerId, PaparazzoDetails.Win);
                return;
            }

            var missed = GetMissedDetail();
            if (missed != null) ev.Recorder.AddReason(ev.Player.PlayerId, missed);
        }

        private CommunicableTextTag? GetMissedDetail()
        {
            CommunicableTextTag? missed = null;
            int shortage = 0;

            if (MyPlayer.IsDead) shortage++;
            if (GetActivatedBits(CapturedMask) < RequiredSubjectsOption) { shortage++; missed = PaparazzoDetails.MissedSubjects; }
            if (GetActivatedBits(DisclosedMask) < RequiredDisclosedOption) { shortage++; missed = PaparazzoDetails.MissedDisclosed; }
            if (DisclosedPhotos < RequiredPicturesOption) { shortage++; missed = PaparazzoDetails.MissedPhotos; }

            return shortage == 1 ? missed : null;
        }

        public override void OnActivated()
        {
            if (AmOwner)
            {
                PaparazzoShot? lastFinder = null;

                var acTokenCommon = new AchievementToken<int>("paparazzo.common1", 0, (val, _) => val >= 3);
                acTokenChallenge = new("paparazzo.challenge",(false,null),(val,_)=>val.cleared);

                shotsHolder = HudContent.InstantiateContent("Pictures", true, true, false, true);
                this.BindGameObject(shotsHolder.gameObject);

                var shotButton = NebulaAPI.Modules.AbilityButton(this, MyPlayer, Virial.Compat.VirtualKeyInput.Ability, "paparazzo.camera",
                    ShotCoolDownOption, "shot", cameraButtonSprite, 
                    _ => lastFinder
                    ).BindSubKey(Virial.Compat.VirtualKeyInput.AidAction,"paparazzo.toggle", true)
                    .SetAsMouseClickButton();
                shotButton.OnClick = (button) => {
                    GameObject.Destroy(lastFinder!.GetComponent<PassiveButton>());

                    IEnumerator CoTakePicture(PaparazzoShot finder)
                    {
                        yield return new WaitForEndOfFrame();
                        finder.TakePicture(shots, success => acTokenCommon.Value += success ? 1 : 0);
                    }
                    NebulaManager.Instance.StartCoroutine(CoTakePicture(lastFinder).WrapToIl2Cpp());
                    lastFinder = null;
                    shotButton.StartCoolDown();

                    StatsPhoto.Progress();
                };
                ButtonEffect.SetAidAction(shotButton, this, null, MyPlayer, () => {
                    if (lastFinder) lastFinder!.ToggleDirection();
                });

                void DestroyFinder()
                {
                    if (lastFinder.AsBoolFast()) GameObject.Destroy(lastFinder!.gameObject);
                    lastFinder = null;
                }

                GameOperatorManager.Instance?.RegisterReleasedAction(DestroyFinder, this);
                GameOperatorManager.Instance?.Subscribe<GameUpdateEvent>(ev => {
                    if (!MyPlayer.IsDead && !(shotButton?.CoolDownTimer?.IsProgressing ?? true) && lastFinder == null && !MeetingHud.Instance && !ExileController.Instance)
                    {
                        lastFinder = GameObject.Instantiate(NebulaAsset.PaparazzoShot, (UnityEngine.Transform?)null).AddComponent<PaparazzoShot>();
                        lastFinder.gameObject.layer = LayerExpansion.GetUILayer();
                        lastFinder.transform.localScale = Vector3.zero;
                        var pos = MyPlayer.VanillaPlayer.transform.localPosition;
                        pos.z = -10f;
                        lastFinder.transform.localPosition = pos;

                        //shot.SetUpButton(() => shotButton.DoClick());
                    }

                    if (lastFinder != null && (MeetingHud.Instance.AsBoolFast() || ExileController.Instance.AsBoolFast() || MyPlayer.IsDead)) DestroyFinder();
                }, this);
            }
        }

        internal bool CheckPaparazzoWin()
        {
            var numOfSubjects = GetActivatedBits(CapturedMask);
            var numOfDisclosed = GetActivatedBits(DisclosedMask);
            var opportunity = Mathn.Max(1f - (RequiredSubjectsOption - numOfSubjects) * 0.1f, 1f - (RequiredDisclosedOption - numOfDisclosed) * 0.1f);
            ModSingleton<IWinningOpportunity>.Instance?.RpcSetOpportunity(MyTeam, opportunity);

            return !MyPlayer.IsDead && (numOfSubjects >= RequiredSubjectsOption && numOfDisclosed >= RequiredDisclosedOption) && DisclosedPhotos >= RequiredPicturesOption;
        }

        void RemoveInvalidPhotos()
        {
            int aliveMask = 0;
            GamePlayer.AllPlayers.Where(p => !p.IsDead).Do(p => aliveMask |= (1 << p.PlayerId));

            int mask = (~DisclosedMask) & aliveMask;
            shots.RemoveAll(shot => {
                if ((shot.playerMask & mask) == 0)
                {
                    GameObject.Destroy(shot.holder.gameObject);
                    return true;
                }
                return false;
            });
        }

        [Local]
        void LocalHudUpdate(GameHudUpdateEvent ev)
        {
            if (shotsHolder != null) {
                int num = 0;

                int mask = 0;
                foreach (var shot in shots) mask |= shot.playerMask;
                if((mask | CapturedMask) != CapturedMask)
                {
                    CapturedMask |= mask;
                    RpcShareState.Invoke((MyPlayer.PlayerId, CapturedMask, DisclosedMask, DisclosedPhotos));
                }

                foreach (var shot in shots)
                {
                    

                    if (shot.holder.transform.parent != shotsHolder!.transform) shot.holder.transform.SetParent(shotsHolder.transform, true);

                    var scale = shot.shot.transform.localScale.x;
                    scale -= (scale - 0.2f) * Time.deltaTime * 3.6f;
                    shot.shot.transform.localScale = new(scale, scale, 1f);

                    var diffPos = shot.holder.transform.localPosition - new Vector3(-0.3f + 0.6f * (float)num, -0.25f, -10f - (float)num * 0.6f);
                    shot.holder.transform.localPosition -= diffPos * Mathn.Min(1f, Time.deltaTime) * 6.4f;

                    num++;
                }
            }
        }

        static private SpriteLoader hourGlassSprite = SpriteLoader.FromResource("Nebula.Resources.Hourglass.png", 100f);

        void OnMeetingPreStart(MeetingPreStartEvent ev) => RemoveInvalidPhotos();

        [Local]
        void OnMeetingStart(MeetingStartEvent ev)
        {
            RemoveInvalidPhotos();

            if (!MyPlayer.IsDead)
            {
                bool shareFlag = false;
                float timer = 20f;

                var hourglass = UnityHelper.CreateObject<SpriteRenderer>("Hourglass", shotsHolder!.transform, new Vector3(shots.Count * 0.6f, -0.25f, -10f));
                hourglass.sprite = hourGlassSprite.GetSprite();
                var hourText = GameObject.Instantiate(HudManager.Instance.KillButton.cooldownTimerText, hourglass.transform);
                hourText.text = Mathf.CeilToInt(timer).ToString();
                hourText.transform.localScale = new(0.5f, 0.5f, 1f);
                hourText.gameObject.SetActive(true);


                IEnumerator CoWaitSharing()
                {
                    while (!shareFlag && timer > 0f && MeetingHudExtension.CanShowPhotos) {
                        timer -= Time.deltaTime;
                        hourText.text = Mathf.CeilToInt(timer).ToString();

                        yield return null;
                    }

                    foreach (var shot in shots)
                    {
                        if (!shot.shot) continue;
                        if (shot.shot.gameObject.TryGetComponent<PassiveButton>(out var button)) GameObject.Destroy(button);
                    }

                    if (hourglass.AsBoolFast()) GameObject.Destroy(hourglass.gameObject);
                }

                NebulaManager.Instance.StartCoroutine(CoWaitSharing().WrapToIl2Cpp());

                foreach (var shot in shots)
                {
                    var button = shot.shot.gameObject.SetUpButton(true);
                    button.OnMouseOut.AddListener(() =>
                    {
                        AmongUsUtil.SetHighlight(shot.shot.centerRenderer, false);
                    });
                    button.OnMouseOver.AddListener(() =>
                    {
                        AmongUsUtil.SetHighlight(shot.shot.centerRenderer, true);
                    });
                    button.OnClick.AddListener(() =>
                    {
                        if (MyPlayer.IsDead) return;
                        if (MeetingHud.Instance.state >= MeetingHud.MeetingStates.Results) return;

                        int aliveMask = 0;
                        foreach (var p in NebulaGameManager.Instance!.AllPlayerInfo) if (!p.IsDead) aliveMask |= 1 << p.PlayerId;
                        DisclosedMask |= (shot.playerMask & aliveMask);
                        RpcShareState.Invoke((MyPlayer.PlayerId, CapturedMask, DisclosedMask, DisclosedPhotos + 1));

                        SharePicture((shot.playerMask & aliveMask), shot.shot.centerRenderer.transform.localScale.x, shot.shot.transform.localEulerAngles.z, shot.shot.centerRenderer.sprite.texture);
                        shareFlag = true;

                        if(acTokenChallenge != null) acTokenChallenge.Value.lastAlive = NebulaGameManager.Instance!.AllPlayerInfo.Count(p => !p.IsDead && !p.AmOwner);
                    });


                }
            }
        }

        [Local]
        void OnMeetingEnd(MeetingEndEvent ev)
        {
            RemoveInvalidPhotos();

            if (acTokenChallenge != null)
            {
                acTokenChallenge.Value.cleared |= (acTokenChallenge.Value.lastAlive ?? 0) - NebulaGameManager.Instance!.AllPlayerInfo.Count(p => !p.IsDead && !p.AmOwner) >= 4 && !MyPlayer.IsDead;
                acTokenChallenge.Value.lastAlive = null;
            }
        }

        [Local]
        void AppendExtraTaskText(PlayerTaskTextLocalEvent ev)
        {
            var text = Language.Translate("role.paparazzo.taskText");

            var detail = Language.Translate("role.paparazzo.taskTextDisclosed")
                .Replace("%GD%", RequiredDisclosedOption.GetValue().ToString())
                .Replace("%CD%", GetActivatedBits(DisclosedMask).ToString());
            if (RequiredDisclosedOption < RequiredSubjectsOption)
            {
                detail = Language.Translate("role.paparazzo.taskTextSubject")
                    .Replace("%GS%", RequiredSubjectsOption.GetValue().ToString())
                    .Replace("%CS%", GetActivatedBits(CapturedMask).ToString())
                    + ", " + detail;
            }
            if (RequiredPicturesOption > 1)
            {
                detail = Language.Translate("role.paparazzo.taskTextPhoto")
                    .Replace("%GP%", RequiredPicturesOption.GetValue().ToString())
                    .Replace("%CP%", DisclosedPhotos.ToString())
                    + ", " + detail;
            }

            ev.AppendText(text.Replace("%DETAIL%", detail));
        }

        [OnlyHost]
        void CheckWin(GameUpdateEvent ev)
        {
            if(CheckPaparazzoWin() && !MeetingHud.Instance.AsBoolFast()) NebulaAPI.CurrentGame?.TriggerGameEnd(NebulaGameEnd.PaparazzoWin, GameEndReason.SpecialSituation);
        }

        
    }

    public static void SharePicture(int playersMask, float scale,float angle,Texture2D texture)
    {
        RpcSharePicture.Invoke((scale,angle,UnityEngine.ImageConversion.EncodeToJPG(texture, 60)));
        RpcShareDisclosedPlayers.Invoke(playersMask);
    }

    public static readonly RemoteProcess<int> RpcShareDisclosedPlayers = new("ShareDisclosed",
        (message, _) =>
        {
            bool takenSelf = (message & (1 << AmongUsLLImpl.LocalPlayer.PlayerId)) != 0;
            if (takenSelf && (GamePlayer.LocalPlayer?.IsImpostor ?? false)) new StaticAchievementToken("paparazzo.another1");
        });
    public static readonly DivisibleRemoteProcess<(float, float, byte[]), (int id, float scale, float angle, int length, int index, byte[] bytes)> RpcSharePicture = new("SharePicture",
        (message) =>
        {
            int id = System.Random.Shared.Next(100000);

            List<(byte[],int)> arrays = [];
            int proceed = 0;
            int index = 0;
            while (proceed < message.Item3.Length)
            {
                int last = proceed;
                proceed = Mathf.Min(proceed + 500, message.Item3.Length);

                arrays.Add((message.Item3.SubArray(last, proceed - last),index));
                index++;
            }
            return arrays.Select(array => (id, message.Item1, message.Item2, arrays.Count, array.Item2, array.Item1)).GetEnumerator();
        },
        (writer, divided) => {
            writer.Write(divided.id);
            writer.Write(divided.scale);
            writer.Write(divided.angle);
            writer.Write(divided.length);
            writer.Write(divided.index);
            writer.WriteBytesAndSize(divided.bytes);
        },
        (reader) => {
            return (reader.ReadInt32(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadBytesAndSize());
        },
        (divided,_) => {
            if (!storedTexture!.ContainsKey(divided.id)) storedTexture[divided.id] = (divided.scale, divided.angle, divided.length, new byte[]?[divided.length]);

            var stored = storedTexture[divided.id];
            stored.bytes[divided.index] = divided.bytes;
            if (stored.bytes.All(b => b != null))
            {
                var obj = GameObject.Instantiate(NebulaAsset.PaparazzoShot, (UnityEngine.Transform?)null);
                MeetingHudExtension.AddLeftContent(obj);
                var renderer = obj.transform.GetChild(3).GetComponent<SpriteRenderer>();
                List<byte> data = [];
                foreach (byte[]? b in stored.bytes) data.AddRange(b!);
                Texture2D texture = new(1, 1);
                ImageConversion.LoadImage(texture, data.ToArray());
                renderer.sprite = texture.ToSprite(100f);
                renderer.transform.localPosition = new(0f, 0f, 0.1f);
                renderer.transform.localScale = Vector3.one * stored.scale;
                storedTexture.Remove(divided.id);
                obj.transform.localEulerAngles = new(0, 0, stored.angle);
                obj.ForEachChild((Il2CppSystem.Action<GameObject>)((obj) => obj.layer = LayerExpansion.GetUILayer()));
                IEnumerator CoShow()
                {
                    NebulaAsset.PlaySE(NebulaAudioClip.PaparazzoDisclose, volume: 1f);

                    float scale = 0f;
                    while (scale < 0.4f)
                    {
                        scale -= (scale - 0.4f) * Time.deltaTime * 4f;
                        if (obj) obj.transform.localScale = Vector3.one * scale;
                        yield return null;
                    }
                    if (obj) obj.transform.localScale = Vector3.one * 0.4f;
                }

                NebulaManager.Instance.StartCoroutine(CoShow().WrapToIl2Cpp());

                if (MeetingHud.Instance.AsBoolFast()) MeetingHud.Instance.ResetPlayerState();
            }
        }
        );

    public static RemoteProcess<(byte playerId, int subjectMask, int disclosedMask, int photosSum)> RpcShareState = new ("SharePaparazzo", (message,_) =>
    {
        var role = NebulaGameManager.Instance?.GetPlayer(message.playerId)?.Role;
        if (role is Paparazzo.Instance paparazzo)
        {
            paparazzo.CapturedMask = message.subjectMask;
            paparazzo.DisclosedMask = message.disclosedMask;
            paparazzo.DisclosedPhotos = message.photosSum;
        }
    });

    public static readonly Dictionary<int, (float scale, float angle, int length, byte[]?[] bytes)> storedTexture = [];
}

[NebulaPreprocess(PreprocessPhase.PostRoles)]
file static class PaparazzoDetails
{
    static internal CommunicableTextTag Win = null!;
    static internal CommunicableTextTag MissedSubjects = null!;
    static internal CommunicableTextTag MissedDisclosed = null!;
    static internal CommunicableTextTag MissedPhotos = null!;

    static void Preprocess(NebulaPreprocessor preprocessor)
    {
        Win = preprocessor.RegisterCommunicableText("end.detail.paparazzo.win");
        MissedSubjects = preprocessor.RegisterCommunicableText("end.detail.paparazzo.missed.subjects");
        MissedDisclosed = preprocessor.RegisterCommunicableText("end.detail.paparazzo.missed.disclosed");
        MissedPhotos = preprocessor.RegisterCommunicableText("end.detail.paparazzo.missed.photos");
    }
}
