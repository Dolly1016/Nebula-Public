using Nebula.Modules.Cosmetics;
using Virial.Media.Presentations;

namespace Nebula.Modules.GUIWidget.Presentations;

internal static class CrewSprites
{
    public record Animation(Sprite[] Frames, float FrameRate)
    {
        public Sprite? GetFrame(float time) => Frames.Length == 0 ? null : Frames[(int)(Math.Max(0f, time) * FrameRate) % Frames.Length];
    }

    private static Dictionary<CrewPose, Animation>? animations = null;

    public static Animation Get(CrewPose pose)
    {
        if (animations == null) Load();
        return animations![pose];
    }

    private static void Load()
    {
        PlayerAnimationGroup group = null!;
        foreach (var g in AmongUsClient.Instance.PlayerPrefab.GetComponentInChildren<PlayerAnimations>(true).animationGroups)
        {
            if (g.BodyType == PlayerBodyTypes.Normal) { group = g; break; }
        }

        var sampler = UnityHelper.CreateObject<SpriteRenderer>("CrewSpriteSampler", null, UnityEngine.Vector3.zero);
        sampler.gameObject.AddComponent<Animator>();
        try
        {
            animations = new()
            {
                [CrewPose.Idle] = Sample(sampler, group.IdleAnim),
                [CrewPose.Run] = Sample(sampler, group.RunAnim),
                [CrewPose.Ghost] = Sample(sampler, group.GhostIdleAnim),
            };
        }
        finally
        {
            GameObject.Destroy(sampler.gameObject);
        }
    }

    private static Animation Sample(SpriteRenderer sampler, AnimationClip clip)
    {
        float frameRate = clip.frameRate;
        int count = Mathn.Max(1, Mathn.RoundToInt(clip.length * frameRate));

        var frames = new Sprite[count];
        for (int i = 0; i < count; i++)
        {
            clip.SampleAnimation(sampler.gameObject, (i + 0.5f) / frameRate);
            frames[i] = sampler.sprite;
        }
        return new(frames, frameRate);
    }
}

internal static class KillBackgroundSprite
{
    private static Sprite? sprite = null;

    public static Sprite? Get()
    {
        if (sprite) return sprite;

        KillOverlay? overlay = HudManager.InstanceExists ? HudManager.Instance.KillOverlay : null;
        if (!overlay)
        {
            foreach (var obj in UnityEngine.Resources.FindObjectsOfTypeAll(Il2CppType.Of<KillOverlay>()))
            {
                overlay = obj.TryCast<KillOverlay>();
                if (overlay) break;
            }
        }
        if (!overlay || !overlay!.flameParent || overlay.flameParent.transform.childCount == 0) return null;

        sprite = overlay.flameParent.transform.GetChild(0).GetComponent<SpriteRenderer>()?.sprite;
        return sprite;
    }
}

internal class CrewElementImpl : PresentationElementImpl, CrewElement
{
    private const float CrewBaseScale = 0.27f;
    private const float KillBackgroundWidth = 1.2f;
    private const float KillBackgroundDuration = 0.8f;

    private readonly int colorId;
    private readonly float size;
    public Track<CrewPose> Pose { get; }
    public Track<bool> FlipX { get; }
    public Track<bool> KillBackground { get; }

    public CrewElementImpl(int colorId, VVector2 position, float size) : base(position)
    {
        this.colorId = colorId;
        this.size = size;
        Pose = DiscreteTrack(CrewPose.Idle);
        FlipX = DiscreteTrack(false);
        KillBackground = DiscreteTrack(false);
    }

    public CrewElement RunTo(VVector2 position, float duration)
    {
        var from = Position.LastValue;
        bool isGhost = Pose.LastValue == CrewPose.Ghost;
        if (Mathn.Abs(position.x - from.x) > 0.001f) FlipX.Add(Cursor, 0f, position.x < from.x);
        if (!isGhost) Pose.Add(Cursor, 0f, CrewPose.Run);
        Position.Add(Cursor, duration, position, Easing.Linear);
        Cursor += duration;
        if (!isGhost) Pose.Add(Cursor, 0f, CrewPose.Idle);
        return this;
    }

    public CrewElement Die(bool withKillBackground = false)
    {
        Pose.Add(Cursor, 0f, CrewPose.Ghost);
        if (withKillBackground)
        {
            KillBackground.Add(Cursor, 0f, true);
            KillBackground.Add(Cursor + KillBackgroundDuration, 0f, false);
        }
        return this;
    }

    protected override PresentationElementView CreateView(Transform parent, bool isMasked) => new View(this, parent, isMasked);

    private class View : PresentationElementView
    {
        private readonly CrewElementImpl element;
        private readonly SpriteRenderer renderer;
        private readonly SpriteRenderer killBackground;
        private readonly float killBackgroundScale;
        private CrewPose? lastPose = null;
        private float poseStartTime = 0f;
        private bool lastKillBackground = false;
        private float killBackgroundStartTime = 0f;

        public View(CrewElementImpl element, Transform parent, bool isMasked) : base(element, "Crew", parent)
        {
            this.element = element;
            renderer = PresentationHelpers.CreateRenderer("Body", Root.transform, CrewSprites.Get(CrewPose.Idle).GetFrame(0f), isMasked);
            renderer.transform.localScale = new(element.size * CrewBaseScale, element.size * CrewBaseScale, 1f);
            renderer.material = new(NebulaAsset.TransColorGameShader);
            int colorId = element.colorId < DynamicPalette.VanillaColorsPalette.Length ? element.colorId : 0;
            renderer.material.SetColor(PlayerMaterial.BodyColor, DynamicPalette.VanillaColorsPalette[colorId].ToUnityColor());
            renderer.material.SetColor(PlayerMaterial.BackColor, DynamicPalette.VanillaShadowColorsPalette[colorId].ToUnityColor());
            renderer.material.SetColor(PlayerMaterial.VisorColor, DynamicPalette.VanillaVisorColor.ToUnityColor());

            killBackground = PresentationHelpers.CreateRenderer("KillBackground", Root.transform, KillBackgroundSprite.Get(), isMasked, 0.01f);
            killBackgroundScale = PresentationHelpers.SpriteScale(killBackground.sprite, element.size * KillBackgroundWidth, 0f);
            killBackground.sortingOrder = 9;
            killBackground.gameObject.SetActive(false);
        }

        protected override void OnShown()
        {
            lastPose = null;
            lastKillBackground = false;
            killBackground.gameObject.SetActive(false);
        }

        protected override void OnApply(float time, float alpha)
        {
            var pose = element.Pose.Evaluate(time);
            if (lastPose != pose)
            {
                lastPose = pose;
                poseStartTime = time;
            }

            renderer.sprite = CrewSprites.Get(pose).GetFrame(time - poseStartTime);

            bool showKillBackground = element.KillBackground.Evaluate(time) && killBackground.sprite;
            if (showKillBackground != lastKillBackground)
            {
                lastKillBackground = showKillBackground;
                killBackgroundStartTime = time;
                killBackground.gameObject.SetActive(showKillBackground);
            }
            if (showKillBackground)
            {
                //バニラのキル演出と同じく、縦に広がりながら傾きを戻して現れ、最後に縦に縮んで消える。
                float t = time - killBackgroundStartTime;
                float remaining = KillBackgroundDuration - t;
                (float yScale, float angle) = t switch
                {
                    < 0.083f => (0.3f, 25f),
                    < 0.167f => (0.5f, -15f),
                    _ => (Mathn.Clamp01(remaining / 0.167f), 0f)
                };
                killBackground.transform.localScale = new(killBackgroundScale, killBackgroundScale * yScale, 1f);
                killBackground.transform.localEulerAngles = new(0f, 0f, angle);
                killBackground.color = new(1f, 1f, 1f, alpha);
            }

            renderer.flipX = element.FlipX.Evaluate(time);
            renderer.color = new(1f, 1f, 1f, alpha);
        }
    }
}
