using Nebula.Behavior;
using Nebula.Modules.GUIWidget;
using Virial.Media;
using Virial.Text;

namespace Nebula.Modules;

internal static class PlayerSelectWindow
{
    private const float TileWidth = 1.95f;
    private const float TileHeight = 0.62f;
    private const float TileMargin = 0.1f;

    static private readonly VColor SelectedColor = new(1f, 0.85f, 0.2f);

    static public MetaScreen Open(IReadOnlyList<GamePlayer> players, GamePlayer? selected, Action<GamePlayer> onSelected)
    {
        int columns = players.Count > 15 ? 4 : 3;
        int rows = (players.Count + columns - 1) / columns;
        Vector2 size = new(columns * (TileWidth + TileMargin), rows * (TileHeight + TileMargin));

        var window = MetaScreen.GenerateWindow(size, HudManager.Instance.transform, Vector3.zero, true, true, background: BackgroundSetting.Modern);
        window.SetWidget(new NoSGameObjectGUIWrapper(GUIAlignment.Center, () =>
        {
            var holder = UnityHelper.CreateObject("Players", null, Vector3.zero, LayerExpansion.GetUILayer());
            for (int i = 0; i < players.Count; i++)
            {
                var player = players[i];
                var tile = CreateTile(player, player == selected, holder.transform, () =>
                {
                    window.CloseScreen();
                    onSelected.Invoke(player);
                });
                tile.transform.localPosition = new((i % columns - (columns - 1) * 0.5f) * (TileWidth + TileMargin), ((rows - 1) * 0.5f - i / columns) * (TileHeight + TileMargin), 0f);
            }
            return (holder, new(size.x, size.y));
        }), new Vector2(0.5f, 0.5f), out _);
        return window;
    }

    static private GameObject CreateTile(GamePlayer player, bool isSelected, Transform parent, Action onClick)
    {
        var background = UnityHelper.CreateObject<SpriteRenderer>("Player", parent, Vector3.zero, LayerExpansion.GetUILayer());
        background.sprite = GUIModernButton.ModernButtonSprite.GetSprite(0);
        background.drawMode = SpriteDrawMode.Sliced;
        background.tileMode = SpriteTileMode.Continuous;
        background.size = new(TileWidth, TileHeight);
        var defaultColor = isSelected ? SelectedColor.ToUnityColor() : Color.white;
        background.color = defaultColor;

        var collider = background.gameObject.AddComponent<BoxCollider2D>();
        collider.isTrigger = true;
        collider.size = new(TileWidth, TileHeight);

        var button = background.gameObject.SetUpButton(true);
        button.OnClick.AddListener(onClick);
        button.OnMouseOver.AddListener(() =>
        {
            background.sprite = GUIModernButton.ModernButtonSprite.GetSprite(1);
            background.color = Color.white;
        });
        button.OnMouseOut.AddListener(() =>
        {
            background.sprite = GUIModernButton.ModernButtonSprite.GetSprite(0);
            background.color = defaultColor;
        });

        const float iconX = -TileWidth * 0.5f + 0.32f;
        var icon = AmongUsUtil.GetPlayerIcon(player.DefaultOutfit, background.transform, new(iconX, -0.03f, -0.5f), new(0.33f, 0.33f, 1f), includePet: false);

        const float textWidth = TileWidth - 0.75f;
        var (name, color) = player.GetDecoratedName(player.PlayerName);
        var attribute = GUI.API.GenerateAttribute(AttributeParams.StandardBaredLeftNonFlexible, color, new(1.6f, 0.7f, 1.6f), new(textWidth, TileHeight - 0.1f));
        var text = new NoSGUIText(GUIAlignment.Left, attribute, GUI.API.RawTextComponent(name)).Instantiate(new(textWidth, TileHeight), out _)!;
        text.transform.SetParent(background.transform, false);
        text.transform.localPosition = new((TileWidth - textWidth) * 0.5f - 0.08f, 0f, -0.1f);

        if (player.Unbox().WasDeadAtLastMeetingEnd)
        {
            var original = HudManager.Instance.MeetingPrefab.PlayerButtonPrefab.XMark;
            var xMark = UnityHelper.CreateObject<SpriteRenderer>("XMark", background.transform, new(iconX, 0f, -1f), LayerExpansion.GetUILayer());
            xMark.sprite = original.sprite;
            xMark.color = original.color;
            xMark.transform.localScale = Vector3.one * (0.5f / original.sprite.bounds.size.y);
            xMark.transform.SetParent(icon.cosmetics.transform, true);
            //描画順はSortingGroupに書き換えられる
            xMark.gameObject.AddComponent<ScriptBehaviour>().UpdateHandler += () => xMark.SetBothOrder(3000);
        }

        return background.gameObject;
    }
}
