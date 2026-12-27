using System;

namespace Virial.Media.Presentations;

public enum MarkType
{
    Cross,
    Exclamation,
    Question,
    Check,
}

public enum CrewPose
{
    Idle,
    Run,
    Ghost,
}

/// <summary>
/// プレゼンテーションで使用できる画像要素。
/// </summary>
public interface ImageElement : PresentationElement
{
    Track<Virial.Color> Color { get; }
}

/// <summary>
/// プレゼンテーションで使用できる矩形要素。
/// </summary>
public interface RectangleElement : PresentationElement
{
    Track<Virial.Color> Color { get; }
}

/// <summary>
/// プレゼンテーションで使用できる文字列要素。
/// </summary>
public interface TextElement : PresentationElement
{
    /// <summary>
    /// 表示する文字列。
    /// </summary>
    Track<string> Content { get; }
    Track<Virial.Color> Color { get; }

    /// <summary>
    /// 表示する文字列を書き換えます。
    /// </summary>
    TextElement SetText(string text);
}

/// <summary>
/// プレゼンテーションで使用できるクルーメイト要素。
/// </summary>
public interface CrewElement : PresentationElement
{
    Track<CrewPose> Pose { get; }
    Track<bool> FlipX { get; }

    /// <summary>
    /// キル演出の背景をクルーの後ろに表示する場合、true。
    /// </summary>
    Track<bool> KillBackground { get; }

    /// <summary>
    /// 進む方向を向いて、指定の位置まで走ります。
    /// </summary>
    CrewElement RunTo(Virial.Compat.Vector2 position, float duration);

    /// <summary>
    /// 幽霊になります。カーソルは進みません。
    /// </summary>
    /// <param name="withKillBackground">trueの場合、死亡の瞬間にキル演出の背景を表示。</param>
    CrewElement Die(bool withKillBackground = false);
}

/// <summary>
/// プレゼンテーションで使用できる矢印の要素。
/// </summary>
public interface ArrowElement : PresentationElement
{
    Track<Virial.Color> Color { get; }

    /// <summary>
    /// 矢印の伸び具合です。1で終点まで伸びた状態を表します。
    /// </summary>
    Track<float> Progress { get; }
    Track<float> Thickness { get; }
    Track<float> HeadLength { get; }
    Track<float> HeadWidth { get; }
    Track<float> CornerRadius { get; }

    /// <summary>
    /// 始点から伸び始めます。
    /// </summary>
    ArrowElement Grow(float duration, Easing easing = Easing.Out);

    /// <summary>
    /// 矢印の太さを変えます。頭の大きさと角の丸みも同じ比率で変わります。
    /// </summary>
    ArrowElement ResizeTo(float thickness, float duration, Easing easing = Easing.InOut);
}
