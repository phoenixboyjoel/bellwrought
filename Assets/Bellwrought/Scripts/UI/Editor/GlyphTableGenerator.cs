// Bellwrought.Presentation.Editor — [ContentGenerator(100)]: Prefabs/UI/GlyphTable.asset (scheme × action → glyph text).
// Data before prefabs (the HUD prefab references it). Existing rows are kept (root/B3 may edit them); missing pairs are added.
using System.Collections.Generic;
using Bellwrought.Editor;
using UnityEditor;
using UnityEngine;

namespace Bellwrought.Presentation.Editor
{
    public static class GlyphTableGenerator
    {
        [ContentGenerator(100, Name = "GlyphTable")]
        public static void Generate(ContentContext ctx)
        {
            bool created;
            GlyphTable table = PresentationEditorPaths.LoadOrCreateAsset<GlyphTable>(PresentationEditorPaths.GlyphTablePath, out created);
            GlyphTable.Entry[] defaults = GlyphTable.DefaultEntries();
            List<GlyphTable.Entry> merged = new List<GlyphTable.Entry>(defaults.Length);
            for (int i = 0; i < table.Count; i++) merged.Add(table.Get(i));
            int added = 0;
            for (int i = 0; i < defaults.Length; i++)
            {
                string glyph;
                if (table.TryGetGlyph(defaults[i].scheme, defaults[i].action, out glyph)) continue;
                merged.Add(defaults[i]);
                added++;
            }
            table.SetEntries(merged.ToArray());
            EditorUtility.SetDirty(table);
            ctx.Add(PresentationEditorPaths.GlyphTablePath, (created ? "created" : "updated") + " glyph table (" + merged.Count + " rows, " + added + " added)");
        }
    }
}
