using AmongUs.GameOptions;
using Nebula.Configuration;
using TMPro;
using GameModes = Virial.Game.GameModes;

namespace Nebula.Game;

[NebulaRPCHolder]
internal static class RandomMapSelector
{
    static private byte? revealedMapId = null;
    static private TextMeshPro? randomText = null;

    static private bool IsRandomMapActive =>
        (GeneralConfigurations.CurrentGameMode == GameModes.Standard || GeneralConfigurations.CurrentGameMode == GameModes.FreePlay) &&
        GeneralConfigurations.RandomMapOption && !Patches.TitleFreePlay.IsActive;

    static public void DecideMap(bool withEffect)
    {
        if (!AmongUsClient.Instance || !AmongUsClient.Instance.AmHost) return;
        if (!IsRandomMapActive) return;

        var candidates = GeneralConfigurations.RandomMapEntries.Where(e => e.IsEnabled).Select(e => e.MapId).ToArray();
        if (candidates.Length == 0) return; //抽選対象が無ければ、今のマップのまま

        byte mapId = candidates[System.Random.Shared.Next(candidates.Length)];

        var options = GameOptionsManager.Instance.CurrentGameOptions;
        options.SetByte(ByteOptionNames.MapId, mapId);
        GameOptionsManager.Instance.GameHostOptions = options;
        GameManager.Instance?.LogicOptions.SyncOptions();

        RpcReveal.Invoke((mapId, withEffect));
    }

    static private readonly RemoteProcess<(byte mapId, bool withEffect)> RpcReveal = new("RevealRandomMap", (message, _) =>
    {
        revealedMapId = message.mapId;
        if (message.withEffect && GameStartManager.InstanceExists) PlayRevealEffect(GameStartManager.Instance);
    });

    //開示した状態を取り消し、ロビーのマップ表示を戻す
    static public void ResetReveal() => revealedMapId = null;

    static public void UpdateLobbyMapView(GameStartManager manager)
    {
        bool showRandom = IsRandomMapActive && revealedMapId == null;
        if (revealedMapId != null) manager.UpdateMapImage((MapNames)revealedMapId.Value);

        manager.MapImage.enabled = !showRandom;

        var text = GetOrCreateRandomText(manager);
        if (text != null && text.gameObject.activeSelf != showRandom) text.gameObject.SetActive(showRandom);
    }

    static private TextMeshPro? GetOrCreateRandomText(GameStartManager manager)
    {
        if (randomText.AsBoolFast()) return randomText;

        //ローカルロビーで出る「ローカル」の文字と同じ見た目にするため、その文字を複製する
        var original = manager.LocalLabel.GetComponentInChildren<TextMeshPro>(true);
        if (!original.AsBoolFast()) return null;

        var mapImage = manager.MapImage;
        randomText = GameObject.Instantiate(original, mapImage.transform.parent, true);
        randomText.gameObject.name = "RandomMapText";
        foreach (var translator in randomText.GetComponentsInChildren<TextTranslatorTMP>(true)) GameObject.Destroy(translator);

        randomText.rectTransform.pivot = new(0.5f, 0.5f);
        randomText.alignment = TextAlignmentOptions.Center;
        randomText.transform.position = mapImage.transform.position + new Vector3(0f, 0f, -0.1f);
        randomText.text = Language.Translate("ui.lobby.randomMap");
        randomText.fontStyle |= FontStyles.Bold;
        randomText.gameObject.SetActive(false);
        return randomText;
    }

    static private void PlayRevealEffect(GameStartManager manager)
    {
        var prefab = RoleManager.InstanceExists ? RoleManager.Instance.vanish_PoofAnim : null;
        if (!prefab.AsBoolFast() || !PlayerControl.LocalPlayer.AsBoolFast()) return;

        var mapImage = manager.MapImage;
        var mapTransform = mapImage.transform;
        var originalScale = GetOriginalMapImageScale(mapImage);

        var anim = GameObject.Instantiate(prefab!, mapTransform.parent);
        anim.transform.localPosition = mapTransform.localPosition + new Vector3(0f, 0f, -0.5f);
        anim.transform.localScale = Vector3.Scale(new(1.3f, 0.65f, 1f), originalScale);

        anim.gameObject.layer = mapImage.gameObject.layer;
        anim.Renderer.gameObject.layer = mapImage.gameObject.layer;
        anim.Renderer.sortingOrder = mapImage.sortingOrder + 1;
        anim.SetMaskLayerBasedOnWhoShouldSee(true);

        var material = anim.Renderer.material;
        material.SetColor("_BodyColor", new Color(0.55f, 0.55f, 0.55f));
        material.SetColor("_BackColor", new Color(0.4f, 0.4f, 0.4f));
        material.SetColor("_VisorColor", new Color(0.7f, 0.7f, 0.7f));

        anim.Play(PlayerControl.LocalPlayer, null, false, RoleEffectAnimation.SoundType.Global, 0f, true, 0f);

        manager.StartCoroutine(CoGrowMapImage(mapImage, originalScale).WrapToIl2Cpp());
    }

    static private SpriteRenderer? scaledMapImage = null;
    static private Vector3 scaledMapImageOriginalScale = Vector3.one;

    static private Vector3 GetOriginalMapImageScale(SpriteRenderer mapImage)
    {
        if (scaledMapImage != mapImage)
        {
            scaledMapImage = mapImage;
            scaledMapImageOriginalScale = mapImage.transform.localScale;
        }
        return scaledMapImageOriginalScale;
    }

    static private IEnumerator CoGrowMapImage(SpriteRenderer mapImage, Vector3 originalScale)
    {
        const float duration = 0.2f;
        var mapTransform = mapImage.transform;
        float t = 0f;
        while (t < duration)
        {
            if (!mapImage.AsBoolFast()) yield break;
            if (!mapImage.gameObject.activeInHierarchy)
            {
                mapTransform.localScale = originalScale;
                yield break;
            }

            float p = t / duration;
            p = 1f - (1f - p) * (1f - p);
            mapTransform.localScale = originalScale * p;

            yield return null;
            t += Time.deltaTime;
        }

        if (mapImage.AsBoolFast()) mapTransform.localScale = originalScale;
    }
}
