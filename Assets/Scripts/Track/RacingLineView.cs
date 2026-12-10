using HotLaps.Physics;
using HotLaps.Vehicle;
using UnityEngine;

namespace HotLaps.Track
{
    /// <summary>
    /// Cinta de la trazada recomendada (Fase 9f) pintada sobre el asfalto: verde acelerar, amarillo mantener,
    /// rojo frenar (más oscuro cuanto más fuerte la frenada). Los colores salen de <see cref="RacingLine"/> con el
    /// agarre de la pista del setup; no tiene collider y no toca la física.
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

        private static readonly Color AccelColor = new Color(0.10f, 0.85f, 0.30f, 0.55f);
        private static readonly Color HoldColor = new Color(1.00f, 0.82f, 0.10f, 0.60f);
        private static readonly Color LightBrake = new Color(1.00f, 0.40f, 0.25f, 0.75f);
        private static readonly Color HardBrake = new Color(0.55f, 0.00f, 0.02f, 0.85f);

        public RacingLine Line { get; private set; }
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
            if (mode == builtMode && Mathf.Approximately(mu, builtMu)) return;
            Paint(Session.Path, mu, mode);
        }

        /// <summary>Recalcula el perfil con el agarre μ y pinta un píxel cada SampleSpacing metros.</summary>
        private void Paint(TrackPath path, float mu, int mode)
        {
            builtMu = mu;
            builtMode = mode;
            var k = new float[path.Count];
            for (int i = 0; i < path.Count; i++) k[i] = path.Curvature(i);
            Line = new RacingLine(k, path.Step, mu);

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
            colors.SetPixels(px);
            colors.Apply();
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
                Vector3 p = path.PositionAt(s) + Vector3.up * Lift;
                Vector3 f = path.ForwardAt(s);
                Vector3 r = Vector3.Cross(Vector3.up, f).normalized * (Width * 0.5f);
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
