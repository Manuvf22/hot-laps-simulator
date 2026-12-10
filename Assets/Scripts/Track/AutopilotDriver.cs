using HotLaps.Physics;
using HotLaps.Vehicle;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HotLaps.Track
{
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
