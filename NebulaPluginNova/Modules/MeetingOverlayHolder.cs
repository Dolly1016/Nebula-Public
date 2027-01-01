
using Virial;
using Virial.Accessibility;
using Virial.DI;
using Virial.Events.Game.Meeting;
using Virial.Game;
using Virial.Media;

namespace Nebula.Modules;

internal class MeetingOverlayHolder : AbstractModule<Virial.Game.Game>, OverlayHolder, IGameOperator
{
    static IDividedSpriteLoader IconSprite = DividedSpriteLoader.FromResource("Nebula.Resources.MeetingNotification.png", 100f, 42, 42, true);
    static Image NotificationSprite = SpriteLoader.FromResource("Nebula.Resources.MeetingNotificationDot.png", 135f);
    static public Image[] IconsSprite = Helpers.Sequential(IconSprite.Length).Select(num => new WrapSpriteLoader(()=>IconSprite.GetSprite(num))).ToArray();

    List<(GUIWidgetSupplier overlay, Image icon, Virial.Color color,Variable<bool> isNew)> icons = new();
    Transform? shower;

    //常駐エンティティ
    public bool IsDeadObject => false;

    public MeetingOverlayHolder()
    {
        this.RegisterPermanently();
    }

    public void RegisterOverlay(GUIWidgetSupplier overlay, Image icon, Virial.Color color, bool once = false)
    {
        if (once)
        {
            Generate(overlay, icon, color, null);
        }
        else
        {
            icons.Add((overlay, icon, color, new Variable<bool>() { Value = true }));
            Generate(icons.Count - 1);
        }
    }

    internal GameObject? RegisterOnceOverlay(GUIWidgetSupplier overlay, Image icon, Virial.Color color) => Generate(overlay, icon, color, null);

    void Generate(int index)
    {
        if (!shower) return;
        if (icons.Count <= index) return;

        var icon = icons[index];

        Generate(icon.overlay, icon.icon, icon.color, icon.isNew);
    }
    
    GameObject? Generate(GUIWidgetSupplier overlay, Image icon, Virial.Color color, Variable<bool>? isNew)
    { 
        if (!shower) return null;

        int showIndex = shownWidgets++;

        var renderer = UnityHelper.CreateObject<SpriteRenderer>("Icon", shower, new(-3.6f + showIndex * 0.48f, 0f, 0f));
        renderer.sprite = IconSprite.GetSprite(0);
        renderer.color = Virial.Color.Lerp(color, Virial.Color.White, 0.3f).ToUnityColor();

        var iconInner = UnityHelper.CreateObject<SpriteRenderer>("Inner", renderer.transform, new(0f, 0f, -1f));
        iconInner.sprite = icon.GetSprite();

        bool IsNew() => isNew?.Value ?? true;
        void UpdateIsNew()
        {
            if (isNew != null) isNew.Value = false;
        }

        var notification = UnityHelper.CreateObject<SpriteRenderer>("Notification", renderer.transform, new(0.19f, 0.19f, -1.5f));
        notification.sprite = NotificationSprite.GetSprite();
        notification.gameObject.SetActive(IsNew());

        IEnumerator CoAppear()
        {
            float p = 0f;
            while(true)
            {
                p += Time.deltaTime * 2.4f;
                if (p > 1f) break;

                //曲線(0<=x<=1): x\ +\ \left(\cos0.5x\pi\ \right)^{1.5}\cdot x^{0.3}\cdot2.5
                if (p > 0f)
                    renderer.transform.localScale = Vector3.one * (p + Mathn.Pow(Mathn.Cos(0.5f * p * Mathn.PI), 1.5f) * Mathn.Pow(p, 0.3f) * 2.5f);
                else
                    renderer.transform.localScale = Vector3.zero;
                yield return null;
            }
            renderer.transform.localScale = Vector3.one;
        }

        if (IsNew()) NebulaManager.Instance.StartCoroutine(CoAppear().WrapToIl2Cpp());

        var collider = renderer.gameObject.AddComponent<BoxCollider2D>();
        collider.isTrigger = true;
        collider.size = new(0.4f, 0.4f);

        var button = renderer.gameObject.SetUpButton(false, [renderer], color);
        void ShowOverlay()
        {
            NebulaManager.Instance.SetHelpWidget(button, overlay.Invoke());
            notification.gameObject.SetActive(false);
            UpdateIsNew();
        }
#if ANDROID
        button.OnClick.AddListener(ShowOverlay);
#else
        button.OnMouseOver.AddListener(() => { VanillaAsset.PlayHoverSE(); ShowOverlay(); });
        button.OnMouseOut.AddListener(() => NebulaManager.Instance.HideHelpWidgetIf(button));
#endif

        return renderer.gameObject;
    }

    int shownWidgets = 0;

    [EventPriority(+1)]
    void OnMeetingStart(MeetingStartEvent ev)
    {
        shownWidgets = 0;
        shower = UnityHelper.CreateObject("OverlayHolder", MeetingHud.Instance.transform, new(0f, 2.5f, -20f)).transform;



        for (int i = 0; i < icons.Count; i++) Generate(i);
    }
}
