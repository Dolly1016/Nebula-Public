using TMPro;
using Virial.Media.Presentations;
using Virial.Text;

namespace Nebula.Modules.GUIWidget.Presentations;

internal class TextElementImpl : PresentationElementImpl, TextElement
{
    private static TextAttribute MaskedTextAttribute => Virial.NebulaAPI.GUI.GetAttribute(AttributeAsset.DocumentBold);
    private static TextAttribute BaredTextAttribute => new(GUI.Instance.GetAttribute(AttributeParams.StandardBaredBoldLeft)) { FontSize = new(1.2f, 0.6f, 1.2f), Size = new(5f, 6f) };

    private readonly float fontSize;
    private readonly float width;
    private readonly bool wordWrap;
    private readonly TextAttribute? attribute;
    public Track<string> Content { get; }
    public Track<VColor> Color { get; }

    public TextElementImpl(string text, VVector2 position, float fontSize, VColor color, float width, bool wordWrap, TextAttribute? attribute) : base(position)
    {
        this.fontSize = fontSize;
        this.width = width;
        this.wordWrap = wordWrap;
        this.attribute = attribute;
        Content = DiscreteTrack(text);
        Color = ColorTrack(color);
    }

    public TextElement SetText(string text)
    {
        Content.Add(Cursor, 0f, text);
        return this;
    }

    protected override PresentationElementView CreateView(Transform parent, bool isMasked) => new View(this, parent, isMasked);

    private class View : PresentationElementView
    {
        private readonly TextElementImpl element;
        private readonly TextMeshPro tmp;
        private string? lastText = null;

        public View(TextElementImpl element, Transform parent, bool isMasked) : base(element, "Text", parent)
        {
            this.element = element;
            tmp = UnityEngine.Object.Instantiate(VanillaAsset.StandardTextPrefab, Root.transform);
            tmp.transform.localPosition = UnityEngine.Vector3.zero;
            tmp.gameObject.layer = LayerExpansion.GetUILayer();
            NoSGUIText.ReflectAttribute(element.attribute ?? (isMasked ? MaskedTextAttribute : BaredTextAttribute), tmp, element.width);
            tmp.enableAutoSizing = false;
            tmp.fontSize = element.fontSize;
            tmp.enableWordWrapping = element.wordWrap;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = new(element.width, element.fontSize * 0.2f);
            tmp.sortingOrder = 10;
        }

        protected override (VVector2 min, VVector2 max) LocalBounds
        {
            get
            {
                var bounds = tmp.textBounds;
                UnityEngine.Vector3 min = bounds.min, max = bounds.max;
                return (new(min.x, min.y), new(max.x, max.y));
            }
        }

        protected override void OnApply(float time, float alpha)
        {
            var text = element.Content.Evaluate(time);
            if (text != lastText)
            {
                lastText = text;
                tmp.text = text;
                tmp.ForceMeshUpdate();
            }
            tmp.color = element.Color.Evaluate(time).AlphaMultiplied(alpha).ToUnityColor();
        }
    }
}
