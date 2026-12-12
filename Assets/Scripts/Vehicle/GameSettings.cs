using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HotLaps.Vehicle
{
    /// <summary>Opciones del jugador (Fase 9d), guardadas en PlayerPrefs. Se aplican al arrancar el juego.</summary>
    public static class GameSettings
    {
        private const string VolumeKey = "HotLaps.EngineVolume";
        private const string SteerKey = "HotLaps.SteerSensitivity";
        private const string MphKey = "HotLaps.UseMph";
        private const string QualityKey = "HotLaps.Quality";

        public const float KmhPerMph = 1.609344f;
        public const float MinFov = 55f, MaxFov = 95f, DefaultCockpitFov = 72f;   // grados verticales
        public const float SeatRange = 0.12f, SeatHeightRange = 0.08f;           // m

        /// <summary>Cuánto se mueve la cabeza con las G en la cabina: 0 apagado, 1 normal.</summary>
        public static float HeadMotion
        {
            get => PlayerPrefs.GetFloat("HotLaps.HeadMotion", 1f);
            set { PlayerPrefs.SetFloat("HotLaps.HeadMotion", Mathf.Clamp01(value)); PlayerPrefs.Save(); }
        }

        // Campo de visión y asiento se guardan por auto
        private static float PerCar(string key, float fallback) => PlayerPrefs.GetFloat($"HotLaps.{key}.{CarId}", fallback);
        private static void SetPerCar(string key, float value)
        {
            PlayerPrefs.SetFloat($"HotLaps.{key}.{CarId}", value);
            PlayerPrefs.Save();
        }

        public static float CockpitFov
        {
            get => PerCar("Fov", DefaultCockpitFov);
            set => SetPerCar("Fov", Mathf.Clamp(value, MinFov, MaxFov));
        }

        /// <summary>Corrimiento del ojo hacia adelante (m).</summary>
        public static float SeatForward
        {
            get => PerCar("SeatForward", 0f);
            set => SetPerCar("SeatForward", Mathf.Clamp(value, -SeatRange, SeatRange));
        }

        /// <summary>Corrimiento del ojo hacia arriba (m).</summary>
        public static float SeatHeight
        {
            get => PerCar("SeatHeight", 0f);
            set => SetPerCar("SeatHeight", Mathf.Clamp(value, -SeatHeightRange, SeatHeightRange));
        }

        /// <summary>Volumen del motor, 0..1.</summary>
        public static float EngineVolume
        {
            get => PlayerPrefs.GetFloat(VolumeKey, 0.5f);
            set { PlayerPrefs.SetFloat(VolumeKey, Mathf.Clamp01(value)); PlayerPrefs.Save(); }
        }

        /// <summary>Factor de las rampas del volante con teclado, 0,5..1,5 (1 = como está calibrado).</summary>
        public static float SteerSensitivity
        {
            get => PlayerPrefs.GetFloat(SteerKey, 1f);
            set { PlayerPrefs.SetFloat(SteerKey, Mathf.Clamp(value, 0.5f, 1.5f)); PlayerPrefs.Save(); }
        }

        public static bool UseMph
        {
            get => PlayerPrefs.GetInt(MphKey, 0) == 1;
            set { PlayerPrefs.SetInt(MphKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static readonly string[] QualityNames = { "Baja", "Media", "Alta" };

        private const string CarKey = "HotLaps.Car";

        /// <summary>Auto elegido en el menú (Fase 9i): id de <see cref="Physics.CarData"/>. Fija CarSpecs.Current.</summary>
        public static string CarId
        {
            get => Physics.CarData.ById(PlayerPrefs.GetString(CarKey, Physics.CarData.Mx5.Id)).Id;
            set
            {
                Physics.CarSpecs.Current = Physics.CarData.ById(value);
                PlayerPrefs.SetString(CarKey, Physics.CarSpecs.Current.Id);
                PlayerPrefs.Save();
            }
        }

        /// <summary>Antes de cargar la primera escena: el auto guardado pasa a ser el actual.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void LoadCar() => Physics.CarSpecs.Current = Physics.CarData.ById(CarId);

        private const string RacingLineKey = "HotLaps.RacingLine";
        public static readonly string[] RacingLineNames = { "Apagada", "Frenadas", "Completa" };

        /// <summary>Trazada recomendada (Fase 9f): 0 apagada, 1 solo zonas de frenada, 2 completa (por defecto).</summary>
        public static int RacingLineMode
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(RacingLineKey, 2), 0, 2);
            set { PlayerPrefs.SetInt(RacingLineKey, Mathf.Clamp(value, 0, 2)); PlayerPrefs.Save(); }
        }

        /// <summary>
        /// Calidad gráfica, 0..2. Baja (notebook común): sin sombras, antialiasing, SSAO ni espejos, texturas a ¼, árboles
        /// hasta 1 km y 85 % de resolución. Media: sombras hasta 70 m, FXAA, texturas a ½, MSAA 2x. Alta: sombras hasta
        /// 140 m, SMAA, SSAO, texturas completas y MSAA 4x. Media y Alta suman el post-procesado de la pista.
        /// </summary>
        public static int Quality
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(QualityKey, 2), 0, 2);
            set
            {
                PlayerPrefs.SetInt(QualityKey, Mathf.Clamp(value, 0, 2));
                PlayerPrefs.Save();
                ApplyQuality(Camera.main);
            }
        }

        public static void ApplyQuality(Camera cam)
        {
            if (cam == null) return;
            var data = cam.GetUniversalAdditionalCameraData();
            int q = Quality;
            data.renderShadows = q > 0;
            // Post-procesado (TrackLook) solo en las pistas y desde calidad Media
            data.renderPostProcessing = q > 0 && Object.FindFirstObjectByType<HotLaps.Track.TrackLook>() != null;
            data.antialiasing = q == 0 ? AntialiasingMode.None : q == 1 ? AntialiasingMode.FastApproximateAntialiasing
                : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;

            QualitySettings.globalTextureMipmapLimit = 2 - q;
            QualitySettings.anisotropicFiltering = q == 0 ? AnisotropicFiltering.Disable : AnisotropicFiltering.Enable;
            HotLaps.Track.TreeInstancer.DistanceScale = q == 0 ? 0.4f : q == 1 ? 0.7f : 1f;
            ApplyPipeline(q);
        }

        // El asset de URP y el SSAO son del proyecto: se cambian al jugar y se devuelven a Alta al salir
        private static void ApplyPipeline(int q)
        {
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)) return;
            urp.shadowDistance = q == 2 ? HighShadowDistance : 70f;
            urp.msaaSampleCount = q == 0 ? 1 : q == 1 ? 2 : 4;
            urp.renderScale = q == 0 ? 0.85f : 1f;
            foreach (ScriptableRendererFeature f in Resources.FindObjectsOfTypeAll<ScriptableRendererFeature>())
                if (f.name == "ScreenSpaceAmbientOcclusion") f.SetActive(q == 2);
        }

        private const float HighShadowDistance = 140f;   // m

        /// <summary>Velocidad para mostrar: v[km/h] = v[m/s]·3,6 y v[mph] = v[km/h] / 1,609344.</summary>
        public static float DisplaySpeed(float metersPerSecond)
        {
            float kmh = metersPerSecond * 3.6f;
            return UseMph ? kmh / KmhPerMph : kmh;
        }

        public static string SpeedUnit => UseMph ? "mph" : "km/h";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void ApplyOnStart()
        {
            ApplyQuality(Camera.main);
            SceneManager.sceneLoaded += (_, _) => ApplyQuality(Camera.main);
            Application.quitting += () => ApplyPipeline(2);
        }
    }
}
