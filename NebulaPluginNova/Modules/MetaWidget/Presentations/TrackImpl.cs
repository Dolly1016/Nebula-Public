using Virial.Media.Presentations;

namespace Nebula.Modules.GUIWidget.Presentations;

internal class TrackImpl<T> : Track<T>, IPresentationTrack
{
    private record Key(TimePoint Time, float Duration, T Value, Easing Easing);
    private record ResolvedKey(float Time, float Duration, T Value, Easing Easing);
    private readonly List<Key> keys = [];
    private ResolvedKey[]? resolved = null;
    private readonly Func<T, T, float, T> lerp;
    public T Initial { get; set; }
    public T LastValue => keys.Count > 0 ? keys[^1].Value : Initial;
    public float EndTime => resolved == null || resolved.Length == 0 ? 0f : resolved.Max(k => k.Time + k.Duration);

    public TrackImpl(T initial, Func<T, T, float, T> lerp)
    {
        Initial = initial;
        this.lerp = lerp;
    }

    public void Add(TimePoint time, float duration, T value, Easing easing = Easing.Linear)
    {
        keys.Add(new Key(time, Mathn.Max(0f, duration), value, easing));
        resolved = null;
    }

    public void Resolve(float[] stageTimes)
    {
        resolved = keys.Select(k => new ResolvedKey(PresentationTimeline.ToTime(k.Time, stageTimes), k.Duration, k.Value, k.Easing)).OrderBy(k => k.Time).ToArray();
    }

    public T Evaluate(float time)
    {
        if (resolved == null) Resolve([0f]);

        T value = Initial;
        foreach (var key in resolved!)
        {
            if (time < key.Time) break;
            if (key.Duration > 0f && time < key.Time + key.Duration)
                return lerp(value, key.Value, ApplyEasing(key.Easing, (time - key.Time) / key.Duration));
            value = key.Value;
        }
        return value;
    }

    private static float ApplyEasing(Easing easing, float t) => easing switch
    {
        Easing.In => t * t,
        Easing.Out => 1f - (1f - t) * (1f - t),
        Easing.InOut => t < 0.5f ? 2f * t * t : 1f - 2f * (1f - t) * (1f - t),
        _ => t
    };
}
