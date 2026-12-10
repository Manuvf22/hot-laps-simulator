using HotLaps.Physics;
using HotLaps.Vehicle;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HotLaps.Track
{
    /// <summary>
    /// Piloto automático de depuración: sigue la línea central a velocidad limitada. Lo usan la tecla F9 y los tests.
    /// No es un piloto rápido: sirve para probar circuitos sin manejar.
    /// </summary>
    public static class Autopilot
    {
        public const float DefaultMaxSpeed = 60f / 3.6f;   // m/s
        private const float Mu = 0.65f;                     // adherencia supuesta para elegir la velocidad de curva
        private const float BrakeDecel = 4f;                // m/s² que se supone para frenar antes de una curva

        /// <summary>
        /// Dirección por persecución pura: apunta a un punto de la línea central a ld = 6 m + 0,45 s·v adelante,
        /// desplazado lateralTarget metros (positivo a la derecha). δ = atan(2·L·sen α / ld), con α el ángulo al punto
        /// visto desde el auto y L la distancia entre ejes.
        /// Velocidad objetivo: el mínimo entre maxSpeed y, en los próximos 150 m, √(v_curva² + 2·a·d) con v_curva = √(μ·g·R).
        /// </summary>
        public static CarControls Drive(TrackPath path, float s, Transform car, float speed, float maxSpeed, float lateralTarget = 0f)
        {
            float lookahead = 6f + 0.45f * speed;
            Vector3 forward = path.ForwardAt(s + lookahead);
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            Vector3 target = path.PositionAt(s + lookahead) + right * lateralTarget;
            Vector3 local = car.InverseTransformPoint(target);
            float alpha = Mathf.Atan2(local.x, local.z);
            float delta = Mathf.Atan(2f * CarSpecs.Wheelbase * Mathf.Sin(alpha) / lookahead);
            float steer = Mathf.Clamp(delta / CarSpecs.MaxSteerAngle, -1f, 1f);

            float vTarget = maxSpeed;
            for (float d = 0f; d <= 150f; d += 2f)
            {
                float k = Mathf.Abs(path.Curvature(Mathf.RoundToInt((s + d) / path.Step)));
                if (k < 1e-4f) continue;
                float vCurve = Mathf.Sqrt(Mu * CarSpecs.Gravity / k);
                vTarget = Mathf.Min(vTarget, Mathf.Sqrt(vCurve * vCurve + 2f * BrakeDecel * d));
            }
            // Círculo de adherencia a ojo: con mucha dirección, poco acelerador y poco freno.
            float grip = Mathf.Clamp01(1.2f - 2f * Mathf.Abs(steer));
            return new CarControls
            {
                Steer = steer,
                Throttle = Mathf.Min(Mathf.Clamp01((vTarget - speed) * 0.3f), Mathf.Max(grip, 0.15f)),
                Brake = Mathf.Min(Mathf.Clamp01((speed - vTarget) * 0.3f), Mathf.Max(grip, 0.1f))
            };
        }
    }

    /// <summary>F9 prende y apaga el piloto automático de depuración (60 km/h como máximo).</summary>
    [DefaultExecutionOrder(-100)]   // antes que el auto, así el paso físico usa los controles de este cuadro
    public sealed class AutopilotDriver : MonoBehaviour
    {
        public CarController Car;
        public TrackSession Session;
        public float MaxSpeed = Autopilot.DefaultMaxSpeed;   // m/s

        public bool Active { get; private set; }

        private void Start()
        {
            if (Car == null) Car = FindFirstObjectByType<CarController>();
            if (Session == null) Session = FindFirstObjectByType<TrackSession>();
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.f9Key.wasPressedThisFrame) SetActive(!Active);
        }

        public void SetActive(bool on)
        {
            if (Car == null || Session == null) return;
            Active = on;
            Car.UseExternalControls = on;
            if (!on) Car.ExternalControls = default;
            Debug.Log(on ? "Piloto automático de depuración: prendido (F9 para apagar)" : "Piloto automático: apagado");
        }

        private void FixedUpdate()
        {
            if (!Active || Car == null || Session == null || Session.Path == null) return;
            Car.ExternalControls = Autopilot.Drive(Session.Path, Session.Distance, Car.transform, Car.Speed, MaxSpeed);
        }
    }
}
