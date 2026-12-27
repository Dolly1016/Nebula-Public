using Virial.Media.Presentations;
using Virial.Text;

namespace Nebula.Modules.GUIWidget.Presentations;

internal class PresentationImpl : Presentation
{
    private readonly List<PresentationElement> elements = [];
    public VVector2 CanvasSize { get; }
    public float Duration { get; set; }
    public bool Loop { get; set; }
    public float LoopInterval { get; set; }
    IReadOnlyList<PresentationElement> Presentation.Elements => elements;

    public PresentationImpl(VVector2 canvasSize, float duration, bool loop, float loopInterval)
    {
        CanvasSize = canvasSize;
        Duration = duration;
        Loop = loop;
        LoopInterval = loopInterval;
    }

    public T Add<T>(T element) where T : PresentationElement
    {
        elements.Add(element);
        return element;
    }
}

internal class PresentationLibraryImpl : PresentationLibrary
{
    private const float DefaultTextWidth = 3f;

    public Presentation Create(VVector2 canvasSize, float duration = 0f, bool loop = true, float loopInterval = 1f) => new PresentationImpl(canvasSize, duration, loop, loopInterval);
    public ImageElement Image(Image image, VVector2 position, float height, bool flipX = false) => new ImageElementImpl(image, position, height, flipX);
    public RectangleElement Rectangle(VVector2 center, VVector2 size, VColor? color = null) => new RectangleElementImpl(center, size, color ?? new VColor(1f, 1f, 1f, 0.25f));
    public TextElement Text(string text, VVector2 position, float fontSize = 1.5f, VColor? color = null, TextAttribute? attribute = null) => new TextElementImpl(text, position, fontSize, color ?? VColor.White, DefaultTextWidth, false, attribute);
    public TextElement WrappedText(string text, VVector2 position, float width, float fontSize = 1.5f, VColor? color = null, TextAttribute? attribute = null) => new TextElementImpl(text, position, fontSize, color ?? VColor.White, width, true, attribute);
    public TextElement Mark(MarkType type, VVector2 position, float fontSize = 4f, VColor? color = null) => Text(GetMarkText(type), position, fontSize, color ?? VColor.Red);
    public CrewElement Crew(int colorId, VVector2 position, float size = 1f) => new CrewElementImpl(colorId, position, size);
    public ArrowElement Arrow(VVector2 from, VVector2 to, VColor? color = null, float thickness = 0.05f) => new ArrowElementImpl(from, to, color ?? VColor.White, thickness);

    private static string GetMarkText(MarkType type) => type switch
    {
        MarkType.Cross => "×",
        MarkType.Exclamation => "!",
        MarkType.Question => "?",
        MarkType.Check => "✓",
        _ => ""
    };
}

internal static class PresentationTimeline
{
    public static float ToTime(TimePoint point, float[] stageTimes) => (point.Stage < stageTimes.Length ? stageTimes[point.Stage] : 0f) + point.Offset;

    public static float Resolve(Presentation presentation)
    {
        var syncPoints = presentation.Elements.SelectMany(e => e.SyncPoints).ToArray();
        int maxStage = syncPoints.Length > 0 ? syncPoints.Max(s => s.stage) : 0;
        float[] stageTimes = new float[maxStage + 1];
        for (int stage = 1; stage <= maxStage; stage++)
        {
            float time = stageTimes[stage - 1];
            foreach (var point in syncPoints) if (point.stage == stage) time = Mathn.Max(time, ToTime(point.arrival, stageTimes));
            stageTimes[stage] = time;
        }

        float end = presentation.Duration;
        foreach (var track in presentation.Elements.SelectMany(e => e.AllTracks))
        {
            track.Resolve(stageTimes);
            end = Mathn.Max(end, track.EndTime);
        }
        return end;
    }
}
