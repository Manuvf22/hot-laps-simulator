using HotLaps.Vehicle;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HotLaps.Track
{
    /// <summary>
    /// Vuelta fantasma (Fase 9c): graba la pose del auto a 20 Hz con el tiempo de la vuelta en curso y repite la
    /// mejor vuelta válida como un auto translúcido. G lo prende y apaga. No tiene física ni colisiones.
    /// </summary>
    public sealed class GhostCar : MonoBehaviour
    {
        public const float SampleInterval = 0.05f;   // s (20 Hz, igual que la telemetría)

        public CarController Car;
        public TrackSession Session;
        public bool Visible = true;
        public Color Tint = new Color(0.35f, 0.75f, 1f, 0.35f);

        public GhostLap Best { get; private set; }
        public float BestTime { get; private set; } = float.PositiveInfinity;

        private GhostLap recording;
        private float nextSample;
        private bool subscribed;
        private Transform ghost;
        private Material material;

        private void Start()
        {
            if (Car == null) Car = FindFirstObjectByType<CarController>();
            if (Session == null) Session = FindFirstObjectByType<TrackSession>();
            if (Car == null || Session == null || Session.Timer == null) { enabled = false; return; }
            Session.Stepped += OnStepped;
            Session.Timer.LapStarted += OnLapStarted;
            Session.Timer.LapCompleted += OnLapCompleted;
            subscribed = true;
            BuildGhost();
        }

        private void OnDestroy()
        {
            if (subscribed)
            {
                Session.Stepped -= OnStepped;
                Session.Timer.LapStarted -= OnLapStarted;
                Session.Timer.LapCompleted -= OnLapCompleted;
            }
            if (material != null) Destroy(material);
        }

        private void OnLapStarted(int lap, float time)
        {
            recording = new GhostLap();
            nextSample = 0f;
        }

        private void OnStepped()
        {
            LapTimer timer = Session.Timer;
            if (recording == null || !timer.Running) return;
            float t = timer.CurrentLapTime(Session.Time);
            if (t < nextSample) return;
            recording.Add(t, Car.transform.position, Car.transform.rotation);
            nextSample = (Mathf.Floor(t / SampleInterval) + 1f) * SampleInterval;
        }

        private void OnLapCompleted(LapResult lap)
        {
            if (recording == null) return;
            recording.Add(lap.Time, Car.transform.position, Car.transform.rotation);
            if (lap.Valid && lap.Time < BestTime)
            {
                Best = recording;
                BestTime = lap.Time;
            }
            recording = null;
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame) Visible = !Visible;
            if (ghost == null) return;
            LapTimer timer = Session.Timer;
            float t = timer.CurrentLapTime(Session.Time);
            bool show = Visible && Best != null && timer.Running && t <= Best.Duration;
            if (show && Best.Sample(t, out Vector3 p, out Quaternion r)) ghost.SetPositionAndRotation(p, r);
            if (ghost.gameObject.activeSelf != show) ghost.gameObject.SetActive(show);
        }

        /// <summary>Copia las mallas del auto (sin scripts, luces ni agujas) con un material translúcido.</summary>
        private void BuildGhost()
        {
            material = MakeTransparent(Tint);
            ghost = new GameObject("Ghost").transform;
            Transform root = Car.transform;
            foreach (MeshRenderer r in Car.GetComponentsInChildren<MeshRenderer>())
            {
                var filter = r.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null || IsGauge(r.transform)) continue;
                var part = new GameObject(r.name);
                part.transform.SetParent(ghost, false);
                part.transform.localPosition = root.InverseTransformPoint(r.transform.position);
                part.transform.localRotation = Quaternion.Inverse(root.rotation) * r.transform.rotation;
                part.transform.localScale = r.transform.lossyScale;
                part.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var renderer = part.AddComponent<MeshRenderer>();
                var mats = new Material[filter.sharedMesh.subMeshCount];
                for (int i = 0; i < mats.Length; i++) mats[i] = material;
                renderer.sharedMaterials = mats;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            ghost.gameObject.SetActive(false);
        }

        private static bool IsGauge(Transform t)
        {
            for (; t != null; t = t.parent)
                if (t.name == "Speedometer" || t.name == "Tachometer") return true;
            return false;
        }

        private static Material MakeTransparent(Color color)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetFloat("_Surface", 1f);   // transparente
            m.SetFloat("_Blend", 0f);     // alfa
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", 0.6f);
            return m;
        }
    }
}
