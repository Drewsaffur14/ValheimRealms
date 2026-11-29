using UnityEngine;

namespace EngagedProductions.ValheimRealms.Ui
{
    /// <summary>
    /// Engaged Productions look for in-game menus: solid (never see-through) black and gray panels,
    /// white text and toxic green accents. Built once from 1-pixel textures, no asset bundles needed.
    /// </summary>
    internal static class EpStyle
    {
        public static readonly Color Black = new Color32(12, 12, 12, 255);
        public static readonly Color Panel = new Color32(24, 24, 24, 255);
        public static readonly Color Card = new Color32(34, 34, 34, 255);
        public static readonly Color CardHover = new Color32(46, 46, 46, 255);
        public static readonly Color Border = new Color32(64, 64, 64, 255);
        public static readonly Color Gray = new Color32(160, 160, 160, 255);
        public static readonly Color White = new Color32(242, 242, 242, 255);
        public static readonly Color Toxic = new Color32(57, 255, 20, 255);
        public static readonly Color ToxicHover = new Color32(130, 255, 100, 255);
        public static readonly Color ToxicDark = new Color32(28, 120, 12, 255);
        public static readonly Color Red = new Color32(255, 90, 90, 255);

        public static GUIStyle Window, Dim, Brand, Title, Section, Label, Small, Value, Status,
                               Field, Primary, Secondary, Choice, ChoiceOn, Disabled, Row, Danger;

        public static Texture2D DimTex;
        private static bool _built;

        public static void Ensure()
        {
            if (_built && Window != null && Window.normal.background != null) return;
            _built = true;

            DimTex = Solid(new Color(0f, 0f, 0f, 0.55f));

            Window = new GUIStyle
            {
                normal = { background = Bordered(Black, Toxic, 2) },
                border = new RectOffset(3, 3, 3, 3),
                padding = new RectOffset(22, 22, 18, 20)
            };
            Row = new GUIStyle
            {
                normal = { background = Bordered(Card, Border, 1) },
                border = new RectOffset(2, 2, 2, 2),
                padding = new RectOffset(12, 10, 10, 10),
                margin = new RectOffset(0, 0, 0, 8)
            };

            Brand = Text(11, Toxic, FontStyle.Bold);
            Title = Text(24, White, FontStyle.Bold);
            Section = Text(13, Toxic, FontStyle.Bold);
            Section.margin = new RectOffset(0, 0, 14, 8);
            Label = Text(14, Gray, FontStyle.Bold);
            Label.alignment = TextAnchor.MiddleLeft;
            Small = Text(13, Gray, FontStyle.Normal);
            Small.wordWrap = true;
            Value = Text(15, White, FontStyle.Normal);
            Value.alignment = TextAnchor.MiddleLeft;
            Status = Text(14, Toxic, FontStyle.Bold);
            Status.wordWrap = true;

            Field = new GUIStyle
            {
                normal = { background = Bordered(Card, Border, 1), textColor = White },
                hover = { background = Bordered(Card, Gray, 1), textColor = White },
                focused = { background = Bordered(Card, Toxic, 1), textColor = White },
                border = new RectOffset(2, 2, 2, 2),
                padding = new RectOffset(10, 10, 8, 8),
                fontSize = 15,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };

            Primary = Button(Toxic, ToxicHover, ToxicDark, Black, Toxic, 16);
            Secondary = Button(Card, CardHover, Border, White, Border, 14);
            Danger = Button(Card, new Color32(70, 30, 30, 255), new Color32(110, 30, 30, 255), Red, Red, 14);
            Choice = Button(Card, CardHover, Border, Gray, Border, 14);
            ChoiceOn = Button(ToxicDark, ToxicDark, ToxicDark, White, Toxic, 14);
            Disabled = Button(new Color32(30, 30, 30, 255), new Color32(30, 30, 30, 255), new Color32(30, 30, 30, 255),
                              new Color32(110, 110, 110, 255), Border, 15);
        }

        private static GUIStyle Text(int size, Color color, FontStyle style) =>
            new GUIStyle { fontSize = size, fontStyle = style, normal = { textColor = color }, wordWrap = false };

        private static GUIStyle Button(Color bg, Color hover, Color down, Color text, Color border, int size) =>
            new GUIStyle
            {
                normal = { background = Bordered(bg, border, 1), textColor = text },
                hover = { background = Bordered(hover, border, 1), textColor = text },
                active = { background = Bordered(down, border, 1), textColor = text },
                border = new RectOffset(2, 2, 2, 2),
                padding = new RectOffset(12, 12, 8, 8),
                margin = new RectOffset(0, 8, 0, 0),
                fontSize = size,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };

        private static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        /// <summary>A small 9-slice texture: solid fill with a colored border.</summary>
        private static Texture2D Bordered(Color fill, Color border, int width)
        {
            const int size = 8;
            var t = new Texture2D(size, size) { filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave };
            for (int x = 0; x < size; x++)
                for (int y = 0; y < size; y++)
                {
                    bool edge = x < width || y < width || x >= size - width || y >= size - width;
                    t.SetPixel(x, y, edge ? border : fill);
                }
            t.Apply();
            return t;
        }
    }
}
