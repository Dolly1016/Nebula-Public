using Il2CppInterop.Runtime.Injection;
using Nebula.Modules.Cosmetics;
using Nebula.VoiceChat;
using Virial;

namespace Nebula.Behavior
{
    public enum UncertifiedReason
    {
        Waiting,
        UnmatchedVanilla,
        UnmatchedEpoch,
        UnmatchedBuild,
        UnmatchedAddon,
        Uncertified,
    }

    [NebulaRPCHolder]
    public class Certification
    {
        private static RemoteProcess<(byte playerId, int epoch, int build, int addonHash)> RpcHandshake = new(
            "Handshake", (message, calledByMe) => {
                var player = Helpers.GetPlayer(message.playerId);
                if (player?.gameObject.TryGetComponent<UncertifiedPlayer>(out var certification) ?? false)
                {
                    /*
                    if(message.vanilla.All(v => !Constants.CompatVersions.Contains(v)))
                        certification.Reject(UncertifiedReason.UnmatchedVanilla);
                    else*/
                    UncertifiedReason? reason = null;
                    if (message.epoch != NebulaPlugin.PluginEpoch)
                        reason = UncertifiedReason.UnmatchedEpoch;
                    else if (message.build != NebulaPlugin.PluginBuildNum)
                        reason = UncertifiedReason.UnmatchedBuild;
                    else if (message.addonHash != NebulaAddon.AddonHandshakeHash)
                        reason = UncertifiedReason.UnmatchedAddon;

                    if (reason.HasValue)
                    {
                        certification.Reject(reason.Value);
                        if (!calledByMe && AmongUsClient.Instance.AmHost && !certification.SentInstallationStatus)
                        {
                            certification.SentInstallationStatus = true;
                            InstallationStatusSharing.SendTo(message.playerId, reason.Value);
                        }
                    }
                    else
                    {
                        certification.Certify();
                    }
                }
            }
            , false);

        public static RemoteProcess<(byte playerId, string[] achievement)> RpcShareAchievement = new(
            "ShareAchievement",
            (message, _) =>
            {
                NebulaGameManager.Instance!.TitleMap[message.playerId] = Helpers.GetPlayer(message.playerId)?.GetTitleShower().SetAchievement(message.achievement);
            }, false);

        private static RemoteProcess RpcRequireHandshake = new(
            "RequireHandshake", (calledByMe) =>
            {
                //LogUtils.WriteToConsole("ReceivedHandshake (self: " + calledByMe + ")");
                Handshake();
            }
            , false);

        private static void Handshake()
        {
            byte id = AmongUsLLImpl.LocalPlayer.PlayerId;
            RpcHandshake.Invoke((id, NebulaPlugin.PluginEpoch, NebulaPlugin.PluginBuildNum, NebulaAddon.AddonHandshakeHash));
            RpcShareAchievement.Invoke((id, NebulaAchievementManager.MyTitleData));
            ModSingleton<ShowUp>.Instance?.ShareLocalAfk();
            DynamicPalette.RpcShareMyColor();
            NebulaAchievementManager.SendLastClearedAchievements();
            if (AmongUsLLImpl.AmongUsClientInstance.AmHost)
            {
                ModSingleton<ShowUp>.Instance?.ShareSocialSettingsAsHost();
                ConfigurationValues.ShareAll();
            }
        }

        public static void RequireHandshake()
        {
            IEnumerator CoWaitAndRequireHandshake()
            {
                yield return new WaitForSeconds(0.5f);
                RpcRequireHandshake.Invoke();
            }

            AmongUsLLImpl.AmongUsClientInstance.StartCoroutine(CoWaitAndRequireHandshake().WrapToIl2Cpp());
        }

    }
    public class UncertifiedPlayer : MonoBehaviour
    {
        static UncertifiedPlayer() => ClassInjector.RegisterTypeInIl2Cpp<UncertifiedPlayer>();

        internal static string ReasonToTranslationKey(UncertifiedReason reason) => "certification." + reason.ToString().HeadLower();

        public UncertifiedReason State { get; private set; }
        public bool SentInstallationStatus { get; set; } = false;
        public InstallationStatus? InstallationStatus { get; set; } = null;
        private bool CanShowInstallationStatus => InstallationStatus != null && State is UncertifiedReason.UnmatchedEpoch or UncertifiedReason.UnmatchedBuild or UncertifiedReason.UnmatchedAddon;
        private TMPro.TextMeshPro myText = null!;
        private BoxCollider2D myCollider = null!;
        private GameObject myShower = null!;
        public PlayerControl? MyControl = null;
        public void Start()
        {
            State = UncertifiedReason.Waiting;

            myShower = UnityHelper.CreateObject("UncertifiedHolder",gameObject.transform,new Vector3(0,0,-20f), LayerExpansion.GetPlayersLayer());
            (new MetaWidgetOld.Text(TextAttributeOld.BoldAttr) {
                TranslationKey = ReasonToTranslationKey(UncertifiedReason.Uncertified),
                PostBuilder = (text) => myText = text })
                .Generate(myShower, Vector2.zero,out _);
            myText.color = Color.red.RGBMultiplied(0.92f);
            myText.gameObject.layer = LayerExpansion.GetPlayersLayer();

            var button = myShower.SetUpButton(false);
            myCollider = myShower.AddComponent<BoxCollider2D>();
            myCollider.isTrigger = true;
            button.OnMouseOver.AddListener(() =>
            {
                string text = Language.Translate(ReasonToTranslationKey(State) + (AmongUsClient.Instance.AmHost ? ".detail" : ".client"));
                if (CanShowInstallationStatus) text += "<br>" + Language.Translate("certification.clickToShow");
                NebulaManager.Instance.SetHelpWidget(button, new MetaWidgetOld.VariableText(TextAttributeOld.ContentAttr) { Alignment = IMetaWidgetOld.AlignmentOption.Left, RawText = text });
            });
            button.OnClick.AddListener(() =>
            {
                if (!CanShowInstallationStatus || NebulaManager.Instance.HasSomeUI) return;
                NebulaManager.Instance.HideHelpWidgetIf(button);
                InstallationStatusSharing.ShowWindow(State, InstallationStatus!, AmongUsClient.Instance.AmHost ? (MyControl?.Data?.PlayerName ?? "") : null);
            });
            button.OnMouseOut.AddListener(() => NebulaManager.Instance.HideHelpWidgetIf(button));
            OnStateChanged();

            IEnumerator CoWaitAndUpdate()
            {
                yield return new WaitForSeconds(0.8f);

                for(int i = 0; i < 16; i++)
                {
                    if (State != UncertifiedReason.Waiting) break;
                    yield return new WaitForSeconds(0.5f);
                }

                if (State == UncertifiedReason.Waiting) Reject(UncertifiedReason.Uncertified);
            }
            StartCoroutine(CoWaitAndUpdate().WrapToIl2Cpp());
        }
        public void Certify()
        {
            if(this) GameObject.Destroy(this);
        }
        public void Reject(UncertifiedReason reason)
        {
            State = reason;
            OnStateChanged();
        }

        private void OnStateChanged()
        {
            myText.text = Language.Translate(ReasonToTranslationKey(State));
            myCollider.size = new Vector2(Mathn.Clamp(myText.preferredWidth, 0.6f, 1.7f), 0.24f);
        }

        public void Update()
        {
            myShower.SetActive((AmongUsClient.Instance.AmHost || (MyControl?.AmHost() ?? false) || (MyControl?.AmOwner ?? false)));
        }

        public void OnDestroy()
        {
            GameObject.Destroy(myShower);
        }
    }
}
