using System;
using System.Collections.Generic;
using System.Linq;
using Virial;
using Virial.Compat;
using Virial.Media;
using Virial.Text;

namespace DefaultLanguage.Documents;

internal class MapObjectColumnDocument : IDocument
{
    private int mapIndex = 0;
    private int objectIndex = 0;

    public GUIWidget? Build(Artifact<GUIScreen>? target)
    {
        var gui = NebulaAPI.GUI;
        var knowledge = NebulaAPI.KnowledgeBase;

        var maps = knowledge.MapIds.ToArray();
        if (mapIndex >= maps.Length) mapIndex = 0;
        byte mapId = maps[mapIndex];

        var objects = knowledge.MapObjects.ToArray();
        if (objectIndex >= objects.Length) objectIndex = 0;
        var selected = objects.Length > 0 ? objects[objectIndex] : null;

        var selectorAttr = new TextAttribute(gui.GetAttribute(AttributeAsset.DocumentBold)) { Alignment = Virial.Text.TextAlignment.Center, Size = new(1.2f, 0.22f), IsFlexible = false };
        GUIWidget Selector(string text, Action<int> shift) => gui.HorizontalHolder(GUIAlignment.Center, [
            gui.RawButton(GUIAlignment.Center, gui.GetAttribute(AttributeAsset.SmallArrowButtonMasked), "<<", _ => shift(-1)),
            gui.RawText(GUIAlignment.Center, selectorAttr, text),
            gui.RawButton(GUIAlignment.Center, gui.GetAttribute(AttributeAsset.SmallArrowButtonMasked), ">>", _ => shift(1)),
            ]);

        void Refresh() => target?.Do(screen => screen.SetWidget(Build(target), out _));

        List<GUIWidget> widgets = [
            gui.RawText(GUIAlignment.Left, gui.GetAttribute(AttributeAsset.DocumentTitle), NebulaAPI.Language.Translate("help.column.mapObject.title")),
            gui.LinkedText(GUIAlignment.Left, gui.GetAttribute(AttributeAsset.DocumentStandard), NebulaAPI.Language.Translate("help.column.mapObject.intro")),
            gui.HorizontalMargin(6.8f),
            gui.HorizontalHolder(GUIAlignment.Center, [
                Selector(knowledge.GetMapName(mapId), d => { mapIndex = (mapIndex + maps.Length + d) % maps.Length; Refresh(); }),
                gui.HorizontalMargin(0.3f),
                Selector(selected?.Name.GetString() ?? "", d => { if (objects.Length > 0) objectIndex = (objectIndex + objects.Length + d) % objects.Length; Refresh(); }),
                ]),
            gui.VerticalMargin(0.1f),
            ];

        if (selected != null)
        {
            var points = knowledge.GetMapObjectPoints(mapId, selected.Type).ToArray();
            if (points.Length == 0) widgets.Add(gui.RawText(GUIAlignment.Center, gui.GetAttribute(AttributeAsset.DocumentStandard), NebulaAPI.Language.Translate("help.column.mapObject.none")));
            widgets.Add(gui.HorizontalHolder(GUIAlignment.Center, [
                gui.VerticalMargin(3.5f),
                gui.MapImage(GUIAlignment.Center, mapId, 4.6f, points.Select(p => (gui.Image(GUIAlignment.Center, selected.Image, new FuzzySize(0.3f, 0.3f)), p))),
                ]));
        }

        return gui.VerticalHolder(GUIAlignment.Left, widgets);
    }

    public IEnumerable<DocumentPiece> Pieces
    {
        get
        {
            var gui = NebulaAPI.GUI;
            string intro = NebulaAPI.Language.Translate("help.column.mapObject.intro");
            yield return new("help.column.mapObject.intro", [HelpColumns.ToSearchText(intro)], () => gui.LinkedText(GUIAlignment.Left, gui.GetAttribute(AttributeAsset.DocumentStandard), intro), this);
            foreach (var obj in NebulaAPI.KnowledgeBase.MapObjects)
            {
                string name = obj.Name.GetString();
                yield return new("help.column.mapObject." + obj.Id, [name], () => gui.HorizontalHolder(GUIAlignment.Left, [
                    gui.Image(GUIAlignment.Center, obj.Image, new FuzzySize(0.3f, 0.3f)),
                    gui.HorizontalMargin(0.1f),
                    gui.RawText(GUIAlignment.Center, gui.GetAttribute(AttributeAsset.DocumentBold), name),
                    ]), this);
            }
        }
    }
    public Image? Illustlation => null;
}
