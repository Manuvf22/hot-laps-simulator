using HotLaps.Physics;
using HotLaps.Vehicle;
using UnityEngine;

namespace HotLaps.Track
{
    /// <summary>
    /// Cinta de la trazada recomendada (Fase 9f) pintada sobre el asfalto: verde acelerar, amarillo mantener,
    /// rojo frenar (más oscuro cuanto más fuerte la frenada). Los colores salen de <see cref="RacingLine"/> con el
    /// agarre de la pista del setup; no tiene collider y no toca la física. Fase 9h: delante del auto los colores son
    /// dinámicos y dependen de la velocidad con que se llega (ver <see cref="Recolor"/>).
    /// </summary>
    public sealed class RacingLineView : MonoBehaviour
    {
        public TrackSession Session;
        public CarController Car;
        public Material Material;
        public float Width = 0.9f;        // m
        public float Lift = 0.03f;        // m sobre el asfalto (las líneas de borde están a 0,015 m)
        public float SampleSpacing = 2f;  // m entre puntos de la cinta y píxeles de la textura
        /// <summary>Vueltas válidas por debajo de TargetFactor·T* para pasar a "solo frenadas" (Fase 9g).</summary>
        public int LapsToGraduate = 3;
        public float TargetFactor = 1.15f;
        /// <summary>Metros delante del auto que se repintan según su velocidad, y cada cuánto (s).</summary>
        public float DynamicRange = 400f;
        public float DynamicInterval = 0.1f;
        /// <summary>Margen (m/s) alrededor de la velocidad recomendada que se pinta amarillo.</summary>
        public float HoldBand = 1.5f;
        private Color[] basePixels, livePixels;
        private float nextRecolor;

        private static readonly Color AccelColor = new Color(0.10f, 0.85f, 0.30f, 0.55f);
        private static readonly Color HoldColor = new Color(1.00f, 0.82f, 0.10f, 0.60f);
        private static readonly Color LightBrake = new Color(1.00f, 0.40f, 0.25f, 0.75f);
        private static readonly Color HardBrake = new Color(0.55f, 0.00f, 0.02f, 0.85f);

        public RacingLine Line { get; private set; }
        /// <summary>Desplazamiento de la trazada respecto de la central en cada punto del TrackPath (m, + a la derecha).</summary>
        public float[] Offset { get; private set; }
        /// <summary>Curvatura de la trazada (1/m) en cada punto del TrackPath.</summary>
        public float[] LineCurvature { get; private set; }
        /// <summary>Vueltas válidas que ya bajaron del objetivo en esta sesión.</summary>
        public int FastLaps { get; private set; }

        /// <summary>Tiempo ideal del perfil: T* = Σ Δs / v (s).</summary>
        public float IdealLapTime
        {
            get
            {
                if (Line == null) return float.NaN;
                double sum = 0;
                for (int i = 0; i < Line.Count; i++) sum += Line.Step / Mathf.Max(Line.Speed[i], 1f);
                return (float)sum;
            }
        }
        private MeshRenderer view;
        private Texture2D colors;
        private float builtMu = -1f;
        private int builtMode = -1;

        private void Start()
        {
            if (Session == null) Session = FindFirstObjectByType<TrackSession>();
            if (Car == null) Car = FindFirstObjectByType<CarController>();
            if (Session == null || Session.Path == null) { enabled = false; return; }
            SolveLine(Session.Path, Session.Definition.Width);
            BuildMesh(Session.Path);
            if (Session.Timer != null) Session.Timer.LapCompleted += OnLap;
        }

        private void OnDestroy()
        {
            if (Session != null && Session.Timer != null) Session.Timer.LapCompleted -= OnLap;
        }

        /// <summary>
        /// Cuando el piloto ya va rápido (LapsToGraduate vueltas válidas por debajo de TargetFactor·T*), la trazada
        /// completa pasa a mostrar solo las frenadas.
        /// </summary>
        private void OnLap(LapResult lap)
        {
            if (!lap.Valid || !(lap.Time < TargetFactor * IdealLapTime)) return;
            FastLaps++;
            if (FastLaps < LapsToGraduate || GameSettings.RacingLineMode != 2) return;
            GameSettings.RacingLineMode = 1;
            var hud = FindFirstObjectByType<HotLaps.UI.CarHud>();
            if (hud != null) hud.Announce("Trazada: solo frenadas", $"{FastLaps} vueltas bajo {FormatTime(TargetFactor * IdealLapTime)}");
        }

        private static string FormatTime(float s)
        {
            int m = (int)(s / 60f);
            return m + ":" + (s - m * 60f).ToString("00.000", System.Globalization.CultureInfo.InvariantCulture);
        }

        private void Update()
        {
            int mode = GameSettings.RacingLineMode;
            float mu = Car != null && Car.Setup != null ? Car.Setup.ConditionFactor : 1f;
            view.enabled = mode > 0;
            if (mode != builtMode || !Mathf.Approximately(mu, builtMu)) Paint(Session.Path, mu, mode);
            if (mode > 0 && Time.unscaledTime >= nextRecolor)
            {
                nextRecolor = Time.unscaledTime + DynamicInterval;
                Recolor(Session.Path, mode);
            }
        }

        /// <summary>
        /// Colores según la velocidad actual v en los próximos DynamicRange metros. La velocidad recomendada v_rec(s)
        /// ya es la más alta desde la que todavía se frena a tiempo para lo que viene (pasada hacia atrás con μ·g),
        /// así que si v &gt; v_rec(s) en un punto, hay que estar frenando antes de llegar ahí: rojo, más oscuro cuanto
        /// mayor el exceso (lleno con 25 m/s). Llegar más rápido corre el rojo hacia atrás, porque v_rec baja hacia la
        /// curva. Dentro de ±HoldBand: amarillo (mantener). Por debajo: verde. El resto de la vuelta usa los colores
        /// fijos del perfil.
        /// </summary>
        private void Recolor(TrackPath path, int mode)
        {
            if (Line == null || basePixels == null || Car == null) return;
            System.Array.Copy(basePixels, livePixels, basePixels.Length);
            int n = livePixels.Length;
            float v = Car.Speed;
            float carS = Session.Distance;
            int count = Mathf.RoundToInt(DynamicRange / SampleSpacing);
            int first = Mathf.FloorToInt(path.WrapDistance(carS) / path.Length * n);
            for (int k = 0; k <= count; k++)
            {
                int j = (first + k) % n;
                float s = j * SampleSpacing;
                int i = Mathf.Clamp(Mathf.RoundToInt(s / path.Step), 0, path.Count - 1);
                float excess = v - Line.Speed[i];
                Color c = excess > HoldBand ? Color.Lerp(LightBrake, HardBrake, Mathf.Clamp01(excess / 25f))
                    : excess > -HoldBand ? HoldColor : AccelColor;
                if (mode == 1 && excess <= HoldBand) c.a = 0f;
                livePixels[j] = c;
            }
            colors.SetPixels(livePixels);
            colors.Apply();
        }

        /// <summary>Recalcula el perfil con el agarre μ y pinta un píxel cada SampleSpacing metros.</summary>
        private void Paint(TrackPath path, float mu, int mode)
        {
            builtMu = mu;
            builtMode = mode;
            Line = new RacingLine(LineCurvature, path.Step, mu);

            int n = colors.width;
            var px = new Color[n];
            for (int j = 0; j < n; j++)
            {
                int i = Mathf.Clamp(Mathf.RoundToInt(j * SampleSpacing / path.Step), 0, path.Count - 1);
                Color c = Line.Phase[i] == LinePhase.Brake ? Color.Lerp(LightBrake, HardBrake, Line.BrakeStrength[i])
                    : Line.Phase[i] == LinePhase.Hold ? HoldColor : AccelColor;
                if (mode == 1 && Line.Phase[i] != LinePhase.Brake) c.a = 0f;
                px[j] = c;
            }
            basePixels = px;
            livePixels = new Color[n];
            colors.SetPixels(px);
            colors.Apply();
        }

        /// <summary>Trazada de mínima curvatura dentro del ancho de la pista y su curvatura.</summary>
        private void SolveLine(TrackPath path, float trackWidth)
        {
            int n = path.Count;
            var px = new float[n]; var pz = new float[n]; var rx = new float[n]; var rz = new float[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 p = path.Point(i), r = path.Right(i);
                px[i] = p.x; pz[i] = p.z; rx[i] = r.x; rz[i] = r.z;
            }
            Offset = MinimumCurvature.Solve(px, pz, rx, rz, path.Step, trackWidth * 0.5f);
            var qx = new float[n]; var qz = new float[n];
            for (int i = 0; i < n; i++) { qx[i] = px[i] + Offset[i] * rx[i]; qz[i] = pz[i] + Offset[i] * rz[i]; }
            LineCurvature = MinimumCurvature.Curvature(qx, qz, Mathf.Max(1, Mathf.RoundToInt(3f / path.Step)));
        }

        /// <summary>Punto de la trazada a la distancia s de la central (interpola el desplazamiento).</summary>
        public float OffsetAt(TrackPath path, float s)
        {
            if (Offset == null) return 0f;
            float x = path.WrapDistance(s) / path.Step;
            int a = Mathf.FloorToInt(x);
            return Mathf.Lerp(Offset[path.Wrap(a)], Offset[path.Wrap(a + 1)], x - a);
        }

        private void BuildMesh(TrackPath path)
        {
            int n = Mathf.Max(8, Mathf.RoundToInt(path.Length / SampleSpacing));
            colors = new Texture2D(n, 1, TextureFormat.RGBA32, false)
            {
                name = "RacingLineColors", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear,
            };
            var vertices = new Vector3[2 * (n + 1)];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[6 * n];
            for (int j = 0; j <= n; j++)
            {
                float s = path.WrapDistance(j * path.Length / n);
                Vector3 f = path.ForwardAt(s);
                Vector3 side = Vector3.Cross(Vector3.up, f).normalized;
                Vector3 p = path.PositionAt(s) + side * OffsetAt(path, s);
                // La pista puede tener peralte: se apoya la cinta sobre el asfalto que haya debajo.
                if (UnityEngine.Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 4f, ~0, QueryTriggerInteraction.Ignore))
                    p = hit.point;
                p += Vector3.up * Lift;
                Vector3 r = side * (Width * 0.5f);
                vertices[2 * j] = p - r;
                vertices[2 * j + 1] = p + r;
                // u en píxeles de la textura: centro del píxel j
                float u = (j + 0.5f) / n;
                uv[2 * j] = new Vector2(u, 0f);
                uv[2 * j + 1] = new Vector2(u, 1f);
                if (j == n) break;
                int a = 2 * j;
                triangles[6 * j] = a; triangles[6 * j + 1] = a + 2; triangles[6 * j + 2] = a + 1;
                triangles[6 * j + 3] = a + 1; triangles[6 * j + 4] = a + 2; triangles[6 * j + 5] = a + 3;
            }
            var mesh = new Mesh { name = "RacingLine", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var go = new GameObject("RacingLineRibbon");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            view = go.AddComponent<MeshRenderer>();
            view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            view.receiveShadows = false;
            Material m = Material != null ? new Material(Material) : new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetTexture("_BaseMap", colors);
            view.sharedMaterial = m;
        }
    }
}
