namespace Nebula.Utilities;

[NebulaRPCHolder]
public static class ManagedEffects
{
    //actionはt=0,1の両方の場合で必ず実行されます。
    static public IEnumerator Lerp(float duration, Action<float> action)
    {
        float t = 0f;
        while(t < duration)
        {
            action.Invoke(t / duration);
            t += Time.deltaTime;
            yield return null;
        }
        action.Invoke(1f);
    }

    static public void Do(this IEnumerator coroutine)
    {
        while (coroutine.MoveNext()) { }
    }

    static public IEnumerator Sequence(params IEnumerator[] enumerator)
    {
        foreach(var e in enumerator) yield return e;
    }

    static public IEnumerator ToCoroutine(this Action action)
    {
        action.Invoke();
        yield break;
    }

    static public IEnumerator Action(Action action)
    {
        action.Invoke();
        yield break;
    }
    static public IEnumerator DelayedAction(Action action)
    {
        yield return null;
        action.Invoke();
        yield break;
    }

    static public IEnumerator Wait(float second)
    {
        var t = Time.time;
        while (Time.time - t < second) yield return null;
        yield break;
    }

    static public IEnumerator Wait(Func<bool> waitWhile, Action then)
    {
        while (waitWhile()) yield return null;
        then.Invoke();
        yield break;
    }

    static public IEnumerator WaitAsCoroutine(this Task task)
    {
        while (!task.IsCompleted) yield return null;
        yield break;
    }

    static public IEnumerator WaitAsCoroutine<T>(this Task<T> task)
    {
        while (!task.IsCompleted) yield return null;
        yield break;
    }

    static public IEnumerator BeamSequence(int width, params IEnumerator[] coroutines)
    {
        IEnumerator[] current = new IEnumerator[width];
        int next = 0;
        while (true)
        {
            bool hasCoroutine = next < coroutines.Length;
            for (int i = 0; i < width; i++)
            {
                if (current[i] != null) {
                    if( !current[i].MoveNext()) current[i] = null!;
                    else hasCoroutine = true;
                }
                if (current[i] == null && next < coroutines.Length) current[i] = current[i] = coroutines[next++];
            }
            if (!hasCoroutine) break;
            yield return null;
        }
    }

    static public IEnumerator ConditionalBeamSequence(int width, params Tuple<IEnumerator, Func<bool>>[] coroutines)
    {
        Tuple<IEnumerator, int>?[] current = new Tuple<IEnumerator, int>[width];
        bool[] pickedList = new bool[coroutines.Length];
        int picked = 0;
        int done = 0;
        int lastIndex = 0;

        Tuple<IEnumerator, int>? GetNextEnumerator()
        {
            if (picked == coroutines.Length) return null;
            for(int i = 0;i < coroutines.Length; i++)
            {
                int index = (lastIndex + i) % coroutines.Length;
                if (pickedList[index]) continue;
                if (coroutines[index].Item2.Invoke())
                {
                    lastIndex = index;
                    pickedList[index] = true;
                    picked++;
                    return new(coroutines[index].Item1, index);
                }
            }
            for (int i = 0; i < coroutines.Length; i++)
            {
                if (!pickedList[i])
                {
                    pickedList[i] = true;
                    picked++;
                    return new(coroutines[i].Item1, i);
                }
            }
            return null;
        }            

        while (true)
        {
            for (int i = 0; i < width; i++)
            {
                if (current[i] != null)
                {
                    var tuple = current[i]!;
                    if (!tuple.Item1.MoveNext())
                    {
                        done++;
                        current[i] = null!;
                    }
                }
                if (current[i] == null) current[i] = GetNextEnumerator();
            }
            if (done == coroutines.Length) break;
            yield return null;
        }
    }

    static public IEnumerator Smooth(this Transform transform, Vector3 goalLocalPosition, float duration)
    {
        float p = 0f;
        var origin = transform.localPosition;
        while(p < 1f)
        {
            p += Time.deltaTime / duration;

            float pp = (1f - p) * (1f - p);
            pp *= pp * pp;
            transform.localPosition = origin * pp + goalLocalPosition * (1f - pp);
            yield return null;
        }

        transform.localPosition = goalLocalPosition;
    }

    private static IEnumerator CoPlayEffect(int layer, string name, Image sprite, Transform? parent, Vector3 pos, Vector3 velocity, float angVel, float scale, Color color, float maxTime, float fadeInTime, float fadeOutTime)
    {
        var obj = new GameObject(name);
        if (parent != null) obj.transform.SetParent(parent);
        obj.transform.localPosition = pos;
        obj.transform.localScale = new Vector3(scale, scale, 1f);
        obj.transform.localEulerAngles = new Vector3(0, 0, System.Random.Shared.NextSingle() * 360f);
        obj.layer = layer;
        var renderer = obj.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite.GetSprite();

        float p = 0f;
        while (p < maxTime)
        {
            obj.transform.localPosition += velocity * Time.deltaTime;
            obj.transform.eulerAngles += new Vector3(0, 0, angVel * Time.deltaTime);

            float c = 1f;
            if (fadeInTime > 0f && p < fadeInTime) c = Math.Clamp(p / fadeInTime, 0f, 1f);
            else if (fadeOutTime > 0f) c = Math.Clamp((maxTime - p) / fadeOutTime, 0f, 1f);

            renderer.color = color.AlphaMultiplied(c);
            p += Time.deltaTime;
            yield return null;
        }
        GameObject.Destroy(obj);
    }

    private static Image smokeSprite = SpriteLoader.FromResource("Nebula.Resources.Smoke.png", 100f);
    public static IEnumerator CoSmokeEffect(int layer, Transform? parent, Vector3 pos, Vector3 velocity, float angVel, float scale)
    {
        return CoPlayEffect(layer, "Smoke", smokeSprite, parent, pos, velocity, angVel, scale, Color.white, 0.4f, 0f, 0.35f);
    }

    public static IEnumerator CoFireEffect(CosmeticsLayer cosmetics, float duration, FungleExileController? exile = null)
    {
        const float FireScaleY = 1.4f;
        float firePosY = 1.75f * FireScaleY - 0.0357f;

        exile ??= VanillaAsset.MapAsset[5].ExileCutscenePrefab.CastFast<FungleExileController>();
        var fire = GameObject.Instantiate(exile.fire, cosmetics.transform.parent);
        int layer = LayerExpansion.GetObjectsLayer();
        foreach (var t in fire.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        fire.AddComponent<Nebula.Behavior.SortingGroupOrderFixer>().Initialize(fire.GetComponent<Renderer>(), 1500);
        fire.SetActive(true);

        var cosmeticsTransform = cosmetics.transform;
        var cosmeticsPos = cosmeticsTransform.localPosition;
        var cosmeticsRot = cosmeticsTransform.localRotation;
        var cosmeticsScale = cosmeticsTransform.localScale;

        float p = 0f;
        bool lastFlipX = false;
        while (p < duration && fire.AsBoolFast() && cosmetics.AsBoolFast())
        {
            bool flipX = cosmetics.FlipX;
            if (!(p > 0f) || flipX != lastFlipX)
            {
                fire.transform.localPosition = cosmeticsPos + cosmeticsRot * Vector3.Scale(cosmeticsScale, new(flipX ? -0.1429f : 0.1429f, firePosY, -0.1f));
                fire.transform.localScale = Vector3.Scale(cosmeticsScale, new(flipX ? 1f : -1f, FireScaleY, 1f));
                lastFlipX = flipX;
            }
            p += Time.deltaTime;
            yield return null;
        }

        if (fire.AsBoolFast()) GameObject.Destroy(fire);
    }

    public static IEnumerator CoDisappearEffect(int layer, Transform? parent, VVector3 pos, float scale = 1f)
    {
        var obj = new GameObject("DisappearEffect");
        if (parent != null) obj.transform.SetParent(parent);
        obj.transform.localPosition = pos;
        obj.transform.localScale = new Vector3(scale, scale, 1f);

        List<IEnumerator> coroutines = [];
        
        //円を描くように7つの煙を配置
        for (int i = 0; i < 7; i++)
        {
            coroutines.Add(CoSmokeEffect(layer, obj.transform, new Vector3(0.4f, 0f).RotateZ(360f / 7f * (float)i),
                new Vector3(System.Random.Shared.NextSingle() * 0.4f + 0.1f, System.Random.Shared.NextSingle() * -0.1f).RotateZ(System.Random.Shared.NextSingle() * 360f),
                System.Random.Shared.NextSingle() * 40, 0.35f + System.Random.Shared.NextSingle() * 0.1f));
        }
        //ランダムに配置
        for (int i = 0; i < 4; i++)
        {
            coroutines.Add(CoSmokeEffect(layer, obj.transform,
                 new Vector3(System.Random.Shared.NextSingle() * 0.3f, 0f).RotateZ(System.Random.Shared.NextSingle() * 360f),
                new Vector3(System.Random.Shared.NextSingle() * 0.4f + 0.1f, System.Random.Shared.NextSingle() * -0.1f).RotateZ(System.Random.Shared.NextSingle() * 360f),
                System.Random.Shared.NextSingle() * 40, 0.35f + System.Random.Shared.NextSingle() * 0.1f));
        }

        yield return Effects.All(coroutines.Select(r => r.WrapToIl2Cpp()).ToArray());
        GameObject.Destroy(obj);
    }

    public static IEnumerator CoPlayAnimEffect(int layer, string name, IDividedSpriteLoader sprite, Transform? parent, Vector3 pos, float scale, Color color, float spf, bool flip = false)
    {
        var obj = new GameObject(name);
        if (parent != null) obj.transform.SetParent(parent);
        obj.transform.localPosition = pos;
        obj.transform.localScale = new Vector3(scale * (flip ? -1f : 1f), scale, 1f);
        obj.transform.localEulerAngles = new Vector3(0, 0, System.Random.Shared.NextSingle() * 360f);
        obj.layer = layer;
        var renderer = obj.AddComponent<SpriteRenderer>();

        int i = 0;
        while (i < sprite.Length)
        {
            renderer.sprite = sprite.GetSprite(i++);
            yield return Effects.Wait(spf);
        }

        GameObject.Destroy(obj);
    }

    static public IEnumerator CoShakeTubelike(Transform transform, float currentScale, float goalScale)
    {
        float p = 0f;
        while (p < 1f)
        {
            p += Time.deltaTime / 1.15f;
            transform.localEulerAngles = new(0f, 0f, 24f * Mathn.Sin(p * 29.2f) * (1f - p));
            transform.localScale = Vector3.one * (1f + (1f - (p * p)) * 0.4f) * Mathn.Lerp(currentScale, goalScale, p);
            yield return null;
        }
        transform.localEulerAngles = new(0f, 0f, 0f);
        transform.localScale = Vector3.one * goalScale;
    
    }
    static public void StartOnScene(this IEnumerator coroutine) => NebulaManager.Instance.StartCoroutine(coroutine.WrapToIl2Cpp());
    static public void StartOnProcess(this IEnumerator coroutine) => ModSingleton<ResidentBehaviour>.Instance.StartCoroutine(coroutine.WrapToIl2Cpp());
    static public void StartOn(this IEnumerator coroutine, MonoBehaviour behaviour) => behaviour.StartCoroutine(coroutine.WrapToIl2Cpp());
    static public void StartOnScene(this Il2CppSystem.Collections.IEnumerator coroutine) => NebulaManager.Instance.StartCoroutine(coroutine);
    static public void StartOnProcess(this Il2CppSystem.Collections.IEnumerator coroutine) => ModSingleton<ResidentBehaviour>.Instance.StartCoroutine(coroutine);
    static public void StartOn(this Il2CppSystem.Collections.IEnumerator coroutine, MonoBehaviour behaviour) => behaviour.StartCoroutine(coroutine);

    static public RemoteProcess<(VVector3 pos, int layer)> RpcDisappearEffect = new("DisappearEffect", (message, _) => NebulaManager.Instance.StartCoroutine(ManagedEffects.CoDisappearEffect(message.layer, null, message.pos, 1f).WrapToIl2Cpp()));
    static public RemoteProcess<GamePlayer> RpcPlayerDisappearEffect = new("PlayerDisappearEffect", (player, _) => NebulaManager.Instance.StartCoroutine(ManagedEffects.CoDisappearEffect(LayerExpansion.GetPlayersLayer(), null, player.Position.AsVector3(-1f), 1f).WrapToIl2Cpp()));
}
