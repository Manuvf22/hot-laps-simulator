using HotLaps.Physics;
using HotLaps.Vehicle;
using UnityEngine;
using UnityEngine.Rendering;

namespace HotLaps.Track
{
    /// <summary>
    /// Aspecto del clima (Fase 9e): luz, cielo, niebla, asfalto mojado y lluvia. Lee el setup en cada cuadro;
    /// el agarre lo cambia la física (CarSetup.ConditionFactor), esto es solo visual.
    /// </summary>
    public sealed class WeatherEffects : MonoBehaviour
    {
        public CarController Car;
        public Light Sun;
        public string AsphaltMaterialName = "TrackAsphalt";
        // Bruma con sol (perspectiva aérea): niebla exponencial, transmitancia e^(−densidad·d); 0 = sin bruma
        public float SunnyHaze = 0f;                                  // 1/m
        public Color HazeColor = new Color(0.72f, 0.78f, 0.86f);

        private Material asphalt, sky;
        private Color dryColor;
        private float drySmoothness;
        private ParticleSystem rain;
        private Material rainMaterial;
        private Weather? currentWeather;
        private bool currentWet, currentNight;

        private void Start()
        {
            if (Car == null) Car = FindFirstObjectByType<CarController>();
            if (Sun == null)
                foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional) { Sun = l; break; }
            CloneAsphalt();
            if (RenderSettings.skybox != null)
            {
                sky = new Material(RenderSettings.skybox);
                RenderSettings.skybox = sky;
            }
            BuildRain();
        }

        private void OnDestroy()
        {
            if (asphalt != null) Destroy(asphalt);
            if (sky != null) Destroy(sky);
            if (rainMaterial != null) Destroy(rainMaterial);
        }

        /// <summary>Copia el material del asfalto para no tocar el asset al mojarlo.</summary>
        private void CloneAsphalt()
        {
            foreach (MeshRenderer r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                Material m = r.sharedMaterial;
                if (m == null || (m != asphalt && m.name != AsphaltMaterialName)) continue;
                if (asphalt == null)
                {
                    asphalt = new Material(m) { name = AsphaltMaterialName };
                    dryColor = asphalt.GetColor("_BaseColor");
                    drySmoothness = asphalt.GetFloat("_Smoothness");
                }
                r.sharedMaterial = asphalt;
            }
        }

        private void Update()
        {
            if (Car == null) return;
            Weather weather = Car.Setup.Weather;
            bool wet = Car.Setup.WetTrack, night = GameSettings.Night;
            if (weather != currentWeather || wet != currentWet || night != currentNight) Apply(weather, wet, night);
            FollowCamera();
        }

        private void Apply(Weather weather, bool wet, bool night)
        {
            currentWeather = weather;
            currentWet = wet;
            currentNight = night;

            // Luz del sol, cielo y niebla
            float sunIntensity = weather == Weather.Sunny ? 1.2f : weather == Weather.Cloudy ? 0.55f : 0.35f;
            if (Sun != null)
            {
                Sun.intensity = sunIntensity;
                Sun.color = weather == Weather.Sunny ? new Color(1f, 0.96f, 0.88f) : new Color(0.85f, 0.88f, 0.95f);
                Sun.shadowStrength = weather == Weather.Sunny ? 1f : 0.35f;
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            float a = weather == Weather.Sunny ? 1f : weather == Weather.Cloudy ? 0.8f : 0.65f;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.7f) * a;
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.44f, 0.45f) * a;
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.25f, 0.22f) * a;
            RenderSettings.fog = weather != Weather.Sunny || SunnyHaze > 0f;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogDensity = weather == Weather.Sunny ? SunnyHaze : weather == Weather.Cloudy ? 0.0025f : 0.006f;
            RenderSettings.fogColor = weather == Weather.Sunny ? HazeColor
                : weather == Weather.Cloudy ? new Color(0.62f, 0.65f, 0.7f) : new Color(0.5f, 0.53f, 0.58f);
            if (sky != null)
            {
                if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", weather == Weather.Sunny ? 1f : weather == Weather.Cloudy ? 0.55f : 0.4f);
                if (sky.HasProperty("_Tint")) sky.SetColor("_Tint", weather == Weather.Sunny ? new Color(0.5f, 0.5f, 0.5f) : new Color(0.42f, 0.44f, 0.48f));
            }

            // Noche: la luna en vez del sol, casi sin ambiente ni reflejo del cielo de día
            if (night)
            {
                if (Sun != null)
                {
                    Sun.intensity = weather == Weather.Sunny ? 0.06f : 0.02f;
                    Sun.color = new Color(0.55f, 0.65f, 1f);
                }
                RenderSettings.ambientSkyColor = new Color(0.035f, 0.045f, 0.075f);
                RenderSettings.ambientEquatorColor = new Color(0.025f, 0.03f, 0.045f);
                RenderSettings.ambientGroundColor = new Color(0.012f, 0.012f, 0.015f);
                RenderSettings.fogColor = new Color(0.008f, 0.01f, 0.018f);
                if (sky != null)
                {
                    if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", 0.035f);
                    if (sky.HasProperty("_Tint")) sky.SetColor("_Tint", new Color(0.3f, 0.38f, 0.6f));
                }
            }
            RenderSettings.reflectionIntensity = night ? 0.08f : 1f;

            // Asfalto mojado: más oscuro y casi espejado
            if (asphalt != null)
            {
                asphalt.SetColor("_BaseColor", wet ? dryColor * 0.55f : dryColor);
                asphalt.SetFloat("_Smoothness", wet ? 0.88f : drySmoothness);
            }

            if (rain != null)
            {
                if (weather == Weather.Rain && !rain.isPlaying) rain.Play();
                else if (weather != Weather.Rain && rain.isPlaying) rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        /// <summary>Gotas en una caja de 40 m × 40 m que sigue a la cámara (no hace falta llover en todo el circuito).</summary>
        private void BuildRain()
        {
            var go = new GameObject("Rain");
            go.transform.SetParent(transform, false);
            rain = go.AddComponent<ParticleSystem>();
            rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = rain.main;
            main.loop = true;
            main.startLifetime = 1.3f;
            main.startSpeed = 0f;
            main.startSize = 0.025f;
            main.startColor = new Color(0.78f, 0.82f, 0.9f, 0.45f);
            main.maxParticles = 8000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = rain.emission;
            emission.rateOverTime = 5000f;

            var shape = rain.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(40f, 1f, 40f);

            var velocity = rain.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-1f);
            velocity.y = new ParticleSystem.MinMaxCurve(-18f);   // m/s, velocidad terminal de una gota
            velocity.z = new ParticleSystem.MinMaxCurve(0f);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.04f;
            renderer.lengthScale = 1f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            rainMaterial = new Material(Resources.Load<Material>("Decal"));
            renderer.sharedMaterial = rainMaterial;
        }

        private void FollowCamera()
        {
            Camera cam = Camera.main;
            if (rain == null || cam == null) return;
            Vector3 forward = cam.transform.forward;
            forward.y = 0f;
            rain.transform.position = cam.transform.position + forward.normalized * 8f + Vector3.up * 14f;
        }
    }
}
