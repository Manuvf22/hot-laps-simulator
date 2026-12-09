using HotLaps.Physics;
using UnityEngine;

namespace HotLaps.Vehicle
{
    /// <summary>
    /// Agujas y marcas de los dos relojes grandes del tablero del modelo (Fase 9b). El modelo trae los relojes
    /// con su eje cromado pero sin aguja: se crean acá, en el espacio del auto, sobre los ejes medidos en el FBX.
    /// Con los faros prendidos se iluminan, como el tablero real. Solo lee el auto.
    /// </summary>
    public sealed class CarGauges : MonoBehaviour
    {
        public CarController Car;
        public Vector3 SpeedoHub = new Vector3(-0.4598f, 0.7409f, 0.3061f);   // eje del velocímetro (m, espacio del auto)
        public Vector3 TachHub = new Vector3(-0.3386f, 0.7409f, 0.3061f);     // eje del cuentavueltas
        public Vector3 DialNormal = new Vector3(-0.01f, 0.19f, -0.98f);       // la cara del reloj mira al piloto
        public float SpeedoMaxKmh = 200f;
        public float TachMaxRpm = 8000f;
        public float SweepDegrees = 270f;      // recorrido de la aguja de 0 al máximo
        public float NeedleLength = 0.034f;    // m
        public float TickInner = 0.031f, TickOuter = 0.038f;   // m desde el eje

        private Transform speedoNeedle, tachNeedle;
        private Material needleMat, tickMat, redTickMat;
        private CarLights lights;
        private static readonly Color NeedleColor = new Color(1f, 0.35f, 0.05f);
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private void Awake()
        {
            if (Car == null) Car = GetComponent<CarController>();
            lights = GetComponent<CarLights>();
            if (FindDeep(transform, "PopUp_L") == null) { enabled = false; return; }   // solo con el modelo 3D

            needleMat = MakeMaterial(NeedleColor);
            tickMat = MakeMaterial(new Color(0.92f, 0.92f, 0.92f));
            redTickMat = MakeMaterial(new Color(0.9f, 0.1f, 0.05f));

            speedoNeedle = BuildDial("Speedometer", SpeedoHub, 11, i => false);
            // Cuentavueltas: una marca cada 1000 rpm; desde el corte (7200 rpm) en rojo
            tachNeedle = BuildDial("Tachometer", TachHub, 9, i => i * 1000f >= CarSpecs.RedlineRpm - 250f);
        }

        private void LateUpdate()
        {
            if (Car == null || speedoNeedle == null) return;
            float speed = Mathf.Abs(Car.Speed) * 3.6f;
            float rpm = Car.Powertrain != null ? Car.Powertrain.EngineRpm : 0f;
            speedoNeedle.localRotation = NeedleRotation(speed / SpeedoMaxKmh);
            tachNeedle.localRotation = NeedleRotation(rpm / TachMaxRpm);

            // Luz del tablero con los faros: las marcas y las agujas brillan
            bool lit = lights != null && lights.HeadlightsOn;
            needleMat.SetColor(EmissionId, NeedleColor * (lit ? 2.5f : 0.6f));
            tickMat.SetColor(EmissionId, new Color(0.85f, 0.95f, 1f) * (lit ? 1.5f : 0f));
            redTickMat.SetColor(EmissionId, new Color(1f, 0.1f, 0.05f) * (lit ? 1.5f : 0f));
        }

        /// <summary>
        /// Ángulo de la aguja: φ = −Barrido/2 + Barrido·f, con f = valor/máximo entre 0 y 1; φ = 0 apunta arriba
        /// y crece hacia la derecha del piloto (sentido horario visto de frente al reloj).
        /// </summary>
        private Quaternion NeedleRotation(float fraction)
        {
            float phi = -SweepDegrees * 0.5f + SweepDegrees * Mathf.Clamp01(fraction);
            return DialBasis(phi);
        }

        /// <summary>Rotación en el espacio del auto: Z hacia adentro del reloj, Y a lo largo de la aguja.</summary>
        private Quaternion DialBasis(float phiDegrees)
        {
            Vector3 n = DialNormal.normalized;                          // hacia el piloto
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, n).normalized;
            Vector3 right = Vector3.Cross(up, n).normalized;            // derecha del piloto (+X del auto)
            if (right.x < 0f) right = -right;
            float a = phiDegrees * Mathf.Deg2Rad;
            Vector3 dir = Mathf.Cos(a) * up + Mathf.Sin(a) * right;
            return Quaternion.LookRotation(-n, dir);
        }

        private Transform BuildDial(string name, Vector3 hub, int ticks, System.Func<int, bool> red)
        {
            var dial = new GameObject(name).transform;
            dial.SetParent(transform, false);
            dial.localPosition = hub + DialNormal.normalized * 0.002f;   // apenas delante de la cara del reloj

            for (int i = 0; i < ticks; i++)
            {
                float phi = -SweepDegrees * 0.5f + SweepDegrees * i / (ticks - 1);
                var pivot = new GameObject("Tick" + i).transform;
                pivot.SetParent(dial, false);
                pivot.localRotation = DialBasis(phi);
                float length = TickOuter - TickInner;
                MakeBar(pivot, red(i) ? redTickMat : tickMat, 0.0016f, length, TickInner + length * 0.5f);
            }

            var needle = new GameObject("Needle").transform;
            needle.SetParent(dial, false);
            needle.localPosition = DialNormal.normalized * 0.001f;
            // Arranca 6 mm detrás del eje, así la tapa cromada tapa la base
            MakeBar(needle, needleMat, 0.0022f, NeedleLength + 0.006f, NeedleLength * 0.5f - 0.003f);
            return needle;
        }

        private static void MakeBar(Transform parent, Material mat, float width, float length, float center)
        {
            GameObject bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(bar.GetComponent<Collider>());
            bar.name = "Bar";
            bar.transform.SetParent(parent, false);
            bar.transform.localPosition = new Vector3(0f, center, 0f);
            bar.transform.localScale = new Vector3(width, length, 0.0008f);
            var r = bar.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static Material MakeMaterial(Color color)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", 0.3f);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor(EmissionId, Color.black);
            return m;
        }

        private static Transform FindDeep(Transform t, string name)
        {
            foreach (Transform c in t)
            {
                if (c.name == name) return c;
                Transform f = FindDeep(c, name);
                if (f != null) return f;
            }
            return null;
        }

        private void OnDestroy()
        {
            if (needleMat != null) Destroy(needleMat);
            if (tickMat != null) Destroy(tickMat);
            if (redTickMat != null) Destroy(redTickMat);
        }
    }
}
