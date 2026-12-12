using HotLaps.Physics;
using HotLaps.Track;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HotLaps.Vehicle
{
    /// <summary>
    /// Espejos (D12): una lámina sobre cada vidrio del modelo muestra lo que filma una cámara chica mirando atrás,
    /// actualizada cada 2 cuadros. V prende un espejo virtual arriba al centro en las cámaras exteriores.
    /// En calidad Baja quedan apagados.
    /// </summary>
    public sealed class CarMirrors : MonoBehaviour
    {
        private struct Spec
        {
            public string Name;
            public Vector3 Position;   // centro del vidrio en el espacio del auto (m)
            public Vector2 Size;       // ancho y alto (m)
            public float Yaw;          // grados que la cámara mira hacia afuera respecto de "derecho atrás"
            public float Fov;          // campo de visión vertical de la cámara (grados)
            public bool Housing;       // el modelo no trae carcasa: se dibuja una
        }

        // Medidas tomadas sobre las mallas de cada modelo
        private static readonly Spec[] Mx5 =
        {
            new Spec { Name = "MirrorLeft", Position = new Vector3(-0.811f, 0.832f, 0.004f), Size = new Vector2(0.148f, 0.074f), Yaw = 8f, Fov = 20f },
            new Spec { Name = "MirrorRight", Position = new Vector3(0.811f, 0.832f, 0.004f), Size = new Vector2(0.148f, 0.074f), Yaw = -8f, Fov = 20f },
            new Spec { Name = "MirrorInterior", Position = new Vector3(0f, 1.065f, 0.040f), Size = new Vector2(0.21f, 0.065f), Fov = 14f, Housing = true },
        };
        private static readonly Spec[] E30 =
        {
            new Spec { Name = "MirrorLeft", Position = new Vector3(-0.815f, 0.952f, 0.370f), Size = new Vector2(0.112f, 0.090f), Yaw = 8f, Fov = 22f },
            new Spec { Name = "MirrorRight", Position = new Vector3(0.815f, 0.952f, 0.370f), Size = new Vector2(0.112f, 0.090f), Yaw = -8f, Fov = 22f },
            new Spec { Name = "MirrorInterior", Position = new Vector3(0f, 1.162f, 0.228f), Size = new Vector2(0.205f, 0.068f), Fov = 14f },
        };

        private const int OutsideFrames = 8;   // con cámara exterior los espejos casi no se ven: se refrescan menos

        public CarController Car;
        /// <summary>Espejo virtual prendido (V).</summary>
        public bool VirtualOn { get; private set; }
        /// <summary>Imagen del espejo virtual, o null si no hay que mostrarlo (cámara interior, calidad Baja o apagado).</summary>
        public RenderTexture VirtualTexture => virtualVisible ? virtualCamera.targetTexture : null;

        private Camera[] cameras;
        private GameObject[] glasses;
        private Camera virtualCamera;
        private bool virtualVisible;
        private CameraRig rig;

        private void Start()
        {
            if (Car == null) Car = GetComponent<CarController>();
            Spec[] specs = CarSpecs.Current.Id == "e30" ? E30 : Mx5;
            cameras = new Camera[specs.Length];
            glasses = new GameObject[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                Spec s = specs[i];
                var texture = new RenderTexture(Mathf.RoundToInt(180f * s.Size.x / s.Size.y), 180, 16) { name = s.Name };
                cameras[i] = CreateCamera(s.Name + "Camera", s.Position + Vector3.back * 0.02f, s.Yaw, s.Fov, texture);
                glasses[i] = CreateGlass(s, texture);
            }
            var wide = new RenderTexture(512, 128, 16) { name = "VirtualMirror" };
            virtualCamera = CreateCamera("VirtualMirrorCamera", new Vector3(0f, 1.35f, -1.9f), 0f, 18f, wide);
        }

        private Camera CreateCamera(string name, Vector3 position, float yaw, float fov, RenderTexture target)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, 180f + yaw, 0f);
            var cam = go.AddComponent<Camera>();
            cam.targetTexture = target;
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 600f;
            cam.enabled = false;
            UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
            data.renderShadows = false;
            data.renderPostProcessing = false;
            return cam;
        }

        private GameObject CreateGlass(Spec spec, Texture texture)
        {
            var glass = new GameObject(spec.Name);
            glass.transform.SetParent(transform, false);
            glass.transform.localPosition = spec.Position;
            glass.AddComponent<MeshFilter>().sharedMesh = RoundedPlate(spec.Size);
            var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            material.SetTexture("_BaseMap", texture);
            var r = glass.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;

            if (spec.Housing)
            {
                var black = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                black.SetColor("_BaseColor", new Color(0.02f, 0.02f, 0.02f));
                AddBox(glass.transform, black, new Vector3(0f, 0f, 0.016f), new Vector3(spec.Size.x + 0.016f, spec.Size.y + 0.014f, 0.028f));
                AddBox(glass.transform, black, new Vector3(0f, spec.Size.y * 0.5f + 0.022f, 0.02f), new Vector3(0.016f, 0.045f, 0.016f));
            }
            return glass;
        }

        private static void AddBox(Transform parent, Material material, Vector3 position, Vector3 size)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(box.GetComponent<Collider>());
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = size;
            box.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        /// <summary>Rectángulo de esquinas redondeadas que mira hacia atrás (−Z), con la imagen espejada.</summary>
        private static Mesh RoundedPlate(Vector2 size)
        {
            const int perCorner = 5;
            float radius = Mathf.Min(size.x, size.y) * 0.28f;
            var vertices = new Vector3[4 * perCorner + 1];
            var uv = new Vector2[vertices.Length];
            for (int c = 0; c < 4; c++)
            {
                // Esquinas en sentido antihorario visto desde +Z: arriba derecha, arriba izquierda, abajo izquierda, abajo derecha
                float sx = c == 0 || c == 3 ? 1f : -1f, sy = c < 2 ? 1f : -1f;
                var center = new Vector3(sx * (size.x * 0.5f - radius), sy * (size.y * 0.5f - radius), 0f);
                for (int k = 0; k < perCorner; k++)
                {
                    float a = (c * 90f + 90f * k / (perCorner - 1)) * Mathf.Deg2Rad;
                    vertices[1 + c * perCorner + k] = center + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius;
                }
            }
            // La lámina se mira desde −Z (desde atrás del vidrio hacia adelante): u crece con +x, al revés que la cámara
            for (int i = 0; i < vertices.Length; i++)
                uv[i] = new Vector2(0.5f - vertices[i].x / size.x, 0.5f + vertices[i].y / size.y);
            int n = vertices.Length - 1;
            var triangles = new int[n * 3];
            for (int i = 0; i < n; i++)
            {
                triangles[3 * i] = 0;
                triangles[3 * i + 1] = 1 + (i + 1) % n;   // horario visto desde −Z: cara del frente
                triangles[3 * i + 2] = 1 + i;
            }
            var mesh = new Mesh { name = "Mirror", vertices = vertices, uv = uv, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.vKey.wasPressedThisFrame && Time.timeScale > 0f) VirtualOn = !VirtualOn;
        }

        private void LateUpdate()
        {
            if (rig == null && Camera.main != null) rig = Camera.main.GetComponent<CameraRig>();
            bool on = GameSettings.Quality > 0 && !LapReplay.Active;
            bool inside = rig != null && rig.IsInside;
            int interval = inside ? 2 : OutsideFrames;
            for (int i = 0; i < cameras.Length; i++)
            {
                if (glasses[i].activeSelf != on) glasses[i].SetActive(on);
                // Escalonadas: no filman todas en el mismo cuadro
                cameras[i].enabled = on && (Time.frameCount + i) % interval == 0;
            }
            virtualVisible = on && VirtualOn && !inside;
            virtualCamera.enabled = virtualVisible && Time.frameCount % 2 == 0;
        }

        private void OnDestroy()
        {
            if (cameras == null) return;
            foreach (Camera cam in cameras) if (cam != null && cam.targetTexture != null) cam.targetTexture.Release();
            if (virtualCamera != null && virtualCamera.targetTexture != null) virtualCamera.targetTexture.Release();
        }
    }
}
