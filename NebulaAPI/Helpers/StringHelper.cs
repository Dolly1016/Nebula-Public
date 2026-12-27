using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;
using Virial.Utilities;

namespace Virial.Helpers;

static public class StringHelper
{
    static private readonly Regex ColorTag = new(@"</?color(=[^<>]*)?>|<#[0-9a-f]+>", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string DecimalToString(this float num, string digit)
    {
        string text = num.ToString("F" + digit).TrimEnd('0');
        if (text.EndsWith('.')) return text.Substring(0, text.Length - 1);
        return text;
    }

    public static string Color(this string text, Virial.Color color)
    {
        int r = Mathn.RoundToInt(color.R * 255f);
        int g = Mathn.RoundToInt(color.G * 255f);
        int b = Mathn.RoundToInt(color.B * 255f);
        int a = Mathn.RoundToInt(color.A * 255f);

        return $"<color=#{r:X2}{g:X2}{b:X2}{a:X2}>{text}</color>";
    }

    /// <summary>
    /// 文字色のタグを取り除きます。文字の大きさやアイコンなど、ほかのタグは残ります。
    /// </summary>
    /// <param name="text"></param>
    /// <returns></returns>
    public static string Uncolor(this string text) => ColorTag.Replace(text, "");
}
