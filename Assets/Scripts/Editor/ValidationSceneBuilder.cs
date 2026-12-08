using HotLaps.Track;
using HotLaps.UI;
using HotLaps.Vehicle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace HotLaps.EditorTools
{
    /// <summary>
    /// HotLaps/Construir escena de validación: recta de asfalto de 8 km, el auto del juego, HUD y el panel de validación.
    /// Rehace la escena desde cero cada vez, así nunca duplica objetos.
    /// </summary>
    public static class ValidationSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Validation.unity";
        public const float StraightLength = 8000f;   // m: 120 s a fondo recorren unos 5,5 km
        public const float StraightWidth = 12f;      // m

        [MenuItem("HotLaps/Construir escena de validación")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;

            // Recta: la cara superior queda en y = 0, de z = −500 a z = 7500 (el auto arranca en z = −450).
            float start = -500f;
            GameObject road = GameObject.CreatePrimitive(PrimitiveType.Cube);
            road.name = "Straight";
            road.transform.position = new Vector3(0f, -0.5f, start + StraightLength * 0.5f);
            road.transform.localScale = new Vector3(StraightWidth, 1f, StraightLength);
            road.GetComponent<Renderer>().sharedMaterial = TestSceneBuilder.GetMaterial("Asphalt", new Color(0.25f, 0.25f, 0.27f));
            road.AddComponent<Surface>().Type = SurfaceType.Asphalt;

            // Pasto a los costados, solo visual (sin collider).
            Material grass = TestSceneBuilder.GetMaterial("Grass", new Color(0.22f, 0.45f, 0.18f));
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.name = side < 0 ? "GrassLeft" : "GrassRight";
                Object.DestroyImmediate(g.GetComponent<Collider>());
                g.transform.position = new Vector3(side * (StraightWidth * 0.5f + 100f), -0.51f, start + StraightLength * 0.5f);
                g.transform.localScale = new Vector3(200f, 1f, StraightLength);
                g.GetComponent<Renderer>().sharedMaterial = grass;
            }

            // Marcas cada 500 m para ver avanzar el auto.
            Material line = TestSceneBuilder.GetMaterial("Line", Color.white);
            var marks = new GameObject("Marks").transform;
            for (float z = start + 50f; z < start + StraightLength; z += 500f)
            {
                GameObject m = GameObject.CreatePrimitive(PrimitiveType.Cube);
                m.name = "Mark";
                Object.DestroyImmediate(m.GetComponent<Collider>());
                m.transform.SetParent(marks, false);
                m.transform.position = new Vector3(0f, 0.005f, z);
                m.transform.localScale = new Vector3(StraightWidth, 0.01f, 0.5f);
                m.GetComponent<Renderer>().sharedMaterial = line;
            }

            Vector3 spawn = new Vector3(0f, 0f, start + 50f);
            CarController car = CarController.CreatePrimitiveCar(spawn, Quaternion.identity,
                TestSceneBuilder.GetMaterial("CarBody", new Color(0.75f, 0.08f, 0.08f)),
                TestSceneBuilder.GetMaterial("CarWheel", new Color(0.08f, 0.08f, 0.08f)),
                TestSceneBuilder.GetFrictionlessPhysicsMaterial());

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 3000f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = spawn + new Vector3(0f, 2f, -6f);
            camGo.AddComponent<CameraRig>().Target = car;

            var hudGo = new GameObject("HUD");
            hudGo.AddComponent<UIDocument>().panelSettings = TestSceneBuilder.GetPanelSettings();
            hudGo.AddComponent<CarHud>().Car = car;

            var runGo = new GameObject("Validation");
            ValidationRun run = runGo.AddComponent<ValidationRun>();
            run.Car = car;
            var doc = runGo.AddComponent<UIDocument>();
            doc.panelSettings = TestSceneBuilder.GetPanelSettings();
            doc.sortingOrder = 1;
            runGo.AddComponent<ValidationScreen>().Run = run;

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"Escena de validación guardada en {ScenePath}");
        }
    }
}
