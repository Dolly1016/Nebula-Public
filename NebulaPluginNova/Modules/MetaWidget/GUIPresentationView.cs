using Il2CppInterop.Runtime.Injection;
using Nebula.Modules.GUIWidget.Presentations;
using Virial.Compat;
using Virial.Media;
using Virial.Media.Presentations;

namespace Nebula.Modules.GUIWidget;

internal class PresentationPlayer : MonoBehaviour
{
    static PresentationPlayer() => ClassInjector.RegisterTypeInIl2Cpp<PresentationPlayer>();

    public Presentation Presentation = null!;
    public float Speed = 1f;
    private (IPresentationElementView view, IPresentationElementView? anchor, ElementCorner corner)[] views = [];
    private float duration = 0f;
    private float time = 0f;

    public void SetUp(Presentation presentation, Transform canvas, bool isMasked, float speed)
    {
        Presentation = presentation;
        Speed = speed;
        duration = PresentationTimeline.Resolve(presentation);

        var viewMap = presentation.Elements.ToDictionary(e => e, e => e.Instantiate(canvas, isMasked));
        views = presentation.Elements.Select(e => (viewMap[e], e.Anchor.HasValue ? viewMap.GetValueOrDefault(e.Anchor.Value.target) : null, e.Anchor?.corner ?? ElementCorner.Center)).ToArray();
        ApplyAll();
    }

    public void Restart()
    {
        time = 0f;
        ApplyAll();
    }

    private void ApplyAll()
    {
        float t = Mathn.Min(time, duration);
        //追従する要素は、追従先の位置が決まってから配置する。
        for (int i = 0; i < views.Length; i++) if (views[i].anchor == null) views[i].view.Apply(t, -0.01f * i, VVector2.Zero);
        for (int i = 0; i < views.Length; i++) if (views[i].anchor != null) views[i].view.Apply(t, -0.01f * i, views[i].anchor!.GetCorner(views[i].corner));
    }

    void Update()
    {
        if (Presentation == null) return;

        time += Time.deltaTime * Speed;
        if (Presentation.Loop)
        {
            float total = duration + Presentation.LoopInterval;
            if (total > 0f && time >= total) time %= total;
        }
        ApplyAll();
    }
}

public class GUIPresentationView : AbstractGUIWidget
{
    static private readonly ResourceExpandableSpriteLoader FrameSprite = new("Nebula.Resources.HelpGroupFrame.png", 200f, 16, 16);

    public Virial.Compat.Vector2 Size { get; }
    public Presentation Presentation { get; }
    public float Speed { get; init; } = 1f;
    public bool WithFrame { get; init; } = true;
    public static readonly Virial.Color DefaultFrameColor = new(0.6f, 0.6f, 0.6f);
    public static readonly Virial.Color DefaultBackgroundColor = new(0f, 0f, 0f, 0.35f);
    public Virial.Color FrameColor { get; init; } = DefaultFrameColor;
    public Virial.Color BackgroundColor { get; init; } = DefaultBackgroundColor;

    /// <summary>
    /// trueの場合、クリックすると最初から再生し直します。
    /// </summary>
    public bool ClickToRestart { get; init; } = true;

    public bool IsMasked { get; init; } = true;

    public GUIPresentationView(GUIAlignment alignment, Virial.Compat.Vector2 size, Presentation presentation) : base(alignment)
    {
        Size = size;
        Presentation = presentation;
    }

    internal override GameObject? Instantiate(Size size, out Size actualSize)
    {
        var view = UnityHelper.CreateObject("PresentationView", null, UnityEngine.Vector3.zero, LayerExpansion.GetUILayer());

        var back = PresentationHelpers.CreateRenderer("Background", view.transform, PresentationHelpers.WhiteSprite, IsMasked, 0.06f);
        back.transform.localScale = new(Size.x, Size.y, 1f);
        back.color = BackgroundColor.ToUnityColor();

        if (WithFrame)
        {
            var frame = PresentationHelpers.CreateRenderer("Frame", view.transform, FrameSprite.GetSprite(), IsMasked, 0.05f);
            frame.drawMode = SpriteDrawMode.Sliced;
            frame.tileMode = SpriteTileMode.Continuous;
            frame.size = new(Size.x, Size.y);
            frame.color = FrameColor.ToUnityColor();
        }

        var canvas = UnityHelper.CreateObject("Canvas", view.transform, new(0f, 0f, -0.05f), LayerExpansion.GetUILayer());
        float scale = Mathn.Min(Size.x / Presentation.CanvasSize.x, Size.y / Presentation.CanvasSize.y);
        canvas.transform.localScale = new(scale, scale, 1f);

        var player = view.AddComponent<PresentationPlayer>();
        player.SetUp(Presentation, canvas.transform, IsMasked, Speed);

        if (ClickToRestart)
        {
            var button = back.gameObject.SetUpButton(false);
            var collider = back.gameObject.AddComponent<BoxCollider2D>();
            collider.size = new(1f, 1f);
            collider.isTrigger = true;
            button.OnClick.AddListener(() => player.Restart());
        }

        actualSize = new(Size.x, Size.y);
        return view;
    }
}
