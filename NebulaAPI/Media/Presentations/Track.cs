using System;
using System.Collections.Generic;

namespace Virial.Media.Presentations;

public enum Easing
{
    Linear,
    In,
    Out,
    InOut,
}

/// <summary>
/// プレゼンテーション内の時刻です。同期段階Stageに到達した時刻からOffset秒後を表します。
/// 段階0はプレゼンテーションの開始時刻です。
/// </summary>
public readonly record struct TimePoint(int Stage, float Offset)
{
    public static implicit operator TimePoint(float time) => new(0, time);
    public static TimePoint operator +(TimePoint point, float duration) => new(point.Stage, point.Offset + duration);
}

internal interface IPresentationTrack
{
    void Resolve(float[] stageTimes);
    float EndTime { get; }
}

/// <summary>
/// 時刻に対する値の変化を表すキーフレームの列です。
/// </summary>
public interface Track<T>
{
    T Initial { get; set; }

    /// <summary>
    /// 最後に追加したキーフレームの値です。キーフレームが無ければ初期値です。
    /// </summary>
    T LastValue { get; }

    void Add(TimePoint time, float duration, T value, Easing easing = Easing.Linear);
    T Evaluate(float time);
}
