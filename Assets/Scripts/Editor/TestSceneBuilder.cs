using HotLaps.Track;
using HotLaps.Vehicle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace HotLaps.EditorTools
{
    /// <summary>
    /// HotLaps/Construir escena de prueba: plano de 1 km con rampa del 10 % y franja de pasto.
    /// Rehace la escena desde cero cada vez, así nunca duplica objetos.
    /// </summary>
    public static class TestSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/TestDrive.unity";
        private const string MaterialFolder = "Assets/Materials";

        [MenuItem("HotLaps/Construir escena de prueba")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Material asphalt = GetMaterial("Asphalt", new Color(0.25f, 0.25f, 0.27f));
            Material grass = GetMaterial("Grass", new Color(0.22f, 0.45f, 0.18f));
            Material ramp = GetMaterial("Ramp", new Color(0.45f, 0.42f, 0.38f));
            Material carBody = GetMaterial("CarBody", new Color(0.75f, 0.08f, 0.08f));
            Material carWheel = GetMaterial("CarWheel", new Color(0.08f, 0.08f, 0.08f));
            PhysicsMaterial bodyPhysics = GetFrictionlessPhysicsMaterial();

            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;

            // Plano de 1 km × 1 km (Plane de Unity mide 10 m).
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.localScale = new Vector3(100f, 1f, 100f);
            ground.GetComponent<Renderer>().sharedMaterial = asphalt;
            ground.AddComponent<Surface>().Type = SurfaceType.Asphalt;

            // Franja de pasto de 20 m de ancho a lo largo de todo el plano.
            GameObject strip = Box("GrassStrip", new Vector3(25f, 0.005f, 0f), Quaternion.identity,
                new Vector3(20f, 0.01f, 1000f), grass);
            strip.AddComponent<Surface>().Type = SurfaceType.Grass;

            BuildRamp(new Vector3(-30f, 0f, 40f), ramp);

            Vector3 spawn = new Vector3(0f, 0f, -20f);
            CarController car = CarController.CreatePrimitiveCar(spawn, Quaternion.identity, carBody, carWheel, bodyPhysics);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 2000f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = spawn + new Vector3(0f, 2f, -6f);
            camGo.AddComponent<CameraRig>().Target = car;

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"Escena de prueba guardada en {ScenePath}");
        }

        /// <summary>Rampa del 10 %: subida de 60 m, meseta de 20 m y bajada de 60 m (6 m de alto).</summary>
        private static void BuildRamp(Vector3 start, Material material)
        {
            const float length = 60f, width = 10f, thickness = 1f, flat = 20f;
            float angle = Mathf.Atan(0.10f) * Mathf.Rad2Deg;
            float height = length * 0.10f;
            float slopeLength = Mathf.Sqrt(length * length + height * height);

            var parent = new GameObject("Ramp10").transform;
            parent.position = start;

            // El centro de la cara superior queda a mitad de altura; la caja se baja medio espesor sobre su normal.
            Quaternion up = Quaternion.Euler(-angle, 0f, 0f);
            Vector3 upCenter = new Vector3(0f, height * 0.5f, length * 0.5f) - up * Vector3.up * (thickness * 0.5f);
            Box("RampUp", start + upCenter, up, new Vector3(width, thickness, slopeLength), material).transform.SetParent(parent, true);

            Vector3 flatCenter = new Vector3(0f, height - thickness * 0.5f, length + flat * 0.5f);
            Box("RampTop", start + flatCenter, Quaternion.identity, new Vector3(width, thickness, flat), material).transform.SetParent(parent, true);

            Quaternion down = Quaternion.Euler(angle, 0f, 0f);
            Vector3 downCenter = new Vector3(0f, height * 0.5f, length * 1.5f + flat) - down * Vector3.up * (thickness * 0.5f);
            Box("RampDown", start + downCenter, down, new Vector3(width, thickness, slopeLength), material).transform.SetParent(parent, true);
        }

        private static GameObject Box(string name, Vector3 position, Quaternion rotation, Vector3 size, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        private static Material GetMaterial(string name, Color color)
        {
            EnsureFolder();
            string path = $"{MaterialFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static PhysicsMaterial GetFrictionlessPhysicsMaterial()
        {
            EnsureFolder();
            string path = $"{MaterialFolder}/CarBody.physicMaterial";
            var material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (material == null)
            {
                material = CarController.CreateFrictionlessMaterial();
                AssetDatabase.CreateAsset(material, path);
            }
            return material;
        }

        private static void EnsureFolder()
        {
            if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets", "Materials");
        }
    }
}
