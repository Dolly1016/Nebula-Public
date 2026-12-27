using Il2CppInterop.Runtime.Injection;

namespace Nebula.Behavior;

public class PlayerColorRenderer : MonoBehaviour
{
    static PlayerColorRenderer() => ClassInjector.RegisterTypeInIl2Cpp<PlayerColorRenderer>();

    private GamePlayer? player = null;
    private int lastColorId = -1;
    private SpriteRenderer renderer = null!;
    private Material material = null!;

    public void Awake()
    {
        renderer = GetComponent<SpriteRenderer>();
        renderer.material = HatManager.Instance.PlayerMaterial;
        material = renderer.material; //ここで複製される
    }

    public void SetPlayer(GamePlayer? player)
    {
        this.player = player;
        lastColorId = -1;
        UpdateColor();
    }

    public void Update() => UpdateColor();

    public void OnDestroy()
    {
        if (material) GameObject.Destroy(material);
    }

    private void UpdateColor()
    {
        if (player == null) return;

        if (player.CurrentOutfit.outfit.ColorId != lastColorId)
        {
            lastColorId = player.CurrentOutfit.outfit.ColorId;

            PlayerMaterial.SetColors(lastColorId, material);
        }
    }

}
