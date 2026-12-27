using System;
using Virial.Text;

namespace Virial.Media.Presentations;

/// <summary>
/// プレゼンテーションと、その要素を生成します。
/// 生成した要素は、Presentation.Addで追加すると表示されます。
/// </summary>
public interface PresentationLibrary
{
    /// <summary>
    /// 空のプレゼンテーションを生成します。
    /// </summary>
    /// <param name="canvasSize">キャンバスの大きさ</param>
    /// <param name="duration">再生時間の下限</param>
    /// <param name="loop">繰り返し再生する場合はtrue</param>
    /// <param name="loopInterval">ループする際、最後の状態のまま待機する時間</param>
    Presentation Create(Virial.Compat.Vector2 canvasSize, float duration = 0f, bool loop = true, float loopInterval = 1f);

    ImageElement Image(Image image, Virial.Compat.Vector2 position, float height, bool flipX = false);
    RectangleElement Rectangle(Virial.Compat.Vector2 center, Virial.Compat.Vector2 size, Virial.Color? color = null);
    TextElement Text(string text, Virial.Compat.Vector2 position, float fontSize = 1.5f, Virial.Color? color = null, TextAttribute? attribute = null);

    /// <summary>
    /// 指定の幅で折り返す文字列を生成します。
    /// </summary>
    TextElement WrappedText(string text, Virial.Compat.Vector2 position, float width, float fontSize = 1.5f, Virial.Color? color = null, TextAttribute? attribute = null);
    TextElement Mark(MarkType type, Virial.Compat.Vector2 position, float fontSize = 4f, Virial.Color? color = null);
    CrewElement Crew(int colorId, Virial.Compat.Vector2 position, float size = 1f);
    ArrowElement Arrow(Virial.Compat.Vector2 from, Virial.Compat.Vector2 to, Virial.Color? color = null, float thickness = 0.05f);
}
