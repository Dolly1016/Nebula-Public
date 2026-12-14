using System;
using System.Collections.Generic;
using UnityEngine;

namespace Virial.Compat;

/// <summary>
/// UnityEngine.GameObjectとUnityEngine.Transformのラッパーです。
/// </summary>
public class ModGameObject
{
    private UnityEngine.GameObject? gameObject;
    private readonly UnityEngine.Transform transform;

    public ModGameObject(UnityEngine.GameObject gameObject, bool keep = true)
    {
        this.gameObject = gameObject;
        this.transform = gameObject.transform;
    }

    public ModGameObject(UnityEngine.Component component, bool keep = true)
    {
        this.transform = component.transform;
    }

    public ModGameObject(UnityEngine.Transform transform)
    {
        this.transform = transform;
    }

    /// <summary>
    /// このGameObjectがシーン上に存在する場合、trueを返します。
    /// </summary>
    public bool Exists => transform;

    public bool ActiveSelf => GetUnityObject().activeSelf;

    public bool ActiveInHierarchy => GetUnityObject().activeInHierarchy;

    public void SetActive(bool value) => GetUnityObject().SetActive(value);

    internal T GetComponent<T>() where T : UnityEngine.Component => GetUnityObject().GetComponent<T>();
    internal T AddComponent<T>() where T : UnityEngine.Component => GetUnityObject().AddComponent<T>();
    internal bool TryGetComponent<T>(out T component) where T : UnityEngine.Component => GetUnityObject().TryGetComponent<T>(out component);
    internal bool HasComponent(Il2CppSystem.Type componentType) => GetUnityObject().GetComponent(componentType);
    internal bool HasComponent<T>() where T : UnityEngine.Component => GetUnityObject().GetComponent<T>();

    public Virial.Compat.Vector3 Position
    {
        get => transform.position;
        set => transform.position = value;
    }

    internal UnityEngine.Vector3 UnityPosition
    {
        get => transform.position;
        set => transform.position = value;
    }

    public Virial.Compat.Vector3 LocalPosition
    {
        get => transform.localPosition;
        set => transform.localPosition = value;
    }

    internal UnityEngine.Vector3 UnityLocalPosition
    {
        get => transform.localPosition;
        set => transform.localPosition = value;
    }

    public Virial.Compat.Vector3 LocalScale
    {
        get => transform.localScale;
        set => transform.localScale = value;
    }

    internal UnityEngine.Vector3 UnityLocalScale
    {
        get => transform.localScale;
        set => transform.localScale = value;
    }

    public Virial.Compat.Vector3 LossyScale => transform.lossyScale;
    internal UnityEngine.Vector3 UnityLossyScale => transform.lossyScale;

    public Virial.Compat.Vector3 LocalEulerAngles
    {
        get => transform.localEulerAngles;
        set => transform.localEulerAngles = value;
    }

    internal UnityEngine.Vector3 UnityLocalEulerAngle
    {
        get => transform.localEulerAngles;
        set => transform.localEulerAngles = value;
    }

    public ModGameObject? GetParent(bool keep = true)
    {
        var parent = transform.parent;
        if (!parent) return null;
        return new ModGameObject(parent);
    }

    public int ChildCount => transform.childCount;

    public ModGameObject GetChild(int index, bool keep = true) => new ModGameObject(transform.GetChild(index));

    public IEnumerable<ModGameObject> DirectChildren
    {
        get
        {
            int count = ChildCount;
            for (int i = 0; i < count; i++) yield return GetChild(i);
        }
    }

    public IEnumerable<ModGameObject> SelfAndDirectChildren
    {
        get
        {
            yield return this;
            foreach (var child in DirectChildren) yield return child;
        }
    }

    public IEnumerable<ModGameObject> AllChildren
    {
        get
        {
            foreach (var child in DirectChildren)
            {
                yield return child;
                foreach (var grandChild in child.AllChildren) yield return grandChild;
            }
        }
    }

    public IEnumerable<ModGameObject> SelfAndAllChildren
    {
        get
        {
            yield return this;
            foreach (var child in AllChildren) yield return child;
        }
    }

    public void SetLocalZ(float localZ)
    {
        var localPos = transform.localPosition;
        localPos.z = localZ;
        transform.localPosition = localPos;
    }

    public Virial.Compat.Vector3 TransformPoint(Virial.Compat.Vector3 point) => transform.TransformPoint(point);

    internal UnityEngine.Transform GetUnityTransform() => transform;

    internal UnityEngine.GameObject GetUnityObject() => gameObject ??= transform.gameObject;
}
