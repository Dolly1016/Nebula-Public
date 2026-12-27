using Virial.Media.Presentations;

namespace Nebula.Modules.GUIWidget.Presentations;

internal class RectangleElementImpl : PresentationElementImpl, RectangleElement
{
    private readonly VVector2 size;
    public Track<VColor> Color { get; }

    public RectangleElementImpl(VVector2 center, VVector2 size, VColor color) : base(center)
    {
        this.size = size;
        Color = ColorTrack(color);
    }

    protected override PresentationElementView CreateView(Transform parent, bool isMasked) => new View(this, parent, isMasked);

    private class View : PresentationElementView
    {
        private readonly RectangleElementImpl element;
        private readonly SpriteRenderer renderer;

        public View(RectangleElementImpl element, Transform parent, bool isMasked) : base(element, "Rectangle", parent)
        {
            this.element = element;
            renderer = PresentationHelpers.CreateRenderer("Renderer", Root.transform, PresentationHelpers.WhiteSprite, isMasked);
            renderer.transform.localScale = new(element.size.x, element.size.y, 1f);
        }

        protected override void OnApply(float time, float alpha) => renderer.color = element.Color.Evaluate(time).AlphaMultiplied(alpha).ToUnityColor();
    }
}
