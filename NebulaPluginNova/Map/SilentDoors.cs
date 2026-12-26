namespace Nebula.Map;

//視界外のドアの開閉を見えなくする。影の中のドアは閉じて見せるか、靄をかける。
internal static class SilentDoors
{
    private static readonly DividedSpriteLoader verticalMist = DividedSpriteLoader.FromResource("Nebula.Resources.DoorMistVert.png", 100f, 4, 2).SetFullRect();
    private static readonly DividedSpriteLoader horizontalMist = DividedSpriteLoader.FromResource("Nebula.Resources.DoorMistHort.png", 100f, 4, 2).SetFullRect();
    private const float MistFrameDuration = 0.2f;
    private const float SightMargin = 0.06f;
    private const float ObstructionOnlyRange = 10f;
    private static readonly float[] sightRates = [0f, -0.4f, 0.4f, -0.8f, 0.8f];

    //影の中に、閉じた絵と実際の絵を重ねる
    private record ShadowDoor(SpriteRenderer Original, SpriteRenderer Closed)
    {
        private SpriteRenderer? actual;

        public void SetClosedAlpha(float alpha)
        {
            if (!Original.AsBoolFast()) return;

            if (!actual.AsBoolFast())
            {
                actual = UnityHelper.CreateObject<SpriteRenderer>("ActualShadowDoor", Closed.transform, new(0f, 0f, -0.0005f), LayerExpansion.GetShadowLayer());
                actual.flipX = Original.flipX;
                actual.flipY = Original.flipY;
            }

            Closed.color = new(1f, 1f, 1f, alpha);
            actual!.color = new(1f, 1f, 1f, 1f - alpha);
            SyncActual();
        }

        public void SyncActual()
        {
            if (!actual.AsBoolFast() || !Original.AsBoolFast()) return;
            actual!.enabled = Original.enabled;
            actual.sprite = Original.sprite;
        }
    }

    private readonly record struct Sight(LightSource Light, VVector2 Origin, float Range, bool IgnoreWalls)
    {
        public bool IsInRange(VVector2 point, float margin = 0f) => Origin.SquaredDistance(point) <= (Range + margin) * (Range + margin);
    }

    private class DoorMist(SpriteRenderer renderer, DividedSpriteLoader sprites, IReadOnlyList<ShadowDoor> doors, VVector2[] sightPoints)
    {
        private int lastFrame = -1;
        private float alpha = 1f;
        private readonly (VVector2 center, float radius) area = CalcArea(sightPoints);

        private static (VVector2 center, float radius) CalcArea(VVector2[] points)
        {
            if (points.Length == 0) return (VVector2.Zero, 0f);
            VVector2 center = new(points.Average(p => p.x), points.Average(p => p.y));
            return (center, points.Max(p => center.Distance(p)) + 0.01f);
        }

        public void Update(float time, Sight? sight)
        {
            if (!renderer.AsBoolFast()) return;

            int frame = (int)(time % sprites.Length);
            if (lastFrame != frame)
            {
                lastFrame = frame;
                renderer.sprite = sprites.GetSprite(frame);
            }

            //遠くのドアは距離だけで判定する
            float goal = sight is { } s && s.IsInRange(area.center, area.radius) && IsInSight(s, sightPoints) ? 0f : 1f;
            if (alpha != goal)
            {
                alpha += (goal - alpha).Delta(6f, 0.01f);
                renderer.color = new(1f, 1f, 1f, alpha);
                foreach (var door in doors) door.SetClosedAlpha(alpha);
            }
            else if (alpha < 1f)
            {
                foreach (var door in doors) door.SyncActual();
            }
        }
    }

    public static void SetUp(ShipStatus ship)
    {
        var sampler = UnityHelper.CreateObject<SpriteRenderer>("DoorSpriteSampler", null, UnityEngine.Vector3.zero);
        sampler.gameObject.AddComponent<Animator>();

        bool useMist = GeneralConfigurations.SilentDoorAppearanceOption.GetValue() == 1;
        List<DoorMist> mists = [];

        foreach (var door in ship.AllDoors)
        {
            var plain = door.TryCast<PlainDoor>();
            if (plain != null)
            {
                SeparateCollider(plain);
                var shadow = AddShadowCopy(plain.animator.GetComponent<SpriteRenderer>(), SampleLastFrame(sampler, plain.CloseDoorAnim));
                if (useMist) mists.Add(AddMist(door.transform, [shadow], CalcSightPoints(plain.myCollider, plain.shadowCollider)));
                continue;
            }

            var mushroomDoor = door.TryCast<MushroomWallDoor>();
            if (mushroomDoor != null)
            {
                List<ShadowDoor> shadows = [];
                foreach (var mushroom in mushroomDoor.mushrooms) shadows.Add(AddShadowCopy(mushroom.sprite, SampleLastFrame(sampler, mushroom.showClip)));
                if (useMist && shadows.Count > 0) mists.Add(AddMist(door.transform, shadows, CalcSightPoints(mushroomDoor.wallCollider, mushroomDoor.shadowColl)));
            }
        }

        GameObject.Destroy(sampler.gameObject);

        if (mists.Count > 0) ship.StartCoroutine(CoAnimateMists(mists).WrapToIl2Cpp());
    }

    //ドアごとに開始位置をずらす
    private static IEnumerator CoAnimateMists(List<DoorMist> mists)
    {
        bool onlyObstructed = GeneralConfigurations.SilentOnlyObstructedDoorOption;
        while (true)
        {
            float time = Time.time / MistFrameDuration;
            var localPlayer = AmongUsLLImpl.LocalPlayer;
            var light = localPlayer.AsBoolFast() ? localPlayer.lightSource : null;
            Sight? sight = light.AsBoolFast() ? new(light!, light!.transform.position, onlyObstructed ? ObstructionOnlyRange : light.ViewDistance * 0.9f, NebulaGameManager.Instance?.IgnoreWalls ?? false) : null;
            for (int i = 0; i < mists.Count; i++) mists[i].Update(time + i * 0.618034f * 8f, sight);
            yield return null;
        }
    }

    private static bool IsInSight(Sight sight, VVector2[] points)
    {
        var light = sight.Light;
        foreach (var point in points)
        {
            if (!sight.IsInRange(point)) continue;
            if (sight.IgnoreWalls || !Helpers.AnyCustomNonTriggersBetween(sight.Origin, point,
                collider => !LightSource.OneWayShadows.TryGetValue(collider.gameObject, out var oneWayShadows) || !oneWayShadows.IsIgnored(light),
                Constants.ShadowMask)) return true;
        }
        return false;
    }

    //ドアとその影をわずかに広げた範囲の、通り抜ける向きの両面に点を並べる
    private static VVector2[] CalcSightPoints(BoxCollider2D door, Collider2D? shadow)
    {
        if (!door.AsBoolFast()) return [];

        var transform = door.transform;
        VVector2 offset = door.offset;
        VVector2 size = door.size;
        VVector2 a = transform.TransformPoint(new(offset.x - size.x * 0.5f, offset.y - size.y * 0.5f, 0f));
        VVector2 b = transform.TransformPoint(new(offset.x + size.x * 0.5f, offset.y + size.y * 0.5f, 0f));

        VVector2 center = new((a.x + b.x) * 0.5f, (a.y + b.y) * 0.5f);
        float halfWidth = Math.Abs(a.x - b.x) * 0.5f;
        float halfHeight = Math.Abs(a.y - b.y) * 0.5f;
        bool isVertical = halfHeight > halfWidth;

        float min = isVertical ? center.x - halfWidth : center.y - halfHeight;
        float max = isVertical ? center.x + halfWidth : center.y + halfHeight;
        var edge = shadow.AsBoolFast() ? shadow!.TryCast<EdgeCollider2D>() : null;
        if (edge != null)
        {
            var edgeOffset = edge.offset;
            foreach (var p in edge.points)
            {
                var world = edge.transform.TransformPoint(new(p.x + edgeOffset.x, p.y + edgeOffset.y, 0f));
                float v = isVertical ? world.x : world.y;
                min = Math.Min(min, v);
                max = Math.Max(max, v);
            }
        }
        min -= SightMargin;
        max += SightMargin;

        return sightRates.SelectMany(rate => isVertical ?
            new VVector2[] { new(min, center.y + halfHeight * rate), new(max, center.y + halfHeight * rate) } :
            [new(center.x + halfWidth * rate, min), new(center.x + halfWidth * rate, max)]).ToArray();
    }

    //絵のレイヤーを変えても衝突が変わらないように、当たり判定を子に分ける。元の判定はドアの使用に必要。
    private static void SeparateCollider(PlainDoor door)
    {
        var original = door.myCollider;
        if (!original.AsBoolFast() || original.gameObject != door.gameObject) return;

        var collider = UnityHelper.CreateObject<BoxCollider2D>("DoorCollider", door.transform, UnityEngine.Vector3.zero, door.gameObject.layer);
        collider.offset = original.offset;
        collider.size = original.size;
        collider.isTrigger = original.isTrigger;

        original.isTrigger = true;
        door.myCollider = collider;
    }

    private static Sprite SampleLastFrame(SpriteRenderer sampler, AnimationClip clip)
    {
        clip.SampleAnimation(sampler.gameObject, clip.length - 0.5f / clip.frameRate);
        return sampler.sprite;
    }

    private static ShadowDoor AddShadowCopy(SpriteRenderer original, Sprite closedSprite)
    {
        var shadow = UnityHelper.CreateObject<SpriteRenderer>("ShadowDoor", original.transform, UnityEngine.Vector3.zero, LayerExpansion.GetShadowLayer());
        shadow.sprite = closedSprite;
        shadow.flipX = original.flipX;
        shadow.flipY = original.flipY;

        original.gameObject.layer = LayerExpansion.GetDefaultLayer();
        return new(original, shadow);
    }

    private static DoorMist AddMist(Transform door, IReadOnlyList<ShadowDoor> shadows, VVector2[] sightPoints)
    {
        float minX = float.MaxValue, minY = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        foreach (var shadow in shadows)
        {
            var bounds = shadow.Closed.bounds;
            var min = bounds.min;
            var max = bounds.max;
            minX = Math.Min(minX, min.x);
            minY = Math.Min(minY, min.y);
            minZ = Math.Min(minZ, min.z);
            maxX = Math.Max(maxX, max.x);
            maxY = Math.Max(maxY, max.y);
        }

        float width = maxX - minX;
        float height = maxY - minY;
        bool isVertical = height > width;
        float margin = isVertical ? 0.6f : 0.8f;

        var sprites = isVertical ? verticalMist : horizontalMist;
        var spriteSize = sprites.GetSprite(0).bounds.size;
        var doorScale = door.lossyScale;

        var renderer = UnityHelper.CreateObject<SpriteRenderer>("DoorMist", door, UnityEngine.Vector3.zero, LayerExpansion.GetShadowLayer());
        renderer.transform.position = new((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, minZ - 0.02f);
        renderer.transform.localScale = new((width + margin) / spriteSize.x / doorScale.x, (height + margin) / spriteSize.y / doorScale.y, 1f);
        return new(renderer, sprites, shadows, sightPoints);
    }
}
