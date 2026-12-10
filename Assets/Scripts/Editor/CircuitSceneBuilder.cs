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
    /// HotLaps/Construir Laguna Seca: lo mismo con el circuito extra en Assets/Scenes/LagunaSeca.unity.
    /// Rehace la escena y regenera las mallas cada vez, así nunca duplica objetos.
    /// </summary>
    public static class CircuitSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Circuit.unity";
        public const string LagunaScenePath = "Assets/Scenes/LagunaSeca.unity";

        [MenuItem("HotLaps/Construir circuito")]
        public static void Build() => Build(TrackCatalog.Own, ScenePath, "Assets/Track");

        [MenuItem("HotLaps/Construir Laguna Seca")]
        public static void BuildLagunaSeca()
        {
            Build(TrackCatalog.Get(TrackCatalog.LagunaSecaId), LagunaScenePath, "Assets/Track/LagunaSeca");
            // Que entre en el build sin depender de volver a armar el menú.
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!scenes.Exists(s => s.path == LagunaScenePath)) scenes.Add(new EditorBuildSettingsScene(LagunaScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        public static void Build(TrackDefinition def, string scenePath, string meshFolder)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            bool own = def.Id == TrackCatalog.OwnId;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.shadows = LightShadows.Soft;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;

            TrackPath path = def.Path;

            // El spline queda en la escena para verlo y editarlo con las herramientas de Splines (solo referencia).
            if (def.Spline != null)
            {
                var splineGo = new GameObject("TrackSpline");
                splineGo.AddComponent<SplineContainer>().Spline = def.Spline;
            }

            CircuitDecoration.ConfigureImports();
            CircuitDecoration.SetSky();
            Material grass = own ? CircuitDecoration.GrassMaterial() : LagunaEnvironment.GroundMaterial();
            var materials = new TrackMaterials
            {
                Asphalt = CircuitDecoration.AsphaltMaterial(def.Width),
                CurbRed = TestSceneBuilder.GetMaterial("CurbRed", new Color(0.8f, 0.05f, 0.05f)),
                CurbWhite = TestSceneBuilder.GetMaterial("CurbWhite", new Color(0.95f, 0.95f, 0.95f)),
                Dirt = CircuitDecoration.DirtMaterial(),
                Grass = grass,
                Barrier = own ? CircuitDecoration.BarrierMaterial() : LagunaEnvironment.Concrete(),
                Line = TestSceneBuilder.GetMaterial("Line", Color.white),
                SplitLine = TestSceneBuilder.GetMaterial("SplitLine", new Color(1f, 0.8f, 0.1f)),
            };
            var trackRoot = new GameObject("Track").transform;
            // Laguna Seca trae su propio relieve (USGS 3DEP): sin el terreno base aproximado de TrackBuilder.
            List<Mesh> meshes = TrackBuilder.Build(trackRoot, def, path, materials, baseTerrain: own);
            if (own)
            {
                meshes.Add(CircuitDecoration.FarGround(trackRoot, path, CircuitDecoration.GrassWorldMaterial()));
                meshes.AddRange(CircuitSigns.Build(def, path, null, null));
                SaveMeshes(meshes, meshFolder);
                CircuitDecoration.TileGrass(trackRoot, grass);
                CircuitDecoration.Place(path);
            }
            else
            {
                meshes.Add(CircuitDecoration.FarGround(trackRoot, path, LagunaEnvironment.FarMaterial(), LagunaEnvironment.LowestGround()));
                meshes.AddRange(LagunaEnvironment.Build(def, path, grass));
                BrandingSwitch branding = Object.FindFirstObjectByType<BrandingSwitch>();
                meshes.AddRange(CircuitSigns.Build(def, path, branding.transform, branding.Real));
                branding.Apply();
                SaveMeshes(meshes, meshFolder);
                // Bruma lejana: la grilla de relieve termina a ~1,3 km y así el borde no se nota.
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogStartDistance = 600f;
                RenderSettings.fogEndDistance = 3200f;
                RenderSettings.fogColor = new Color(0.74f, 0.80f, 0.87f);
            }

            (Vector3 spawn, Quaternion rotation) = TrackSession.StartPose(path, def.FinishDistance, 60f);
            CarController car = TestSceneBuilder.CreateCar(spawn, rotation);
            car.TireTemperature = true;

            var sessionGo = new GameObject("TrackSession");
            TrackSession session = sessionGo.AddComponent<TrackSession>();
            session.TrackId = def.Id;
            session.Car = car;
            SessionLogger logger = sessionGo.AddComponent<SessionLogger>();
            logger.Car = car;
            logger.Session = session;
            GhostCar ghost = sessionGo.AddComponent<GhostCar>();
            ghost.Car = car;
            ghost.Session = session;
            LapHistoryRecorder history = sessionGo.AddComponent<LapHistoryRecorder>();
            history.Car = car;
            history.Session = session;
            AutopilotDriver autopilot = sessionGo.AddComponent<AutopilotDriver>();   // F9: piloto de depuración
            autopilot.Car = car;
            autopilot.Session = session;
            WeatherEffects weather = sessionGo.AddComponent<WeatherEffects>();
            weather.Car = car;
            weather.Sun = light;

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

            var replayGo = new GameObject("Replay");
            var replayDoc = replayGo.AddComponent<UIDocument>();
            replayDoc.panelSettings = TestSceneBuilder.GetPanelSettings();
            replayDoc.sortingOrder = 3;
            LapReplay replay = replayGo.AddComponent<LapReplay>();
            replay.Car = car;
            replay.Ghost = ghost;
            replay.Session = session;

            EditorSceneManager.SaveScene(scene, scenePath);
            Debug.Log($"{def.Name} guardado en {scenePath}: {path.Length:F0} m");
        }

        /// <summary>Guarda las mallas como assets (las reemplaza si ya estaban) para que la escena no las lleve adentro.</summary>
        private static void SaveMeshes(List<Mesh> meshes, string meshFolder)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Track")) AssetDatabase.CreateFolder("Assets", "Track");
            if (!AssetDatabase.IsValidFolder(meshFolder))
                AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(meshFolder).Replace('\\', '/'), System.IO.Path.GetFileName(meshFolder));
            foreach (Mesh mesh in meshes)
            {
                string meshPath = $"{meshFolder}/{mesh.name}.asset";
                AssetDatabase.DeleteAsset(meshPath);
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
