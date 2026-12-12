using System.Collections.Generic;
using UnityEngine;

namespace HotLaps.Vehicle
{
    /// <summary>
    /// Luces de freno y faros (Fase 7c). Las ópticas del modelo se encienden por emisión
    /// y se suman luces de Unity: dos spot adelante (L) y una roja chica atrás al frenar.
    /// </summary>
    public sealed class CarLights : MonoBehaviour
    {
        public CarController Car;
        public bool HeadlightsOn;
        public float BrakeThreshold = 0.05f;                          // fracción del pedal
        public Color BrakeEmission = new Color(4f, 0.15f, 0.05f);     // HDR
        public Color TailEmission = new Color(0.8f, 0.03f, 0.01f);    // posición, con faros prendidos
        public Color HeadEmission = new Color(3f, 3f, 2.7f);
        public float HeadlightIntensity = 300f;
        public float HeadlightRange = 70f;                            // m
        public float BrakeLightIntensity = 2f;

        private Light headLeft, headRight, brakeLight;
        private readonly List<(Renderer renderer, int index)> rearLenses = new List<(Renderer, int)>();
        private readonly List<(Renderer renderer, int index)> frontLenses = new List<(Renderer, int)>();
        private MaterialPropertyBlock block;
        private CarVisual visual;

        private void Awake()
        {
            if (Car == null) Car = GetComponent<CarController>();
            block = new MaterialPropertyBlock();
            visual = GetComponent<CarVisual>();
            // Luz de cabina, sonda de reflexión y exposición interior (bloque E)
            if (GetComponent<CarAmbience>() == null) gameObject.AddComponent<CarAmbience>();
            if (GetComponent<CarDetails>() == null) gameObject.AddComponent<CarDetails>();

            // Posiciones medidas sobre cada modelo, en el espacio del auto (m). MX-5: lente con las tapas arriba (R8).
            bool e30 = Physics.CarSpecs.Current.Id == "e30";
            Vector3 head = e30 ? new Vector3(0.55f, 0.62f, 2.02f) : new Vector3(0.51f, 0.70f, 1.70f);
            Vector3 tail = e30 ? new Vector3(0f, 0.62f, -2.22f) : new Vector3(0f, 0.58f, -2.05f);
            headLeft = CreateLight("Headlight_L", LightType.Spot, new Vector3(-head.x, head.y, head.z), Color.white);
            headRight = CreateLight("Headlight_R", LightType.Spot, head, Color.white);
            brakeLight = CreateLight("BrakeLight", LightType.Point, tail, new Color(1f, 0.05f, 0.02f));

            foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    if (mats[i].name.Contains("LightRear")) rearLenses.Add((r, i));
                    else if (mats[i].name.Contains("LightClear")) frontLenses.Add((r, i));
                }
            }
        }

        private Light CreateLight(string lightName, LightType type, Vector3 localPosition, Color color)
        {
            Transform existing = transform.Find(lightName);
            GameObject go = existing != null ? existing.gameObject : new GameObject(lightName);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.Euler(3f, 0f, 0f);   // faros apenas hacia abajo
            Light l = go.GetComponent<Light>();
            if (l == null) l = go.AddComponent<Light>();
            l.type = type;
            l.color = color;
            l.shadows = LightShadows.None;
            l.enabled = false;
            return l;
        }

        private void Update()
        {
            if (Car == null) return;
            if (Car.Input != null && Car.Input.ConsumeHeadlightToggle()) HeadlightsOn = !HeadlightsOn;
            bool braking = Car.BrakePedal > BrakeThreshold;

            // Con faros rebatibles, la luz sale recién cuando las tapas terminaron de subir
            bool beams = HeadlightsOn && (visual == null || visual.PopUpsUp);
            headLeft.enabled = headRight.enabled = beams;
            headLeft.intensity = headRight.intensity = HeadlightIntensity;
            headLeft.range = headRight.range = HeadlightRange;
            headLeft.spotAngle = headRight.spotAngle = 55f;
            brakeLight.enabled = braking;
            brakeLight.intensity = BrakeLightIntensity;
            brakeLight.range = 3f;

            Color rear = braking ? BrakeEmission : HeadlightsOn ? TailEmission : Color.black;
            SetEmission(rearLenses, rear);
            SetEmission(frontLenses, beams ? HeadEmission : Color.black);
        }

        private void SetEmission(List<(Renderer renderer, int index)> lenses, Color emission)
        {
            foreach ((Renderer r, int index) in lenses)
            {
                r.GetPropertyBlock(block, index);
                block.SetColor("_EmissionColor", emission);
                r.SetPropertyBlock(block, index);
            }
        }

    }
}
