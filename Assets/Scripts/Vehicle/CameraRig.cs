using UnityEngine;

namespace HotLaps.Vehicle
{
    /// <summary>
    /// Cámaras de R4: cockpit, capó, exterior suave y libre (Fase 7c). C / Y cambian.
    /// Mantener V / LB mira hacia atrás en cockpit, capó y exterior.
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        public enum Mode { Cockpit, Hood, Chase, Orbit }

        public CarController Target;
        public Mode Current = Mode.Chase;
        /// <summary>La cámara está dentro del habitáculo.</summary>
        public bool IsInside => Current == Mode.Cockpit;
        public Vector3 CockpitOffset = new Vector3(-0.40f, 1.00f, -0.42f);   // ojo del piloto (m), medido sobre el modelo de R8
        public Vector3 HoodOffset = new Vector3(0f, 1.00f, 0.70f);
        public float ChaseDistance = 5.5f;
        public float ChaseHeight = 1.8f;
        public float ChaseSmoothTime = 0.15f;
        public float OrbitMinDistance = 2.5f, OrbitMaxDistance = 15f;   // m
        public float OrbitZoomStep = 0.8f;                              // m por muesca de la rueda
        public float CockpitFov = 72f;   // grados verticales: más abierto adentro para ver los espejos y la curva
        public float DefaultFov = 60f;   // capó, exterior y libre
        private Camera cam;

        private Vector3 chaseVelocity;
        private bool wasLookingBack;
        private Mode lastMode;
        private float orbitYaw;          // grados, relativo al frente del auto (180 = de frente)
        private float orbitPitch = 15f;  // grados sobre la horizontal
        private float orbitDistance = 6f;

        // Ojo del piloto en el E30 (m), medido sobre su modelo: volante centrado, techo y parabrisas a la vista
        public static readonly Vector3 E30CockpitOffset = new Vector3(-0.37f, 1.07f, -0.32f);

        private void Start()
        {
            if (Physics.CarSpecs.Current.Id == "e30") CockpitOffset = E30CockpitOffset;
        }

        private void LateUpdate()
        {
            if (Target == null) return;
            CarInput input = Target.Input;
            if (input != null && input.ConsumeCameraToggle())
                Current = (Mode)(((int)Current + 1) % 4);
            bool lookBack = input != null && input.LookBack && Current != Mode.Orbit;
            (Vector2 orbit, float zoom) = input != null ? input.ConsumeOrbit() : (Vector2.zero, 0f);

            if (cam == null) cam = GetComponent<Camera>();
            if (cam != null) cam.fieldOfView = Current == Mode.Cockpit ? CockpitFov : DefaultFov;
            Transform car = Target.transform;
            Quaternion back = lookBack ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            switch (Current)
            {
                case Mode.Cockpit:
                    transform.SetPositionAndRotation(car.TransformPoint(CockpitOffset), car.rotation * back * Quaternion.Euler(6f, 0f, 0f));
                    break;
                case Mode.Hood:
                    transform.SetPositionAndRotation(car.TransformPoint(HoodOffset), car.rotation * back * Quaternion.Euler(3f, 0f, 0f));
                    break;
                case Mode.Orbit:
                    orbitYaw += orbit.x;
                    orbitPitch = Mathf.Clamp(orbitPitch - orbit.y, -5f, 80f);
                    orbitDistance = Mathf.Clamp(orbitDistance - zoom * OrbitZoomStep, OrbitMinDistance, OrbitMaxDistance);
                    // Gira alrededor del auto siguiendo su rumbo, no su rolido ni cabeceo
                    float carYaw = car.eulerAngles.y;
                    Vector3 pivot = car.position + Vector3.up * 0.6f;
                    Quaternion look = Quaternion.Euler(orbitPitch, carYaw + orbitYaw, 0f);
                    transform.SetPositionAndRotation(pivot - look * Vector3.forward * orbitDistance, look);
                    break;
                default:
                    Vector3 flatForward = Vector3.ProjectOnPlane(car.forward, Vector3.up).normalized;
                    float side = lookBack ? 1f : -1f;   // mirando atrás, la cámara va adelante del auto
                    Vector3 desired = car.position + flatForward * (side * ChaseDistance) + Vector3.up * ChaseHeight;
                    if (lookBack != wasLookingBack || lastMode != Mode.Chase) { transform.position = desired; chaseVelocity = Vector3.zero; }
                    transform.position = Vector3.SmoothDamp(transform.position, desired, ref chaseVelocity, ChaseSmoothTime);
                    transform.LookAt(car.position + Vector3.up * 0.8f);
                    break;
            }
            wasLookingBack = lookBack;
            lastMode = Current;
        }
    }
}
