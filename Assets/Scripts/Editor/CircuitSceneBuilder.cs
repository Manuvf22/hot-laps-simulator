using System.Collections.Generic;
using HotLaps.Logging;
using HotLaps.Track;
using HotLaps.UI;
using HotLaps.Vehicle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Splines;
using UnityEngine.UIElements;

namespace HotLaps.EditorTools
{
    /// <summary>
    /// HotLaps/Construir circuito: arma Assets/Scenes/Circuit.unity desde cero (R5).
    /// Rehace la escena y regenera las mallas cada vez, así nunca duplica objetos.
    /// </summary>
    public static class CircuitSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Circuit.unity";
        private const string MeshFolder = "Assets/Track";

        [MenuItem("HotLaps/Construir circuito")]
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

            TrackLayout layout = TrackLayout.Default;
            TrackPath path = TrackPath.FromLayout(layout);

            // El spline queda en la escena para verlo y editarlo con las herramientas de Splines (solo referencia).
            var splineGo = new GameObject("TrackSpline");
            splineGo.AddComponent<SplineContainer>().Spline = layout.BuildSpline();

            var materials = new TrackMaterials
            {
                Asphalt = TestSceneBuilder.GetMaterial("Asphalt", new Color(0.25f, 0.25f, 0.27f)),
                CurbRed = TestSceneBuilder.GetMaterial("CurbRed", new Color(0.8f, 0.05f, 0.05f)),
                CurbWhite = TestSceneBuilder.GetMaterial("CurbWhite", new Color(0.95f, 0.95f, 0.95f)),
                Dirt = TestSceneBuilder.GetMaterial("Dirt", new Color(0.55f, 0.42f, 0.28f)),
                Grass = TestSceneBuilder.GetMaterial("Grass", new Color(0.22f, 0.45f, 0.18f)),
                Barrier = TestSceneBuilder.GetMaterial("Barrier", new Color(0.85f, 0.85f, 0.2f)),
                Line = TestSceneBuilder.GetMaterial("Line", Color.white),
                SplitLine = TestSceneBuilder.GetMaterial("SplitLine", new Color(1f, 0.8f, 0.1f)),
            };
            var trackRoot = new GameObject("Track").transform;
            List<Mesh> meshes = TrackBuilder.Build(trackRoot, layout, path, materials);
            SaveMeshes(meshes);

            (Vector3 spawn, Quaternion rotation) = TrackSession.StartPose(path, 60f);
            CarController car = CarController.CreatePrimitiveCar(spawn, rotation,
                TestSceneBuilder.GetMaterial("CarBody", new Color(0.75f, 0.08f, 0.08f)),
                TestSceneBuilder.GetMaterial("CarWheel", new Color(0.08f, 0.08f, 0.08f)),
                TestSceneBuilder.GetFrictionlessPhysicsMaterial());

            var sessionGo = new GameObject("TrackSession");
            TrackSession session = sessionGo.AddComponent<TrackSession>();
            session.Car = car;
            SessionLogger logger = sessionGo.AddComponent<SessionLogger>();
            logger.Car = car;
            logger.Session = session;

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.3f;   // m: con 0,05 la precisión de profundidad lejos no alcanza y el piso parpadea
            cam.farClipPlane = 3000f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = spawn - rotation * Vector3.forward * 6f + Vector3.up * 2f;
            camGo.AddComponent<CameraRig>().Target = car;

            TestSceneBuilder.AddUi(car);
            SetupPanel setupPanel = Object.FindFirstObjectByType<SetupPanel>();
            setupPanel.Logger = logger;

            var resultsGo = new GameObject("Results");
            var resultsDoc = resultsGo.AddComponent<UIDocument>();
            resultsDoc.panelSettings = TestSceneBuilder.GetPanelSettings();
            resultsDoc.sortingOrder = 2;
            ResultsScreen results = resultsGo.AddComponent<ResultsScreen>();
            results.Logger = logger;
            setupPanel.Results = results;

            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"Circuito guardado en {ScenePath}: {path.Length:F0} m");
        }

        /// <summary>Guarda las mallas como assets (las reemplaza si ya estaban) para que la escena no las lleve adentro.</summary>
        private static void SaveMeshes(List<Mesh> meshes)
        {
            if (!AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.CreateFolder("Assets", "Track");
            foreach (Mesh mesh in meshes)
            {
                string meshPath = $"{MeshFolder}/{mesh.name}.asset";
                AssetDatabase.DeleteAsset(meshPath);
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
