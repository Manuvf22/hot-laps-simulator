using System.Collections.Generic;
using HotLaps.Physics;
using HotLaps.Track;
using UnityEngine;

namespace HotLaps.Vehicle
{
    /// <summary>
    /// Piloto armado por código (D16), a escala humana: casco con visera, buzo antiflama, guantes y botas.
    /// Las manos siguen el volante y la derecha va a la palanca al cambiar; los pies van a los pedales (IK de dos huesos).
    /// Las piezas tienen nombres estándar (Hips, Spine, Head, UpperArm_L…) para reemplazarlo por un modelo de Mixamo.
    /// No tiene colliders ni efecto en la física.
    /// </summary>
    [DefaultExecutionOrder(20)]   // después de la cabeza, la palanca y los pedales
    public sealed class DriverBody : MonoBehaviour
    {
        private const float UpperArm = 0.31f, LowerArm = 0.28f, Thigh = 0.45f, Shin = 0.44f;   // m
        private const float HandReach = 0.07f;        // m de la muñeca al centro del puño
        private const float ShoulderHalf = 0.19f;     // m del centro a cada hombro
        private const float MaxWheelHand = 100f;      // grados: más giro que esto, la mano no sigue (como un piloto real)
        private const float ShiftHold = 0.45f;        // s que la mano queda en la palanca
        private const float ShiftMove = 0.15f;        // s en ir o volver

        public CarController Car;

        [Header("Colores (negro = los de cada auto)")]
        public Color Suit = Color.black, Accent = Color.black, Helmet = Color.black, Gloves = Color.black, Boots = Color.black;

        public Transform Hips { get; private set; }
        public Transform Spine { get; private set; }
        public Transform Head { get; private set; }
        public Transform HandL { get; private set; }
        public Transform HandR { get; private set; }

        private readonly Transform[] upperArm = new Transform[2], lowerArm = new Transform[2], hand = new Transform[2];
        private readonly Transform[] upperLeg = new Transform[2], lowerLeg = new Transform[2], foot = new Transform[2];
        private readonly List<Renderer> hiddenInside = new List<Renderer>();
        private CarVisual visual;
        private CarInterior interior;
        private DriverHead head;
        private CameraRig rig;
        private Material suitMaterial, accentMaterial, helmetMaterial, gloveMaterial, bootMaterial, visorMaterial;

        // Medidas de cada butaca (espacio del auto, m): cadera, base del cuello, centro de la cabeza y aro del volante
        private Vector3 hipRest, neckRest, headRest, wheelCenter;
        private float wheelRadius, wheelTilt;
        private int lastGear;
        private float shiftTimer, shiftBlend;

        /// <summary>
        /// IK de dos huesos (hombro-codo-muñeca o cadera-rodilla-tobillo). Devuelve la articulación del medio y
        /// recorta <paramref name="target"/> si queda fuera de alcance. Ley del coseno: x = (a² − b² + d²) / 2d.
        /// </summary>
        public static Vector3 SolveJoint(Vector3 root, ref Vector3 target, float a, float b, Vector3 pole)
        {
            Vector3 to = target - root;
            float d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.001f, a + b - 0.001f);
            Vector3 dir = to.sqrMagnitude > 1e-8f ? to.normalized : Vector3.forward;
            target = root + dir * d;
            float x = (a * a - b * b + d * d) / (2f * d);
            float h = Mathf.Sqrt(Mathf.Max(0f, a * a - x * x));
            Vector3 side = Vector3.ProjectOnPlane(pole, dir).normalized;
            return root + dir * x + side * h;
        }

        private void Start()
        {
            if (Car == null) Car = GetComponent<CarController>();
            visual = GetComponent<CarVisual>();
            interior = GetComponent<CarInterior>();
            head = GetComponent<DriverHead>();

            bool e30 = CarSpecs.Current.Id == "e30";
            hipRest = e30 ? new Vector3(-0.37f, 0.42f, -0.16f) : new Vector3(-0.40f, 0.36f, -0.33f);
            neckRest = e30 ? new Vector3(-0.37f, 0.90f, -0.32f) : new Vector3(-0.40f, 0.84f, -0.46f);
            headRest = e30 ? new Vector3(-0.37f, 1.065f, -0.35f) : new Vector3(-0.40f, 0.995f, -0.455f);
            wheelCenter = e30 ? new Vector3(-0.33f, 0.81f, 0.305f) : new Vector3(-0.40f, 0.708f, 0.087f);
            wheelRadius = e30 ? 0.172f : 0.152f;
            wheelTilt = e30 ? 24f : 11f;
            lastGear = Car != null ? Car.Powertrain.Gear : 0;

            // MX-5: buzo azul y casco blanco. M3: buzo gris oscuro y casco blanco con franja azul
            suitMaterial = Paint(Pick(Suit, e30 ? new Color(0.11f, 0.12f, 0.14f) : new Color(0.05f, 0.10f, 0.30f)), 0.1f);
            accentMaterial = Paint(Pick(Accent, e30 ? new Color(0.02f, 0.16f, 0.55f) : new Color(0.75f, 0.05f, 0.05f)), 0.3f);
            helmetMaterial = Paint(Pick(Helmet, new Color(0.85f, 0.85f, 0.83f)), 0.75f);
            gloveMaterial = Paint(Pick(Gloves, e30 ? new Color(0.03f, 0.10f, 0.45f) : new Color(0.55f, 0.04f, 0.04f)), 0.2f);
            bootMaterial = Paint(Pick(Boots, new Color(0.04f, 0.04f, 0.045f)), 0.35f);
            visorMaterial = Paint(new Color(0.02f, 0.025f, 0.035f), 0.95f);
            Build();
            Pose();
        }

        private static Color Pick(Color chosen, Color standard) => chosen.maxColorComponent > 0f ? chosen : standard;

        private static Material Paint(Color color, float smoothness)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            return m;
        }

        private void Build()
        {
            var root = new GameObject("Driver").transform;
            root.SetParent(transform, false);

            Hips = Bone(root, "Hips");
            Hide(Part(Hips, "Mesh", Ellipsoid(new Vector3(0.17f, 0.11f, 0.13f)), suitMaterial));

            Spine = Bone(Hips, "Spine");
            float length = Vector3.Distance(hipRest, neckRest);
            Hide(Part(Spine, "Mesh", Loft(
                new Vector3(0f, 0.145f, 0.11f), new Vector3(0.15f * length, 0.15f, 0.105f),
                new Vector3(0.45f * length, 0.135f, 0.095f), new Vector3(0.75f * length, 0.17f, 0.115f),
                new Vector3(0.90f * length, 0.175f, 0.095f), new Vector3(length, 0.07f, 0.065f)), suitMaterial));
            Hide(Part(Spine, "Collar", Loft(new Vector3(length - 0.02f, 0.07f, 0.065f), new Vector3(length + 0.05f, 0.055f, 0.055f)), accentMaterial));

            Head = Bone(Spine, "Head");
            var radius = new Vector3(0.122f, 0.130f, 0.142f);
            Hide(Part(Head, "Shell", Patch(radius, -180f, 180f, -42f, 90f), helmetMaterial));
            Hide(Part(Head, "Chin", Patch(radius, -80f, 80f, -64f, -42f), helmetMaterial));
            Hide(Part(Head, "Visor", Patch(radius * 1.015f, -68f, 68f, -10f, 20f), visorMaterial));
            Hide(Part(Head, "Stripe", Patch(radius * 1.012f, -11f, 11f, 24f, 90f), accentMaterial));
            Hide(Part(Head, "StripeBack", Patch(radius * 1.012f, 169f, 191f, -10f, 90f), accentMaterial));
            Hide(Part(Head, "Neck", Loft(new Vector3(-0.02f, 0.05f, 0.05f), new Vector3(0.02f, 0.055f, 0.055f)), suitMaterial))
                .transform.SetLocalPositionAndRotation(new Vector3(0f, -0.11f, 0f), Quaternion.Euler(-90f, 0f, 0f));

            for (int i = 0; i < 2; i++)
            {
                string s = i == 0 ? "_L" : "_R";
                upperArm[i] = Limb(Spine, "UpperArm" + s, UpperArm, 0.058f, 0.042f, suitMaterial);
                lowerArm[i] = Limb(upperArm[i], "LowerArm" + s, LowerArm, 0.043f, 0.030f, suitMaterial);
                hand[i] = Bone(lowerArm[i], "Hand" + s);
                Part(hand[i], "Cuff", Loft(new Vector3(-0.04f, 0.033f, 0.033f), new Vector3(0.01f, 0.031f, 0.028f)), accentMaterial);
                Part(hand[i], "Palm", Loft(new Vector3(0f, 0.030f, 0.022f), new Vector3(0.04f, 0.045f, 0.028f),
                    new Vector3(0.09f, 0.040f, 0.024f), new Vector3(0.11f, 0.02f, 0.015f)), gloveMaterial);
                Part(hand[i], "Thumb", Loft(new Vector3(0f, 0.016f, 0.016f), new Vector3(0.055f, 0.012f, 0.012f)), gloveMaterial)
                    .transform.SetLocalPositionAndRotation(new Vector3(i == 0 ? 0.03f : -0.03f, 0.01f, 0.03f),
                        Quaternion.Euler(0f, i == 0 ? 30f : -30f, 0f));

                upperLeg[i] = Limb(Hips, "UpperLeg" + s, Thigh, 0.082f, 0.055f, suitMaterial);
                lowerLeg[i] = Limb(upperLeg[i], "LowerLeg" + s, Shin, 0.056f, 0.040f, suitMaterial);
                foot[i] = Bone(lowerLeg[i], "Foot" + s);
                Part(foot[i], "Boot", Loft(new Vector3(-0.05f, 0.040f, 0.045f), new Vector3(0.03f, 0.052f, 0.050f),
                    new Vector3(0.14f, 0.048f, 0.032f), new Vector3(0.19f, 0.03f, 0.018f)), bootMaterial);
            }
            HandL = hand[0];
            HandR = hand[1];
        }

        private static Transform Bone(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        /// <summary>Hueso con su segmento de miembro a lo largo de +Z, redondeado en las dos puntas.</summary>
        private static Transform Limb(Transform parent, string name, float length, float r0, float r1, Material material)
        {
            Transform bone = Bone(parent, name);
            Part(bone, "Mesh", Loft(
                new Vector3(-r0 * 0.8f, r0 * 0.4f, r0 * 0.4f), new Vector3(0f, r0, r0),
                new Vector3(length * 0.45f, (r0 + r1) * 0.53f, (r0 + r1) * 0.53f),
                new Vector3(length, r1, r1), new Vector3(length + r1 * 0.8f, r1 * 0.4f, r1 * 0.4f)), material);
            return bone;
        }

        private static GameObject Part(Transform parent, string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        private GameObject Hide(GameObject go)
        {
            hiddenInside.Add(go.GetComponent<Renderer>());
            return go;
        }

        /// <summary>Tubo de secciones elípticas; cada anillo es (posición en Z, semiancho en X, semialto en Y).</summary>
        private static Mesh Loft(params Vector3[] rings)
        {
            const int Sides = 14;
            var vertices = new Vector3[rings.Length * (Sides + 1) + 2];
            var triangles = new List<int>();
            for (int r = 0; r < rings.Length; r++)
                for (int i = 0; i <= Sides; i++)
                {
                    float a = i * 2f * Mathf.PI / Sides;
                    vertices[r * (Sides + 1) + i] = new Vector3(Mathf.Cos(a) * rings[r].y, Mathf.Sin(a) * rings[r].z, rings[r].x);
                }
            int first = rings.Length * (Sides + 1), last = first + 1;
            vertices[first] = new Vector3(0f, 0f, rings[0].x);
            vertices[last] = new Vector3(0f, 0f, rings[rings.Length - 1].x);
            for (int r = 0; r < rings.Length - 1; r++)
                for (int i = 0; i < Sides; i++)
                {
                    int a = r * (Sides + 1) + i, b = a + Sides + 1;
                    triangles.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
                }
            int top = (rings.Length - 1) * (Sides + 1);
            for (int i = 0; i < Sides; i++)
            {
                triangles.AddRange(new[] { first, i + 1, i });
                triangles.AddRange(new[] { last, top + i, top + i + 1 });
            }
            return Finish(vertices, triangles);
        }

        /// <summary>Trozo de elipsoide entre dos azimuts (0 = adelante) y dos elevaciones, en grados.</summary>
        private static Mesh Patch(Vector3 radius, float azimuthFrom, float azimuthTo, float elevationFrom, float elevationTo)
        {
            const int Columns = 24, Rows = 14;
            var vertices = new Vector3[(Columns + 1) * (Rows + 1)];
            var triangles = new List<int>();
            for (int r = 0; r <= Rows; r++)
                for (int c = 0; c <= Columns; c++)
                {
                    float az = Mathf.Lerp(azimuthFrom, azimuthTo, c / (float)Columns) * Mathf.Deg2Rad;
                    float el = Mathf.Lerp(elevationFrom, elevationTo, r / (float)Rows) * Mathf.Deg2Rad;
                    var dir = new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el));
                    vertices[r * (Columns + 1) + c] = Vector3.Scale(dir, radius);
                }
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Columns; c++)
                {
                    int a = r * (Columns + 1) + c, b = a + Columns + 1;
                    triangles.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
                }
            return Finish(vertices, triangles);
        }

        private static Mesh Ellipsoid(Vector3 radius) => Patch(radius, -180f, 180f, -90f, 90f);

        private static Mesh Finish(Vector3[] vertices, List<int> triangles)
        {
            var mesh = new Mesh { vertices = vertices };
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void LateUpdate()
        {
            if (Hips == null) return;
            Pose();

            if (rig == null && Camera.main != null) rig = Camera.main.GetComponent<CameraRig>();
            bool inside = rig != null && rig.IsInside && !LapReplay.Active && !HotLaps.UI.PhotoMode.Active;
            foreach (Renderer r in hiddenInside) r.enabled = !inside;
        }

        /// <summary>Todo se calcula en el espacio del auto y se pasa a mundo al final.</summary>
        private void Pose()
        {
            Vector3 offset = head != null ? head.Offset : Vector3.zero;
            Quaternion look = head != null ? head.Rotation : Quaternion.identity;

            // El torso acompaña la mitad del corrimiento de la cabeza
            Vector3 neck = neckRest + offset * 0.6f;
            Place(Hips, hipRest, Quaternion.identity);
            Place(Spine, hipRest, Quaternion.LookRotation(neck - hipRest, Vector3.forward));
            Place(Head, headRest + offset, look);

            UpdateShift();
            float degrees = Car != null && Car.WheelSettings != null
                ? Car.SteerAngle * Mathf.Rad2Deg * SteeringFeel.SteeringRatio(Car.WheelSettings.totalDegrees) : 0f;
            degrees = Mathf.Clamp(degrees, -MaxWheelHand, MaxWheelHand);

            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Vector3 shoulder = neck + new Vector3(side * ShoulderHalf, -0.06f, 0.01f);

                // Punto del aro a las 9 y 3, girado con el volante (ángulo desde arriba, horario visto por el piloto)
                float a = (side * 90f + degrees) * Mathf.Deg2Rad;
                var up = new Vector3(0f, Mathf.Cos(wheelTilt * Mathf.Deg2Rad), Mathf.Sin(wheelTilt * Mathf.Deg2Rad));
                Vector3 grip = wheelCenter + wheelRadius * (Vector3.right * Mathf.Sin(a) + up * Mathf.Cos(a));
                Vector3 thumb = Vector3.right * Mathf.Cos(a) - up * Mathf.Sin(a);   // tangente del aro
                if (i == 0) thumb = -thumb;
                if (i == 1 && shiftBlend > 0f && interior != null && interior.LeverKnob != null)
                {
                    float w = Mathf.SmoothStep(0f, 1f, shiftBlend);
                    grip = Vector3.Lerp(grip, transform.InverseTransformPoint(interior.LeverKnob.position), w);
                    thumb = Vector3.Slerp(thumb, Vector3.forward, w);
                    shoulder += new Vector3(-0.02f, -0.02f, 0.07f) * w;   // el hombro acompaña para llegar
                }

                Vector3 wrist = grip + (shoulder - grip).normalized * HandReach;
                Vector3 elbow = SolveJoint(shoulder, ref wrist, UpperArm, LowerArm, new Vector3(side * 0.7f, -1f, 0f));
                Place(upperArm[i], shoulder, Quaternion.LookRotation(elbow - shoulder, Vector3.up));
                Place(lowerArm[i], elbow, Quaternion.LookRotation(wrist - elbow, Vector3.up));
                Place(hand[i], wrist, Quaternion.LookRotation(grip - wrist, thumb));

                Vector3 hip = hipRest + new Vector3(side * 0.10f, 0f, 0.03f);
                Vector3 ankle = AnkleTarget(i);
                Vector3 knee = SolveJoint(hip, ref ankle, Thigh, Shin, new Vector3(side * 0.45f, 1f, 0f));
                Place(upperLeg[i], hip, Quaternion.LookRotation(knee - hip, Vector3.up));
                Place(lowerLeg[i], knee, Quaternion.LookRotation(ankle - knee, Vector3.forward));
                Place(foot[i], ankle, Quaternion.Euler(-40f, 0f, 0f));
            }
        }

        private void UpdateShift()
        {
            if (Car == null) return;
            if (Car.Powertrain.Gear != lastGear)
            {
                lastGear = Car.Powertrain.Gear;
                shiftTimer = ShiftHold;
            }
            shiftTimer = Mathf.Max(0f, shiftTimer - Time.deltaTime);
            shiftBlend = Mathf.MoveTowards(shiftBlend, shiftTimer > 0f ? 1f : 0f, Time.deltaTime / ShiftMove);
        }

        /// <summary>Izquierdo: al embrague cuando se pisa. Derecho: al freno si se frena, si no al acelerador.</summary>
        private Vector3 AnkleTarget(int i)
        {
            Transform pedal = null;
            if (interior != null)
                pedal = i == 0 ? interior.ClutchPedal : Car != null && Car.BrakePedal > 0.05f ? interior.BrakePedal : interior.ThrottlePedal;
            if (pedal == null) return hipRest + new Vector3(i == 0 ? -0.12f : 0.08f, 0.05f, 0.75f);
            Vector3 target = transform.InverseTransformPoint(pedal.position) + new Vector3(0f, -0.09f, -0.10f);
            float pressed = Mathf.Clamp01(-Mathf.DeltaAngle(0f, pedal.localEulerAngles.x) / 16f);
            target += new Vector3(0f, 0f, 0.04f) * pressed;   // el pie acompaña al pedal hundido
            return target;
        }

        private void Place(Transform bone, Vector3 position, Quaternion rotation)
            => bone.SetPositionAndRotation(transform.TransformPoint(position), transform.rotation * rotation);
    }
}
