using UnityEngine;
using UnityEngine.UIElements;

namespace HotLaps.Track
{
    /// <summary>
    /// Gráfico de velocidad de la vuelta en la repetición (Fase 9g): v(t) en km/h, escala de 0 a la máxima de la
    /// vuelta redondeada a 20 km/h, y una raya en el instante que se está viendo.
    /// </summary>
    public sealed class SpeedGraph : VisualElement
    {
        private float[] time = new float[0], speed = new float[0];
        private float duration = 1f, top = 20f;
        private readonly Label topLabel, nowLabel;
        private float cursor;

        public float Cursor
        {
            get => cursor;
            set
            {
                cursor = value;
                nowLabel.text = $"{Mathf.RoundToInt(SpeedAt(value) * 3.6f)} km/h";
                MarkDirtyRepaint();
            }
        }

        public SpeedGraph()
        {
            pickingMode = PickingMode.Ignore;
            style.backgroundColor = new Color(0.03f, 0.03f, 0.04f, 0.75f);
            style.borderTopLeftRadius = style.borderTopRightRadius = style.borderBottomLeftRadius = style.borderBottomRightRadius = 6;
            generateVisualContent += Draw;
            topLabel = MakeLabel(12, new Color(1f, 1f, 1f, 0.6f));
            topLabel.style.left = 8;
            topLabel.style.top = 4;
            Add(topLabel);
            nowLabel = MakeLabel(20, Color.white);
            nowLabel.style.right = 10;
            nowLabel.style.top = 4;
            Add(nowLabel);
        }

        private static Label MakeLabel(int size, Color color)
        {
            var l = new Label { pickingMode = PickingMode.Ignore };
            l.style.position = Position.Absolute;
            l.style.fontSize = size;
            l.style.color = color;
            l.style.unityFontStyleAndWeight = FontStyle.Bold;
            return l;
        }

        public void SetData(float[] t, float[] v)
        {
            time = t;
            // Promedio móvil de 5 intervalos (0,25 s): la grabación a 20 Hz tiene muestras con Δt desparejo.
            speed = new float[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                float sum = 0f;
                int n = 0;
                for (int d = -2; d <= 2; d++)
                    if (i + d >= 0 && i + d < v.Length) { sum += v[i + d]; n++; }
                speed[i] = sum / n;
            }
            duration = t.Length > 0 ? Mathf.Max(1f, t[t.Length - 1]) : 1f;
            float max = 0f;
            foreach (float x in speed) max = Mathf.Max(max, x);
            top = Mathf.Max(20f, Mathf.Ceil(max * 3.6f / 20f) * 20f);   // km/h
            topLabel.text = $"{top:0} km/h";
            MarkDirtyRepaint();
        }

        private float SpeedAt(float t)
        {
            if (time.Length == 0) return 0f;
            int i = 0;
            while (i < time.Length - 1 && time[i + 1] < t) i++;
            return speed[i];
        }

        private void Draw(MeshGenerationContext ctx)
        {
            Rect r = contentRect;
            if (time.Length < 2 || r.width < 10f) return;
            const float pad = 10f;
            Vector2 Map(float t, float v) => new Vector2(r.xMin + pad + (r.width - 2 * pad) * t / duration,
                r.yMax - pad - (r.height - 2 * pad) * Mathf.Clamp01(v * 3.6f / top));
            Painter2D painter = ctx.painter2D;
            painter.lineWidth = 2f;
            painter.strokeColor = new Color(0.25f, 0.66f, 0.96f);
            painter.lineJoin = LineJoin.Round;
            painter.BeginPath();
            painter.MoveTo(Map(time[0], speed[0]));
            for (int i = 1; i < time.Length; i++) painter.LineTo(Map(time[i], speed[i]));
            painter.Stroke();

            painter.lineWidth = 2f;
            painter.strokeColor = new Color(1f, 0.83f, 0f);
            painter.BeginPath();
            painter.MoveTo(Map(cursor, 0f));
            painter.LineTo(new Vector2(Map(cursor, 0f).x, r.yMin + pad));
            painter.Stroke();
        }
    }
}
