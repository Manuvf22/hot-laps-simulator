using UnityEngine;

namespace HotLaps.Vehicle
{
    /// <summary>Cámaras de R4: cockpit, capó y exterior suave. C / Y cambian.</summary>
    public sealed class CameraRig : MonoBehaviour
    {
        public enum Mode { Cockpit, Hood, Chase }

        public CarController Target;
        public Mode Current = Mode.Chase;
        public Vector3 CockpitOffset = new Vector3(-0.40f, 1.00f, -0.42f);   // ojo del piloto (m), medido sobre el modelo de R8
        public Vector3 HoodOffset = new Vector3(0f, 1.00f, 0.70f);
        public float ChaseDistance = 5.5f;
        public float ChaseHeight = 1.8f;
        public float ChaseSmoothTime = 0.15f;

        private Vector3 chaseVelocity;

        private void LateUpdate()
        {
            if (Target == null) return;
            if (Target.Input != null && Target.Input.ConsumeCameraToggle())
                Current = (Mode)(((int)Current + 1) % 3);

            Transform car = Target.transform;
            switch (Current)
            {
                case Mode.Cockpit:
                    transform.SetPositionAndRotation(car.TransformPoint(CockpitOffset), car.rotation * Quaternion.Euler(6f, 0f, 0f));
                    break;
                case Mode.Hood:
                    transform.SetPositionAndRotation(car.TransformPoint(HoodOffset), car.rotation * Quaternion.Euler(3f, 0f, 0f));
                    break;
                default:
                    Vector3 flatForward = Vector3.ProjectOnPlane(car.forward, Vector3.up).normalized;
                    Vector3 desired = car.position - flatForward * ChaseDistance + Vector3.up * ChaseHeight;
                    transform.position = Vector3.SmoothDamp(transform.position, desired, ref chaseVelocity, ChaseSmoothTime);
                    transform.LookAt(car.position + Vector3.up * 0.8f);
                    break;
            }
        }
    }
}
