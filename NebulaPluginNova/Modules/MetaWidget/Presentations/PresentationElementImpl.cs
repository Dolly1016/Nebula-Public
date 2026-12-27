using Virial.Media.Presentations;

namespace Nebula.Modules.GUIWidget.Presentations;

internal abstract class PresentationElementImpl : PresentationElement
{
    private readonly List<(int stage, TimePoint arrival)> syncPoints = [];
    private readonly List<IPresentationTrack> tracks = [];

    public Track<VVector2> Position { get; }
    public Track<float> Scale { get; }
    public Track<float> Rotation { get; }
    public Track<float> Alpha { get; }
    public TimePoint Cursor { get; set; } = 0f;

    (PresentationElement target, ElementCorner corner)? PresentationElement.Anchor { get; set; } = null;
    IReadOnlyList<(int stage, TimePoint arrival)> PresentationElement.SyncPoints => syncPoints;
    IReadOnlyList<IPresentationTrack> PresentationElement.AllTracks => tracks;

    protected PresentationElementImpl(VVector2 position)
    {
        Position = CreateTrack<VVector2>(position, (a, b, t) => new(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t));
        Scale = FloatTrack(1f);
        Rotation = FloatTrack(0f);
        Alpha = FloatTrack(1f);
    }

    private Track<T> CreateTrack<T>(T initial, Func<T, T, float, T> lerp)
    {
        var track = new TrackImpl<T>(initial, lerp);
        tracks.Add(track);
        return track;
    }

    protected Track<float> FloatTrack(float initial) => CreateTrack(initial, (a, b, t) => a + (b - a) * t);
    protected Track<VColor> ColorTrack(VColor initial) => CreateTrack(initial, VColor.Lerp);
    protected Track<T> DiscreteTrack<T>(T initial) => CreateTrack(initial, (a, b, t) => t < 1f ? a : b);

    void PresentationElement.AddSyncPoint(int stage)
    {
        if (stage <= Cursor.Stage) throw new ArgumentException($"Sync({stage}) must be greater than the current stage ({Cursor.Stage}).");
        syncPoints.Add((stage, Cursor));
        Cursor = new(stage, 0f);
    }

    IPresentationElementView PresentationElement.Instantiate(Transform parent, bool isMasked) => CreateView(parent, isMasked);
    protected abstract PresentationElementView CreateView(Transform parent, bool isMasked);
}

internal abstract class PresentationElementView : IPresentationElementView
{
    private readonly PresentationElement element;
    private VVector2 position;
    private float scale = 1f;
    protected GameObject Root { get; }

    protected PresentationElementView(PresentationElement element, string name, Transform parent)
    {
        this.element = element;
        Root = UnityHelper.CreateObject(name, parent, UnityEngine.Vector3.zero, LayerExpansion.GetUILayer());
    }

    protected abstract void OnApply(float time, float alpha);
    protected virtual void OnShown() { }
    protected virtual (VVector2 min, VVector2 max) LocalBounds => (VVector2.Zero, VVector2.Zero);

    public VVector2 GetCorner(ElementCorner corner)
    {
        var (min, max) = LocalBounds;
        var local = corner switch
        {
            ElementCorner.TopLeft => new VVector2(min.x, max.y),
            ElementCorner.TopRight => new VVector2(max.x, max.y),
            ElementCorner.BottomLeft => new VVector2(min.x, min.y),
            ElementCorner.BottomRight => new VVector2(max.x, min.y),
            _ => (min + max) * 0.5f
        };
        return position + local * scale;
    }

    public void Apply(float time, float z, VVector2 origin)
    {
        if (!Root) return;

        float alpha = element.Alpha.Evaluate(time);
        bool visible = alpha > 0f;
        if (Root.activeSelf != visible)
        {
            Root.SetActive(visible);
            if (visible) OnShown();
        }
        if (!visible) return;

        position = origin + element.Position.Evaluate(time);
        scale = element.Scale.Evaluate(time);
        Root.transform.localPosition = new(position.x, position.y, z);
        Root.transform.localScale = new(scale, scale, 1f);
        Root.transform.localEulerAngles = new(0f, 0f, element.Rotation.Evaluate(time));
        OnApply(time, alpha);
    }
}
