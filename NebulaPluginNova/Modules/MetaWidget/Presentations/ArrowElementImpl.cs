using Virial.Media.Presentations;

namespace Nebula.Modules.GUIWidget.Presentations;

internal class ArrowElementImpl : PresentationElementImpl, ArrowElement
{
    private const int VerticesPerCorner = 3;

    private readonly VVector2 direction;
    public Track<VColor> Color { get; }
    public Track<float> Progress { get; }
    public Track<float> Thickness { get; }
    public Track<float> HeadLength { get; }
    public Track<float> HeadWidth { get; }
    public Track<float> CornerRadius { get; }

    public ArrowElementImpl(VVector2 from, VVector2 to, VColor color, float thickness) : base(from)
    {
        direction = new(to.x - from.x, to.y - from.y);
        Color = ColorTrack(color);
        Progress = FloatTrack(1f);
        Thickness = FloatTrack(thickness);
        HeadLength = FloatTrack(thickness * 3.5f);
        HeadWidth = FloatTrack(thickness * 3.5f);
        CornerRadius = FloatTrack(thickness * 0.3f);
    }

    public ArrowElement Grow(float duration, Easing easing = Easing.Out)
    {
        Progress.Add(Cursor, 0f, 0f);
        Progress.Add(Cursor, duration, 1f, easing);
        Alpha.Add(Cursor, 0f, 1f);
        Cursor += duration;
        return this;
    }

    public ArrowElement ResizeTo(float thickness, float duration, Easing easing = Easing.InOut)
    {
        float ratio = thickness / Mathn.Max(0.0001f, Thickness.LastValue);
        HeadLength.Add(Cursor, duration, HeadLength.LastValue * ratio, easing);
        HeadWidth.Add(Cursor, duration, HeadWidth.LastValue * ratio, easing);
        CornerRadius.Add(Cursor, duration, CornerRadius.LastValue * ratio, easing);
        Thickness.Add(Cursor, duration, thickness, easing);
        Cursor += duration;
        return this;
    }

    protected override PresentationElementView CreateView(Transform parent, bool isMasked) => new View(this, parent, isMasked);

    private class View : PresentationElementView
    {
        private readonly ArrowElementImpl element;
        private readonly MeshRenderer renderer;
        private readonly MeshFilter filter;
        private readonly float length;
        private (float, float, float, float, float)? lastShape = null;

        public View(ArrowElementImpl element, Transform parent, bool isMasked) : base(element, "Arrow", parent)
        {
            this.element = element;
            length = element.direction.Magnitude;
            (renderer, filter) = UnityHelper.CreateMeshRenderer("Mesh", Root.transform, UnityEngine.Vector3.zero, LayerExpansion.GetUILayer(), null, isMasked ? UnityHelper.GetMeshRendererMaskedMaterial() : UnityHelper.GetMeshRendererMaterial());
            renderer.sharedMaterial.mainTexture = Texture2D.whiteTexture;
            renderer.sortingOrder = 10;
            filter.transform.localEulerAngles = new(0f, 0f, Mathn.Atan2(element.direction.y, element.direction.x).RadToDeg());
        }

        protected override void OnApply(float time, float alpha)
        {
            var shape = (length * Mathn.Clamp01(element.Progress.Evaluate(time)), element.Thickness.Evaluate(time), element.HeadLength.Evaluate(time), element.HeadWidth.Evaluate(time), element.CornerRadius.Evaluate(time));
            if (lastShape != shape)
            {
                lastShape = shape;
                BuildMesh(filter.mesh, shape.Item1, shape.Item2, shape.Item3, shape.Item4, shape.Item5);
            }
            renderer.sharedMaterial.color = element.Color.Evaluate(time).AlphaMultiplied(alpha).ToUnityColor();
        }
    }

    private static void BuildMesh(Mesh mesh, float length, float thickness, float headLength, float headWidth, float cornerRadius)
    {
        mesh.Clear();
        if (length <= 0.0001f) return;

        if (headLength > length)
        {
            headWidth *= length / headLength;
            headLength = length;
        }

        float neck = length - headLength;
        float halfThickness = Mathn.Min(thickness, headWidth) * 0.5f;
        float halfHead = headWidth * 0.5f;

        List<VVector2> outline = [];
        if (neck > 0.0001f)
        {
            outline.Add(new(0f, -halfThickness));
            outline.Add(new(neck, -halfThickness));
        }
        outline.Add(new(neck, -halfHead));
        outline.Add(new(length, 0f));
        outline.Add(new(neck, halfHead));
        if (neck > 0.0001f)
        {
            outline.Add(new(neck, halfThickness));
            outline.Add(new(0f, halfThickness));
        }

        var rounded = RoundCorners(outline, cornerRadius);

        var vertices = new UnityEngine.Vector3[rounded.Count + 1];
        var uvs = new UnityEngine.Vector2[rounded.Count + 1];
        vertices[0] = new(neck + headLength * 0.35f, 0f, 0f);
        uvs[0] = new(0.5f, 0.5f);
        for (int i = 0; i < rounded.Count; i++)
        {
            vertices[i + 1] = new(rounded[i].x, rounded[i].y, 0f);
            uvs[i + 1] = new(0.5f, 0.5f);
        }

        var triangles = new int[rounded.Count * 3];
        for (int i = 0; i < rounded.Count; i++)
        {
            triangles[i * 3] = 0;
            triangles[i * 3 + 1] = (i + 1) % rounded.Count + 1;
            triangles[i * 3 + 2] = i + 1;
        }

        mesh.vertices = vertices;
        mesh.uv = uvs;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
    }

    //多角形の各頂点を、両側の辺に接する円弧上の頂点に置き換える
    private static List<VVector2> RoundCorners(List<VVector2> outline, float radius)
    {
        List<VVector2> result = [];
        int count = outline.Count;
        for (int i = 0; i < count; i++)
        {
            var prev = outline[(i + count - 1) % count];
            var corner = outline[i];
            var next = outline[(i + 1) % count];

            var toPrev = prev - corner;
            var toNext = next - corner;
            float prevLength = toPrev.Magnitude, nextLength = toNext.Magnitude;
            if (radius <= 0f || prevLength < 0.0001f || nextLength < 0.0001f)
            {
                for (int j = 0; j < VerticesPerCorner; j++) result.Add(corner);
                continue;
            }
            toPrev /= prevLength;
            toNext /= nextLength;

            float halfAngle = Mathn.Acos(Mathn.Clamp(VVector2.Dot(toPrev, toNext), -1f, 1f)) * 0.5f;
            if (halfAngle < 0.0001f || halfAngle > Mathn.PI * 0.5f - 0.0001f)
            {
                for (int j = 0; j < VerticesPerCorner; j++) result.Add(corner);
                continue;
            }

            float tangentDistance = Mathn.Min(radius / Mathn.Tan(halfAngle), Mathn.Min(prevLength, nextLength) * 0.5f);
            float actualRadius = tangentDistance * Mathn.Tan(halfAngle);
            var arcCenter = corner + (toPrev + toNext).Normalized * (actualRadius / Mathn.Sin(halfAngle));
            var start = corner + toPrev * tangentDistance;
            var end = corner + toNext * tangentDistance;

            float startAngle = Mathn.Atan2(start.y - arcCenter.y, start.x - arcCenter.x);
            float endAngle = Mathn.Atan2(end.y - arcCenter.y, end.x - arcCenter.x);
            float delta = endAngle - startAngle;
            if (delta > Mathn.PI) delta -= Mathn.PI2;
            else if (delta < -Mathn.PI) delta += Mathn.PI2;
            for (int j = 0; j < VerticesPerCorner; j++)
            {
                float angle = startAngle + delta * j / (VerticesPerCorner - 1);
                result.Add(arcCenter + new VVector2(Mathn.Cos(angle), Mathn.Sin(angle)) * actualRadius);
            }
        }
        return result;
    }
}
