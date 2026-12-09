using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace HotLaps.UI
{
    /// <summary>
    /// Estilo de transmisión (F1 / Automobilista 2) compartido por el HUD y los resultados:
    /// paneles planos casi negros, franja de acento, títulos chicos en mayúsculas y fuente Bahnschrift.
    /// </summary>
    public static class HudStyle
    {
        public static readonly Color Panel = new Color(0.055f, 0.055f, 0.07f, 0.86f);
        public static readonly Color PanelDark = new Color(0.02f, 0.02f, 0.03f, 0.92f);
        public static readonly Color Strip = new Color(0.12f, 0.12f, 0.15f, 0.95f);
        public static readonly Color Track = new Color(1f, 1f, 1f, 0.10f);
        public static readonly Color Text = new Color(0.96f, 0.96f, 0.97f);
        public static readonly Color Dim = new Color(0.60f, 0.61f, 0.66f);
        public static readonly Color Accent = new Color(0.88f, 0.02f, 0f);          // rojo de transmisión
        public static readonly Color Green = new Color(0f, 0.82f, 0.42f);
        public static readonly Color Yellow = new Color(1f, 0.83f, 0f);
        public static readonly Color Red = new Color(1f, 0.16f, 0.12f);
        public static readonly Color Purple = new Color(0.69f, 0.30f, 1f);         // mejor de la sesión
        public static readonly Color Blue = new Color(0.20f, 0.55f, 1f);
        public static readonly Color LapA = new Color(0.25f, 0.66f, 0.96f);        // vuelta A en los gráficos
        public static readonly Color LapB = new Color(1f, 0.55f, 0.10f);           // vuelta B

        private static FontDefinition? font;

        /// <summary>Bahnschrift de Windows (tipo DIN); si no está, la fuente de Unity.</summary>
        public static FontDefinition Font
        {
            get
            {
                if (font == null)
                {
                    FontAsset asset = null;
                    try { asset = FontAsset.CreateFontAsset("Bahnschrift", "Regular"); }
                    catch (System.Exception) { asset = null; }
                    font = asset != null ? FontDefinition.FromSDFFont(asset) : new FontDefinition();
                }
                return font.Value;
            }
        }

        public static void ApplyFont(VisualElement root)
        {
            FontDefinition f = Font;
            if (f.fontAsset != null) root.style.unityFontDefinition = f;
        }

        public static Label Label(string text, int size, Color color, bool bold = false, string name = null)
        {
            var l = new Label(text) { name = name, pickingMode = PickingMode.Ignore };
            l.style.fontSize = size;
            l.style.color = color;
            l.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0;
            l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
            return l;
        }

        /// <summary>Título chico en mayúsculas con espaciado, como en los gráficos de TV.</summary>
        public static Label Caption(string text, int size = 14, Color? color = null)
        {
            Label l = Label(text.ToUpperInvariant(), size, color ?? Dim, true);
            l.style.letterSpacing = 1.5f;
            return l;
        }

        public static VisualElement Box(Color background, float padX = 0, float padY = 0)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.style.backgroundColor = background;
            e.style.paddingLeft = e.style.paddingRight = padX;
            e.style.paddingTop = e.style.paddingBottom = padY;
            return e;
        }

        public static VisualElement Row(Justify justify = Justify.FlexStart, Align align = Align.Center)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.style.flexDirection = FlexDirection.Row;
            e.style.justifyContent = justify;
            e.style.alignItems = align;
            return e;
        }

        /// <summary>Encabezado de panel: franja gris con un bloque de acento a la izquierda.</summary>
        public static VisualElement Header(string title, out Label titleLabel, Color? accent = null)
        {
            VisualElement row = Row();
            row.style.backgroundColor = Strip;
            row.style.height = 30;
            var mark = new VisualElement { pickingMode = PickingMode.Ignore };
            mark.style.width = 6;
            mark.style.height = Length.Percent(100);
            mark.style.backgroundColor = accent ?? Accent;
            mark.style.marginRight = 10;
            row.Add(mark);
            titleLabel = Caption(title, 15, Text);
            row.Add(titleLabel);
            return row;
        }

        public static VisualElement Fill(Color color)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.style.position = Position.Absolute;
            e.style.backgroundColor = color;
            return e;
        }

        public static void Border(VisualElement e, float width, Color color)
        {
            e.style.borderLeftWidth = e.style.borderRightWidth = e.style.borderTopWidth = e.style.borderBottomWidth = width;
            e.style.borderLeftColor = e.style.borderRightColor = e.style.borderTopColor = e.style.borderBottomColor = color;
        }

        public static void Radius(VisualElement e, float r)
        {
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = r;
            e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;
        }

        /// <summary>Botón plano: gris oscuro, texto en mayúsculas; el activo lleva una línea de acento abajo.</summary>
        public static Button FlatButton(string text, System.Action onClick, string name = null)
        {
            var b = new Button(onClick) { text = text.ToUpperInvariant(), name = name };
            b.style.fontSize = 18;
            b.style.unityFontStyleAndWeight = FontStyle.Bold;
            b.style.letterSpacing = 1f;
            b.style.color = Text;
            b.style.backgroundColor = Strip;
            b.style.height = 44;
            b.style.paddingLeft = b.style.paddingRight = 18;
            b.style.marginLeft = 8;
            Radius(b, 0);
            Border(b, 0, Color.clear);
            b.style.borderBottomWidth = 3;
            b.style.borderBottomColor = Strip;
            return b;
        }

        public static void SetActive(Button b, bool active)
        {
            b.style.borderBottomColor = active ? Accent : Strip;
            b.style.color = active ? Text : Dim;
        }
    }
}
