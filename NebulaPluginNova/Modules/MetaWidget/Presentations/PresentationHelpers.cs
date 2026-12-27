namespace Nebula.Modules.GUIWidget.Presentations;

internal static class PresentationHelpers
{
    private static Sprite? whiteSprite = null;

    // 1x1の大きさの白い四角
    public static Sprite WhiteSprite
    {
        get
        {
            if (!whiteSprite)
            {
                var texture = Texture2D.whiteTexture;
                whiteSprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new(0.5f, 0.5f), texture.width);
                whiteSprite.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
            }
            return whiteSprite!;
        }
    }

    public static SpriteRenderer CreateRenderer(string name, Transform parent, Sprite? sprite, bool isMasked, float z = 0f)
    {
        var renderer = UnityHelper.CreateObject<SpriteRenderer>(name, parent, new(0f, 0f, z), LayerExpansion.GetUILayer());
        renderer.sprite = sprite;
        SetUpRenderer(renderer, isMasked);
        return renderer;
    }

    public static void SetUpRenderer(SpriteRenderer renderer, bool isMasked)
    {
        renderer.sortingOrder = 10;
        renderer.maskInteraction = isMasked ? SpriteMaskInteraction.VisibleInsideMask : SpriteMaskInteraction.None;
    }

    public static float SpriteScale(Sprite? sprite, float width, float height)
    {
        if (sprite == null) return 1f;
        var size = sprite.bounds.size;
        return Mathn.Min(width > 0f ? width / size.x : float.MaxValue, height > 0f ? height / size.y : float.MaxValue);
    }
}
