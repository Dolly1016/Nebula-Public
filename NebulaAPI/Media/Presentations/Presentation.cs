using System;
using System.Collections.Generic;

namespace Virial.Media.Presentations;

/// <summary>
/// PresentationViewで再生する図示やアニメーションの定義です。
/// 座標はキャンバスの中心を原点とします。後から追加した要素ほど手前に表示されます。
/// </summary>
public interface Presentation
{
    Virial.Compat.Vector2 CanvasSize { get; }

    /// <summary>
    /// 再生時間の下限です。最後のアニメーションがこれより後に終わる場合は、そこまで再生します。
    /// </summary>
    float Duration { get; set; }
    bool Loop { get; set; }

    /// <summary>
    /// ループする際、最後の状態のまま待機する時間です。
    /// </summary>
    float LoopInterval { get; set; }

    internal IReadOnlyList<PresentationElement> Elements { get; }

    /// <summary>
    /// 要素を追加します。
    /// </summary>
    /// <returns>追加した要素</returns>
    T Add<T>(T element) where T : PresentationElement;
}
