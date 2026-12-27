using BepInEx.Unity.IL2CPP.Utils.Collections;
using Nebula.Patches;
using Virial;

namespace Nebula.Modules;

internal static class FutureAvoidanceConsole
{
    static private readonly IDividedSpriteLoader doorSprite = DividedSpriteLoader.FromResource("Nebula.Resources.LobbyFutureDoor.png", 100f, 5, 1);
    static private readonly IDividedSpriteLoader voidSprite = DividedSpriteLoader.FromResource("Nebula.Resources.LobbyFutureVoid.png", 100f, 4, 1);

    //背景のドアとぴったり重なる位置
    static private readonly Vector2 doorPosition = new(0.04f, 3.403f);
    static private readonly Vector2 smokePosition = new(0.04f, 3.1f);
    static private readonly Vector2 steamPosition = new(0.04f, 3.38f);

    static private OptionsConsole? console = null;
    static private SpriteRenderer voidRenderer = null!;
    static private bool isOpening = false;
    static private int openingId = 0;
    static private int steamId = 0;

    static public void Create(LobbyBehaviour lobby)
    {
        FutureAvoidance.Reset();
        isOpening = false;

        var useIcon = (ImageNames)ModImageNames.FutureAvoidance;
        console = LobbyConsoles.Create(lobby, doorPosition, FutureAvoidanceViewer.OpenLatest, useIcon);
        if (console == null) return;

        console.transform.position = new(doorPosition.x, doorPosition.y, 0.5f);
        console.Outline.sprite = doorSprite.GetSprite(0);

        voidRenderer = UnityHelper.CreateObject<SpriteRenderer>("Void", console.transform, new(0f, 0f, 0.1f), console.gameObject.layer);
        voidRenderer.gameObject.SetActive(false);

        var origSettings = AmongUsLLImpl.HudManagerBridge.UseButtonVanillaSettings[ImageNames.UseButton];
        HudManager.Instance.UseButton.fastUseSettings[useIcon] = new() { ButtonType = origSettings.ButtonType, FontMaterial = origSettings.FontMaterial, Image = origSettings.Image, Text = (StringNames)ModStringNames.FutureAvoidance };

        GameOperatorManager.Instance?.RegisterReleasedAction(FutureAvoidanceViewer.Close, new GameObjectLifespan(lobby.gameObject));
    }

    static public void PlayAvoidance(Action onFinished)
    {
        if (console.AsBoolFast())
            console!.StartCoroutine(CoPlayAvoidance(console, ++openingId, onFinished).WrapToIl2Cpp());
        else
            onFinished.Invoke();
    }

    static public void PlaySteam()
    {
        //自身の演出を優先する
        if (!console.AsBoolFast() || isOpening) return;
        console!.StartCoroutine(CoPlaySteam(console, ++steamId).WrapToIl2Cpp());
    }

    static private void PlayPoof(OptionsConsole console, Vector2 position, float z, float scale)
    {
        var prefab = RoleManager.InstanceExists ? RoleManager.Instance.vanish_PoofAnim : null;
        if (!prefab.AsBoolFast()) return;

        var anim = GameObject.Instantiate(prefab!, console.transform.parent);
        anim.transform.position = new(position.x, position.y, z);
        anim.transform.localScale = new(scale, scale, 1f);
        anim.gameObject.layer = console.gameObject.layer;
        anim.SetMaskLayerBasedOnWhoShouldSee(true);

        var material = anim.Renderer.material;
        material.SetColor("_BodyColor", new Color(0.55f, 0.27f, 0.78f));
        material.SetColor("_BackColor", new Color(0.32f, 0.13f, 0.5f));
        material.SetColor("_VisorColor", new Color(0.8f, 0.58f, 0.95f));

        //RoleEffectAnimation.Playはプレイヤーに参照が残る
        anim.Animator.Play(anim.Clip, 1f);
        GameObject.Destroy(anim.gameObject, anim.Clip.length);
    }

    static private void UpdateDoor(OptionsConsole console, int frame, float time, bool rattling)
    {
        console.Outline.sprite = doorSprite.GetSprite(frame);
        console.transform.position = new(doorPosition.x + (rattling ? ((int)(time / 0.03f) % 2 == 0 ? 0.012f : -0.012f) : 0f), doorPosition.y, 0.5f);
        voidRenderer.gameObject.SetActive(frame != 0);
        voidRenderer.sprite = voidSprite.GetSprite((int)(time / 0.1f) % 4);
    }

    static private IEnumerator CoPlayAvoidance(OptionsConsole console, int id, Action onFinished)
    {
        const float OpenTime = 0.24f;
        const float CloseTime = 1f;
        const float FinishTime = 1.2f;

        isOpening = true;

        bool opened = false, finished = false;
        for (float t = 0f; t < FinishTime && id == openingId; t += Time.deltaTime)
        {
            int frame = t switch
            {
                < OpenTime => (int)(t / 0.04f) % 2,
                < OpenTime + 0.03f => 2,
                < OpenTime + 0.06f => 3,
                < CloseTime => 4,
                < CloseTime + 0.04f => 3,
                < CloseTime + 0.08f => 2,
                _ => 0
            };
            UpdateDoor(console, frame, t, t < OpenTime);

            if (!opened && t >= OpenTime)
            {
                opened = true;
                PlayPoof(console, smokePosition, -4f, 1.8f);
                HudManager.Instance.PlayerCam.ShakeScreen(0.4f, 0.12f);
            }
            if (!finished && t >= CloseTime)
            {
                finished = true;
                onFinished.Invoke();
            }
            yield return null;
        }

        if (id != openingId) yield break;

        isOpening = false;
        UpdateDoor(console, 0, 0f, false);
        if (!finished) onFinished.Invoke();
    }

    static private IEnumerator CoPlaySteam(OptionsConsole console, int id)
    {
        const float LeakTime = 0.12f;

        bool leaked = false;
        for (float t = 0f; t < 0.6f; t += Time.deltaTime)
        {
            if (!isOpening && id == steamId) UpdateDoor(console, t > LeakTime ? 1 : 0, t, t < 0.5f);
            if (!leaked && t >= LeakTime)
            {
                leaked = true;
                PlayPoof(console, steamPosition, -1f, 0.75f);
            }
            yield return null;
        }

        if (!isOpening && id == steamId) UpdateDoor(console, 0, 0f, false);
    }
}
