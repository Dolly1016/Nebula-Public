using System;
using System.Collections.Generic;
using System.Linq;
using Virial.Game;

namespace Virial.Assignable;

/// <summary>
/// 役職引数に埋め込める、モディファイアとその引数の一覧です。
/// </summary>
/// <remarks>
/// 配列上では、以降の長さに続けて、モディファイアのID、引数の長さ、引数をモディファイアごとに並べます。
/// </remarks>
public sealed class ModifierListArgument
{
    /// <summary>
    /// モディファイアとその引数です。
    /// </summary>
    public IReadOnlyList<(DefinedModifier Modifier, int[] Arguments)> Modifiers { get; }

    /// <summary>
    /// モディファイアの一覧から生成します。
    /// </summary>
    /// <param name="modifiers">モディファイアとその引数。</param>
    public ModifierListArgument(IEnumerable<(DefinedModifier modifier, int[] arguments)> modifiers)
    {
        Modifiers = modifiers.ToArray();
    }

    /// <summary>
    /// 役職とともに複製されるモディファイアを、プレイヤーから集めます。
    /// 引数の正確な値は、そのプレイヤー自身のクライアントでのみ得られる場合があります。
    /// </summary>
    /// <param name="player">複製元のプレイヤー。</param>
    /// <returns></returns>
    public static ModifierListArgument CopyFrom(Player player) => new(player.Modifiers
        .Where(m => m.Modifier.Inheritance.HasFlag(ModifierInheritance.CopyOnCopy))
        .Select(m => (m.Modifier, m.RoleArguments ?? [])));

    /// <summary>
    /// 引数の配列から一覧を読み取ります。
    /// </summary>
    /// <param name="arguments">一覧が埋め込まれた配列。</param>
    /// <param name="index">一覧の開始位置。</param>
    /// <param name="nextIndex">一覧の直後の位置。</param>
    /// <returns></returns>
    public static ModifierListArgument Parse(int[] arguments, int index, out int nextIndex)
    {
        List<(DefinedModifier, int[])> modifiers = [];
        if (index >= arguments.Length)
        {
            nextIndex = arguments.Length;
            return new(modifiers);
        }

        nextIndex = Math.Min(index + 1 + arguments[index], arguments.Length);
        int current = index + 1;
        while (current + 1 < nextIndex)
        {
            var modifier = NebulaAPI.Assignables.GetModifierById(arguments[current]);
            int begin = current + 2;
            int end = Math.Min(begin + arguments[current + 1], nextIndex);
            if (modifier != null) modifiers.Add((modifier, arguments[begin..end]));
            current = end;
        }
        return new(modifiers);
    }

    /// <summary>
    /// 役職引数に埋め込む配列に変換します。
    /// </summary>
    /// <returns></returns>
    public int[] ToArguments()
    {
        List<int> result = [0];
        foreach (var (modifier, arguments) in Modifiers)
        {
            result.Add(modifier.Id);
            result.Add(arguments.Length);
            result.AddRange(arguments);
        }
        result[0] = result.Count - 1;
        return result.ToArray();
    }

    /// <summary>
    /// 一覧のモディファイアをプレイヤーに付与します。既に持っているものは置き換えます。
    /// このAPIはRPCを送信します。
    /// </summary>
    /// <param name="player">付与するプレイヤー。</param>
    public void ApplyTo(Player player)
    {
        foreach (var modifier in Modifiers.Select(m => m.Modifier).Distinct())
        {
            if (player.Modifiers.Any(m => m.Modifier == modifier)) player.RemoveModifier(modifier);
        }
        foreach (var (modifier, arguments) in Modifiers) player.AddModifier(modifier, arguments);
    }
}
