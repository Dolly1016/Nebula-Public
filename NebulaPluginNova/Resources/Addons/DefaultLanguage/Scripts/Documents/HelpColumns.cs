using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Virial;
using Virial.Attributes;
using Virial.Compat;
using Virial.Helpers;
using Virial.Media;
using Virial.Runtime;
using Virial.Text;

namespace DefaultLanguage.Documents;

internal record ColumnBlock(Func<GUIWidget> Widget, string? SearchText = null);

internal class HelpColumnDocument : IDocument
{
    private readonly string titleKey;
    private readonly Func<IEnumerable<ColumnBlock>> contentBuilder;

    public HelpColumnDocument(string titleKey, Func<IEnumerable<ColumnBlock>> contentBuilder)
    {
        this.titleKey = titleKey;
        this.contentBuilder = contentBuilder;
    }

    private string GetPieceId(int index) => titleKey + "." + index;

    public GUIWidget? Build(Artifact<GUIScreen>? target) => NebulaAPI.GUI.VerticalHolder(GUIAlignment.Left, [
        NebulaAPI.GUI.RawText(GUIAlignment.Left, NebulaAPI.GUI.GetAttribute(AttributeAsset.DocumentTitle), NebulaAPI.Language.Translate(titleKey)),
        NebulaAPI.GUI.VerticalMargin(0.15f),
        ..contentBuilder.Invoke().Select((block, index) => block.SearchText != null ? block.Widget.Invoke().MarkCenterIf(GetPieceId(index)) : block.Widget.Invoke())
        ]);

    public IEnumerable<DocumentPiece> Pieces => contentBuilder.Invoke()
        .Select((block, index) => (block, index))
        .Where(entry => entry.block.SearchText != null)
        .Select(entry => new DocumentPiece(GetPieceId(entry.index), [entry.block.SearchText!], entry.block.Widget, this));

    public Image? Illustlation => null;
}

[NebulaPreprocess(PreprocessPhase.PostFixStructure)]
internal static class HelpColumns
{
    static private readonly Regex RoleTag = new(@"%ROLE:([A-Za-z0-9_]+)%");
    static private readonly Regex EndTag = new(@"%END:([A-Za-z0-9_.-]+)%");
    static private readonly Regex RichTextTag = new(@"<[^>]*>");

    static internal string ToSearchText(string rawText)
    {
        rawText = RoleTag.Replace(rawText, m => NebulaAPI.Assignables.AllAssignables.FirstOrDefault(a => string.Equals(a.InternalName, m.Groups[1].Value, StringComparison.OrdinalIgnoreCase))?.DisplayName ?? m.Value);
        rawText = EndTag.Replace(rawText, m => NebulaAPI.KnowledgeBase.GameEnds.FirstOrDefault(e => string.Equals(e.ImmutableId, m.Groups[1].Value, StringComparison.OrdinalIgnoreCase))?.DisplayText.GetString().Replace("%EXTRA%", "") ?? m.Value);
        return RichTextTag.Replace(rawText, " ");
    }

    static private ColumnBlock Block(Func<GUIWidget> widget) => new(widget);
    static private ColumnBlock SearchableBlock(Func<GUIWidget> widget, string rawText) => new(widget, ToSearchText(rawText));

    static private GUIWidget LinkedParagraph(string text) => NebulaAPI.GUI.LinkedText(GUIAlignment.Left, NebulaAPI.GUI.GetAttribute(AttributeAsset.DocumentStandard), text);
    static private ColumnBlock Paragraph(string key)
    {
        string text = NebulaAPI.Language.Translate(key);
        return SearchableBlock(() => LinkedParagraph(text), text);
    }
    static private ColumnBlock Subtitle(string key)
    {
        string text = NebulaAPI.Language.Translate(key);
        return SearchableBlock(() => NebulaAPI.GUI.RawText(GUIAlignment.Left, NebulaAPI.GUI.GetAttribute(AttributeAsset.DocumentSubtitle2), text), text);
    }
    static private ColumnBlock Margin(float margin = 0.15f) => Block(() => NebulaAPI.GUI.VerticalMargin(margin));
    static private ColumnBlock GroupLabel(string key, Color color) => Block(() => NebulaAPI.GUI.RawText(GUIAlignment.Left, NebulaAPI.GUI.GetAttribute(AttributeAsset.DocumentBold), NebulaAPI.Language.Translate(key).Color(color)));
    static private ColumnBlock Frame(string text, Color frameColor) => SearchableBlock(() => NebulaAPI.GUI.BorderFrame(GUIAlignment.Left, NebulaAPI.GUI.VerticalHolder(GUIAlignment.Left, [LinkedParagraph(text)], 6.2f), frameColor), text);
    static private ColumnBlock Row(float firstWidth, string first, string second) => SearchableBlock(() => NebulaAPI.GUI.HorizontalHolder(GUIAlignment.Left, [
        NebulaAPI.GUI.VerticalHolder(GUIAlignment.Left, [NebulaAPI.GUI.RawText(GUIAlignment.Left, NebulaAPI.GUI.GetAttribute(AttributeAsset.DocumentBold), first)], firstWidth),
        LinkedParagraph(second)
        ]), first + " " + second);

    static private IEnumerable<ColumnBlock> WinPriorityContents()
    {
        yield return Paragraph("help.column.winPriority.intro");
        yield return Margin();
        yield return Subtitle("help.column.winPriority.list");
        yield return Paragraph("help.column.winPriority.list.detail");
        yield return Margin(0.08f);
        string separator = NebulaAPI.Language.Translate("help.column.separator");
        var groups = NebulaAPI.KnowledgeBase.GameEnds.Where(e => e.AllowWin && e.Priority < 128).GroupBy(e => e.Priority).OrderByDescending(g => g.Key).ToArray();
        for (int i = 0; i < groups.Length; i++)
        {
            if (i == 0) yield return GroupLabel("help.column.winPriority.highest", new(0.55f, 0.9f, 0.55f));
            float t = groups.Length > 1 ? (float)i / (groups.Length - 1) : 0f;
            Color frameColor = new(0.85f + 0.15f * t, 1f - 0.15f * t, 0.85f);
            yield return Frame(string.Join(separator, groups[i].Select(e => "%END:" + e.ImmutableId + "%")), frameColor);
            if (i == groups.Length - 1 && i > 0) yield return GroupLabel("help.column.winPriority.lowest", new(0.95f, 0.55f, 0.55f));
            yield return Margin(0.06f);
        }
        yield return Margin();
        yield return Subtitle("help.column.winPriority.takeover");
        yield return Paragraph("help.column.winPriority.takeover.detail");
        yield return Margin();
        yield return Subtitle("help.column.winPriority.extraExile");
        yield return Paragraph("help.column.winPriority.extraExile.detail");
    }

    static private IEnumerable<ColumnBlock> WinJudgeOrderContents()
    {
        yield return Paragraph("help.column.winJudgeOrder.intro");
        for (int i = 1; i <= 5; i++)
        {
            yield return Margin();
            yield return Subtitle($"help.column.winJudgeOrder.step{i}");
            yield return Paragraph($"help.column.winJudgeOrder.step{i}.detail");
            if (i == 4)
            {
                string separator = NebulaAPI.Language.Translate("help.column.separator");
                var phases = NebulaAPI.KnowledgeBase.ExtraWinPhases.GroupBy(e => e.Phase).OrderBy(g => g.Key).ToArray();
                yield return Margin(0.08f);
                for (int p = 0; p < phases.Length; p++)
                {
                    string phaseLabel = NebulaAPI.Language.Translate("help.column.winJudgeOrder.extraPhase").Replace("%NUM%", (p + 1).ToString());
                    yield return Block(() => NebulaAPI.GUI.RawText(GUIAlignment.Left, NebulaAPI.GUI.GetAttribute(AttributeAsset.DocumentBold), phaseLabel));
                    yield return Frame(string.Join(separator, phases[p].Select(e => "%ROLE:" + e.Assignable.InternalName + "%")), new(0.85f, 0.85f, 0.85f));
                    yield return Margin(0.06f);
                }
            }
        }
    }

    static private IEnumerable<ColumnBlock> DeathCauseContents()
    {
        yield return Paragraph("help.column.deathCause.intro");
        yield return Margin();
        foreach (var cause in NebulaAPI.KnowledgeBase.DeathCauses)
            yield return Row(1.4f, NebulaAPI.Language.Translate(cause.Tag.TranslationKey), NebulaAPI.Language.Translate("help.column.colon") + (cause.Detail?.GetString() ?? ""));
    }

    static private void Register(string id, Func<IEnumerable<ColumnBlock>> contentBuilder)
    {
        string titleKey = "help.column." + id + ".title";
        NebulaAPI.KnowledgeBase.RegisterHelpColumn(id, NebulaAPI.GUI.LocalizedTextComponent(titleKey), new HelpColumnDocument(titleKey, contentBuilder));
    }

    static IEnumerator Preprocess(NebulaPreprocessor preprocessor)
    {
        Register("winPriority", WinPriorityContents);
        Register("winJudgeOrder", WinJudgeOrderContents);
        Register("deathCause", DeathCauseContents);
        NebulaAPI.KnowledgeBase.RegisterHelpColumn("mapObject", NebulaAPI.GUI.LocalizedTextComponent("help.column.mapObject.title"), new MapObjectColumnDocument());
        yield break;
    }
}
