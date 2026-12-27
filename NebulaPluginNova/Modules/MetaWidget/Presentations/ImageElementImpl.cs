using Virial.Media.Presentations;

namespace Nebula.Modules.GUIWidget.Presentations;

internal class ImageElementImpl : PresentationElementImpl, ImageElement
{
    private readonly Image image;
    private readonly float height;
    private readonly bool flipX;
    public Track<VColor> Color { get; }

    public ImageElementImpl(Image image, VVector2 position, float height, bool flipX) : base(position)
    {
        this.image = image;
        this.height = height;
        this.flipX = flipX;
        Color = ColorTrack(VColor.White);
    }

    protected override PresentationElementView CreateView(Transform parent, bool isMasked) => new View(this, parent, isMasked);

    private class View : PresentationElementView
    {
        private readonly ImageElementImpl element;
        private readonly SpriteRenderer renderer;

        public View(ImageElementImpl element, Transform parent, bool isMasked) : base(element, "Image", parent)
        {
            this.element = element;
            var sprite = element.image.GetSprite();
            renderer = PresentationHelpers.CreateRenderer("Renderer", Root.transform, sprite, isMasked);
            renderer.flipX = element.flipX;
            float imageScale = PresentationHelpers.SpriteScale(sprite, 0f, element.height);
            renderer.transform.localScale = new(imageScale, imageScale, 1f);
        }

        protected override void OnApply(float time, float alpha) => renderer.color = element.Color.Evaluate(time).AlphaMultiplied(alpha).ToUnityColor();
    }
}
