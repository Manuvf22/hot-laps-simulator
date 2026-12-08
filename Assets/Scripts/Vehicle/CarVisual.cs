using HotLaps.Physics;
using UnityEngine;

namespace HotLaps.Vehicle
{
    /// <summary>
    /// Mueve ruedas y volante a partir de la física. Las piezas se buscan por los nombres de R8
    /// (Body, SteeringWheel, Wheel_FL, Wheel_FR, Wheel_RL, Wheel_RR), así el modelo se cambia sin tocar código.
    /// </summary>
    public sealed class CarVisual : MonoBehaviour
    {
        public CarController Car;
        public Transform Body;
        public Transform SteeringWheel;
        public Transform WheelFL, WheelFR, WheelRL, WheelRR;

        private Quaternion steeringWheelRest = Quaternion.identity;

        private void Awake()
        {
            if (Car == null) Car = GetComponent<CarController>();
            if (WheelFL == null) AutoAssign();
            if (SteeringWheel != null) steeringWheelRest = SteeringWheel.localRotation;
        }

        public void AutoAssign()
        {
            Body = FindPart("Body");
            SteeringWheel = FindPart("SteeringWheel");
            WheelFL = FindPart("Wheel_FL");
            WheelFR = FindPart("Wheel_FR");
            WheelRL = FindPart("Wheel_RL");
            WheelRR = FindPart("Wheel_RR");
        }

        private Transform FindPart(string partName)
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
                if (t.name == partName) return t;
            return null;
        }

        private void LateUpdate()
        {
            if (Car == null || Car.Wheels[0] == null) return;

            Transform[] parts = { WheelFL, WheelFR, WheelRL, WheelRR };
            float steerDegrees = Car.SteerAngle * Mathf.Rad2Deg;
            for (int i = 0; i < 4; i++)
            {
                if (parts[i] == null) continue;
                WheelData w = Car.Wheels[i];
                // La rueda sube respecto de la carrocería lo mismo que se comprime la suspensión.
                parts[i].localPosition = w.LocalCenter + Vector3.up * w.Compression;
                parts[i].localRotation = Quaternion.Euler(w.SpinAngle, w.Front ? steerDegrees : 0f, 0f);
            }

            if (SteeringWheel != null && Car.WheelSettings != null)
            {
                // Ángulo del volante = ángulo de ruedas · relación de dirección
                float wheelDegrees = steerDegrees * SteeringFeel.SteeringRatio(Car.WheelSettings.totalDegrees);
                SteeringWheel.localRotation = steeringWheelRest * Quaternion.AngleAxis(-wheelDegrees, Vector3.forward);
            }
        }

        /// <summary>Modelo provisorio con primitivas, con los mismos nombres y pivotes que pide R8.</summary>
        public static void BuildPrimitiveModel(Transform root, Material bodyMaterial, Material wheelMaterial)
        {
            Transform body = new GameObject("Body").transform;
            body.SetParent(root, false);
            AddPrimitive(PrimitiveType.Cube, body, "Shell", new Vector3(0f, 0.5f, 0f), Quaternion.identity,
                new Vector3(1.65f, 0.7f, 3.95f), bodyMaterial);

            Transform steering = new GameObject("SteeringWheel").transform;
            steering.SetParent(root, false);
            steering.localPosition = new Vector3(-0.37f, 0.92f, -0.05f);
            steering.localRotation = Quaternion.Euler(-25f, 0f, 0f);
            AddPrimitive(PrimitiveType.Cylinder, steering, "Rim", Vector3.zero, Quaternion.Euler(90f, 0f, 0f),
                new Vector3(0.37f, 0.012f, 0.37f), wheelMaterial);
            AddPrimitive(PrimitiveType.Cube, steering, "Spoke", new Vector3(0f, 0f, -0.015f), Quaternion.identity,
                new Vector3(0.36f, 0.04f, 0.02f), bodyMaterial);

            string[] names = { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" };
            float diameter = 2f * CarSpecs.WheelRadius;
            for (int i = 0; i < 4; i++)
            {
                Transform wheel = new GameObject(names[i]).transform;
                wheel.SetParent(root, false);
                wheel.localPosition = CarController.WheelLocalCenter(i);
                AddPrimitive(PrimitiveType.Cylinder, wheel, "Tire", Vector3.zero, Quaternion.Euler(0f, 0f, 90f),
                    new Vector3(diameter, 0.0925f, diameter), wheelMaterial);
                AddPrimitive(PrimitiveType.Cube, wheel, "Marker", Vector3.zero, Quaternion.identity,
                    new Vector3(0.19f, diameter * 0.8f, 0.06f), bodyMaterial);
            }
        }

        private static void AddPrimitive(PrimitiveType type, Transform parent, string name, Vector3 position,
            Quaternion rotation, Vector3 scale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            if (material != null) go.GetComponent<Renderer>().sharedMaterial = material;
        }
    }
}
