using HotLaps.Vehicle;
using UnityEngine;

namespace HotLaps.Track
{
    /// <summary>
    /// Conecta el auto con el circuito: avance sobre la línea central, cronometraje, límites de pista (R5)
    /// y "volver a la pista" con R (R4). Solo lee el auto; lo único que hace es reubicarlo cuando se pide.
    /// </summary>
    public sealed class TrackSession : MonoBehaviour
    {
        public CarController Car;
        /// <summary>Circuito de esta escena (TrackCatalog). Cambiar de circuito es cambiar de escena: la sesión de vueltas arranca de cero.</summary>
        public string TrackId = TrackCatalog.OwnId;
        /// <summary>Cuántos metros adelante del punto más cercano se reubica el auto con R.</summary>
        public float ResetAhead = 5f;
        /// <summary>Retroceso reinicia la vuelta: a cuántos metros antes de la meta aparece el auto (recta en los dos circuitos).</summary>
        public float RestartBeforeFinish = 125f;

        public TrackDefinition Definition { get; private set; }
        public TrackPath Path { get; private set; }
        public LapTimer Timer { get; private set; }
        public float Distance { get; private set; }       // s del auto (m)
        public float Lateral { get; private set; }        // m desde el centro, positivo a la derecha
        /// <summary>Las 4 ruedas fuera de asfalto o piano en este instante.</summary>
        public bool OffTrack { get; private set; }
        public float Time { get; private set; }
        /// <summary>Terminó un paso de cronometraje (el registro muestrea acá).</summary>
        public event System.Action Stepped;

        private int index = -1;
        private const int SearchWindow = 40;   // puntos (≈ m) a cada lado del último

        private void Awake()
        {
            Definition = TrackCatalog.Get(TrackId);
            Path = Definition.Path;
            Timer = new LapTimer(Path.Length, Definition.FinishDistance, Definition.Split1Distance, Definition.Split2Distance);
            if (Car == null) Car = FindFirstObjectByType<CarController>();
        }

        private void OnEnable()
        {
            if (Car == null) return;
            Car.ResetPoseProvider = PoseOnTrack;
            Car.ResetByPlayer += OnCarReset;
            Car.RestartLapRequested += RestartFlyingLap;
        }

        private void OnDisable()
        {
            if (Car == null) return;
            Car.ResetPoseProvider = null;
            Car.ResetByPlayer -= OnCarReset;
            Car.RestartLapRequested -= RestartFlyingLap;
        }

        private void FixedUpdate()
        {
            if (UnityEngine.Physics.simulationMode == SimulationMode.FixedUpdate) Step(UnityEngine.Time.fixedTime);
        }

        /// <summary>Un paso de cronometraje con el reloj de la simulación. Los tests lo llaman a mano.</summary>
        public void Step(float time)
        {
            if (Car == null) return;
            float previous = Distance;
            bool first = index < 0;
            Distance = Path.Project(Car.transform.position, index, SearchWindow, out float lateral, out index);
            Lateral = lateral;
            if (!first) Timer.Update(previous, Distance, Time, time);
            Time = time;

            OffTrack = AllWheelsOff();
            if (OffTrack) Timer.Invalidate("4 ruedas afuera");
            Stepped?.Invoke();
        }

        private bool AllWheelsOff()
        {
            bool anyGrounded = false;
            foreach (WheelData w in Car.Wheels)
            {
                if (w == null || !w.Grounded) continue;
                anyGrounded = true;
                if (Surface.IsTrack(w.Surface)) return false;
            }
            return anyGrounded;
        }

        /// <summary>Punto de la línea central más cercano, un poco adelante, mirando en el sentido de carrera.</summary>
        public (Vector3 position, Quaternion rotation) PoseOnTrack()
        {
            float s = Path.Project(Car.transform.position, -1, 0, out _, out int i) + ResetAhead;
            index = Path.Wrap(Mathf.RoundToInt(s / Path.Step));
            return (Path.PositionAt(s), Quaternion.LookRotation(Path.ForwardAt(s), Vector3.up));
        }

        /// <summary>El auto fue llevado a boxes: se descarta la vuelta y se vuelve a ubicar sin cruzar puertas.</summary>
        public void AbortLap()
        {
            Timer.Abort();
            index = -1;
        }

        /// <summary>
        /// Descarta la vuelta y pone el auto en la recta anterior a la meta, ya a velocidad de vuelta lanzada:
        /// al cruzar la meta arranca la vuelta nueva.
        /// </summary>
        public void RestartFlyingLap()
        {
            var curvature = new float[Path.Count];
            for (int i = 0; i < curvature.Length; i++) curvature[i] = Path.Curvature(i);
            float s = Path.WrapDistance(Definition.FinishDistance - RestartBeforeFinish);
            float speed = Physics.RacingLine.FlyingSpeed(curvature, Path.Step, Path.Wrap(Mathf.RoundToInt(s / Path.Step)));
            AbortLap();
            (Vector3 position, Quaternion rotation) = StartPose(Path, Definition.FinishDistance, RestartBeforeFinish);
            Car.ResetTo(position, rotation);
            Car.SetInitialSpeed(speed, Car.GearForSpeed(speed));
        }

        private void OnCarReset()
        {
            Timer.Invalidate("volvió a la pista");
            Distance = Path.Project(Car.transform.position, index, SearchWindow, out _, out index);
        }

        /// <summary>Pose de salida: en la recta principal, antes de la meta.</summary>
        public static (Vector3 position, Quaternion rotation) StartPose(TrackPath path, float metersBeforeFinish)
            => StartPose(path, TrackLayout.FinishDistance, metersBeforeFinish);

        public static (Vector3 position, Quaternion rotation) StartPose(TrackPath path, float finishDistance, float metersBeforeFinish)
        {
            float s = finishDistance - metersBeforeFinish;
            return (path.PositionAt(s), Quaternion.LookRotation(path.ForwardAt(s), Vector3.up));
        }
    }
}
