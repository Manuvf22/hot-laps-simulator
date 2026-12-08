using HotLaps.Physics;
using HotLaps.Track;
using HotLaps.Vehicle;
using NUnit.Framework;
using UnityEngine;

namespace HotLaps.Tests
{
    /// <summary>El auto real en el circuito real, con Physics.Simulate(0,005) a mano.</summary>
    public class CircuitPlayModeTests
    {
        private const float Dt = 0.005f;
        private GameObject trackRoot, sessionGo;
        private CarController car;
        private TrackSession session;
        private TrackPath path;
        private float time;

        [SetUp]
        public void SetUp()
        {
            UnityEngine.Physics.simulationMode = SimulationMode.Script;
            path = TrackPath.FromLayout(TrackLayout.Default);
            trackRoot = new GameObject("Track");
            TrackBuilder.Build(trackRoot.transform, TrackLayout.Default, path, default);
            (Vector3 p, Quaternion r) = TrackSession.StartPose(path, 30f);
            car = CarController.CreatePrimitiveCar(p, r);
            car.UseExternalControls = true;
            car.DrawGizmos = false;
            // El piloto automático es un robot de prueba simple: con ABS y TC no necesita dosificar como una persona.
            car.Setup.Set(ParamId.Abs, 1f);
            car.Setup.Set(ParamId.TractionControl, 1f);
            sessionGo = new GameObject("TrackSession");
            session = sessionGo.AddComponent<TrackSession>();
            session.Car = car;
            UnityEngine.Physics.SyncTransforms();
            time = 0f;
        }

        [TearDown]
        public void TearDown()
        {
            if (sessionGo != null) Object.DestroyImmediate(sessionGo);
            if (car != null) Object.DestroyImmediate(car.gameObject);
            if (trackRoot != null) Object.DestroyImmediate(trackRoot);
            UnityEngine.Physics.simulationMode = SimulationMode.FixedUpdate;
        }

        private void Step()
        {
            car.Step(Dt);
            UnityEngine.Physics.Simulate(Dt);
            time += Dt;
            session.Step(time);
        }

        /// <summary>
        /// Piloto automático simple para el test: persecución pura sobre la línea central
        /// (δ = atan(2·L·sen α / ld)) y velocidad objetivo que respeta la curva y la frenada que viene:
        /// v = min sobre los próximos 150 m de √(v_curva² + 2·a·d), con v_curva = √(μ·g·R).
        /// </summary>
        private CarControls Autopilot(float lateralTarget = 0f)
        {
            float s = session.Distance;
            float v = car.Speed;
            float lookahead = 6f + 0.45f * v;
            Vector3 target = path.PositionAt(s + lookahead) + Vector3.Cross(Vector3.up, path.ForwardAt(s + lookahead)) * lateralTarget;
            Vector3 local = car.transform.InverseTransformPoint(target);
            float alpha = Mathf.Atan2(local.x, local.z);
            float delta = Mathf.Atan(2f * CarSpecs.Wheelbase * Mathf.Sin(alpha) / lookahead);
            float steer = Mathf.Clamp(delta / CarSpecs.MaxSteerAngle, -1f, 1f);

            const float mu = 0.65f, brakeDecel = 4f;
            float vTarget = 55f;
            for (float d = 0f; d <= 150f; d += 2f)
            {
                float k = Mathf.Abs(path.Curvature(Mathf.RoundToInt((s + d) / path.Step)));
                if (k < 1e-4f) continue;
                float vCurve = Mathf.Sqrt(mu * CarSpecs.Gravity / k);
                vTarget = Mathf.Min(vTarget, Mathf.Sqrt(vCurve * vCurve + 2f * brakeDecel * d));
            }
            // Círculo de adherencia a ojo: con mucha dirección, poco acelerador y poco freno.
            float grip = Mathf.Clamp01(1.2f - 2f * Mathf.Abs(steer));
            return new CarControls
            {
                Steer = steer,
                Throttle = Mathf.Min(Mathf.Clamp01((vTarget - v) * 0.3f), Mathf.Max(grip, 0.15f)),
                Brake = Mathf.Min(Mathf.Clamp01((v - vTarget) * 0.3f), Mathf.Max(grip, 0.1f))
            };
        }

        [Test]
        public void AutopilotCompletesAValidLap()
        {
            float maxLateral = 0f, nextTrace = 0f;
            var trace = new System.Text.StringBuilder("[Traza piloto] t s lateral v dir | ");
            while (!session.Timer.LastLap.HasValue && time < 300f)
            {
                car.ExternalControls = Autopilot();
                Step();
                if (session.Timer.Running) maxLateral = Mathf.Max(maxLateral, Mathf.Abs(session.Lateral));
                if (time >= nextTrace)
                {
                    nextTrace += 1f;
                    trace.Append($"{time:F0} {session.Distance:F0} {session.Lateral:F1} {car.Speed * 3.6f:F0} {car.ExternalControls.Steer:F2} | ");
                }
            }
            Debug.Log(trace.ToString());

            Assert.IsTrue(session.Timer.LastLap.HasValue, $"no terminó la vuelta (s = {session.Distance:F0} m, t = {time:F0} s)");
            LapResult lap = session.Timer.LastLap.Value;
            float sum = lap.Sectors[0] + lap.Sectors[1] + lap.Sectors[2];
            Debug.Log($"[Vuelta piloto] {lap.Time:F3} s = {lap.Sectors[0]:F3} + {lap.Sectors[1]:F3} + {lap.Sectors[2]:F3}, " +
                      $"válida {lap.Valid} {lap.InvalidReason}, máx. desvío lateral {maxLateral:F1} m");
            Assert.IsTrue(lap.Valid, lap.InvalidReason);
            Assert.AreEqual(lap.Time, sum, 1e-3f, "los sectores no suman el total");
            Assert.That(lap.Time, Is.InRange(60f, 180f));
        }

        [Test]
        public void FourWheelsOffInvalidatesTheLap()
        {
            // Pasa la meta por el centro y después se va al pasto de la izquierda (adentro de la recta no hay barrera cerca).
            while (!session.Timer.Running && time < 30f)
            {
                car.ExternalControls = Autopilot();
                Step();
            }
            Assert.IsTrue(session.Timer.Running, "no arrancó el crono");
            Assert.IsFalse(session.Timer.CurrentInvalid);

            bool wasOff = false;
            for (float t = 0f; t < 6f; t += Dt)
            {
                car.ExternalControls = Autopilot(-14f);   // 14 m a la izquierda del centro: pasto
                Step();
                wasOff |= session.OffTrack;
            }
            Debug.Log($"[Límites] lateral {session.Lateral:F1} m, afuera {wasOff}, inválida {session.Timer.CurrentInvalid} ({session.Timer.InvalidReason})");
            Assert.IsTrue(wasOff, "nunca quedaron las 4 ruedas afuera");
            Assert.IsTrue(session.Timer.CurrentInvalid);
            Assert.AreEqual("4 ruedas afuera", session.Timer.InvalidReason);
        }

        [Test]
        public void SetupChangeAppliesWithoutRestartingTheLap()
        {
            while ((!session.Timer.Running || session.Timer.CurrentLapTime(time) < 3f) && time < 40f)
            {
                car.ExternalControls = Autopilot();
                Step();
            }
            Assert.IsTrue(session.Timer.Running, "no arrancó el crono");
            int lap = session.Timer.LapNumber;
            float lapTime = session.Timer.CurrentLapTime(time);
            CarSetup live = car.Setup;

            // Lo mismo que hace el panel: escribir sobre la instancia que lee el auto.
            var loaded = new CarSetup();
            loaded.ApplyPreset(SetupPreset.Track);
            loaded.Set(ParamId.Mass, 1100f);
            live.CopyFrom(loaded);
            car.ExternalControls = Autopilot();
            Step();

            Assert.AreSame(live, car.Setup);
            Assert.AreEqual(1100f, car.Body.mass, 1e-3f, "el auto no tomó la masa nueva en el paso siguiente");
            Assert.AreEqual(lap, session.Timer.LapNumber, "cambió la vuelta");
            Assert.Greater(session.Timer.CurrentLapTime(time), lapTime, "el tiempo de vuelta se reinició");
            Assert.IsFalse(session.Timer.CurrentInvalid, session.Timer.InvalidReason);
        }

        [Test]
        public void PitsHoldTheCarAndDiscardTheLap()
        {
            var pitsGo = new GameObject("Pits");
            Pits pits = pitsGo.AddComponent<Pits>();
            pits.StartInPits = false;
            pits.Car = car;
            Vector3 spawn = car.transform.position;
            try
            {
                while ((!session.Timer.Running || session.Timer.CurrentLapTime(time) < 3f) && time < 40f)
                {
                    car.ExternalControls = Autopilot();
                    Step();
                }
                Assert.IsTrue(session.Timer.Running, "no arrancó el crono");

                pits.Enter();
                Assert.IsTrue(pits.InPits);
                Assert.IsFalse(session.Timer.Running, "la vuelta en curso no se descartó");
                Assert.Less(Vector3.Distance(car.transform.position, spawn), 0.01f, "no volvió a boxes");
                for (float t = 0f; t < 3f; t += Dt) Step();   // sin tocar ExternalControls: los pone Pits
                Assert.Less(car.Speed, 0.05f, "en boxes el auto se mueve");
                Assert.Less(Vector3.Distance(car.transform.position, spawn), 0.1f, "en boxes el auto se desplazó");
                Assert.IsFalse(session.Timer.Running);

                pits.Exit();
                Assert.IsFalse(pits.InPits);
                Assert.IsFalse(car.UseExternalControls, "al salir el auto tiene que volver al jugador");

                car.UseExternalControls = true;   // el test sigue con el piloto automático
                while (!session.Timer.Running && time < 80f)
                {
                    car.ExternalControls = Autopilot();
                    Step();
                }
                Assert.IsTrue(session.Timer.Running, "al pasar por meta no arrancó una vuelta nueva");
                Assert.IsFalse(session.Timer.CurrentInvalid, session.Timer.InvalidReason);
            }
            finally
            {
                Object.DestroyImmediate(pitsGo);
            }
        }

        [Test]
        public void TwoWheelsOffDoesNotInvalidate()
        {
            while (!session.Timer.Running && time < 30f)
            {
                car.ExternalControls = Autopilot();
                Step();
            }
            // Ruedas izquierdas en el pasto, derechas en el asfalto: el centro del auto se lleva de a poco al borde.
            bool twoOff = false;
            for (float t = 0f; t < 8f; t += Dt)
            {
                float target = -4.9f * Mathf.Clamp01(t / 4f);
                car.ExternalControls = Autopilot(target);
                Step();
                WheelData[] w = car.Wheels;
                twoOff |= !Surface.IsTrack(w[0].Surface) && !Surface.IsTrack(w[2].Surface)
                          && Surface.IsTrack(w[1].Surface) && Surface.IsTrack(w[3].Surface);
            }
            Debug.Log($"[Límites 2 ruedas] lateral {session.Lateral:F1} m, 2 afuera {twoOff}, inválida {session.Timer.CurrentInvalid}");
            Assert.IsTrue(twoOff, "nunca quedaron justo 2 ruedas afuera");
            Assert.IsFalse(session.Timer.CurrentInvalid, session.Timer.InvalidReason);
        }
    }
}
