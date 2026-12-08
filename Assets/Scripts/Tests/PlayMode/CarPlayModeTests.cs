using HotLaps.Physics;
using HotLaps.Vehicle;
using NUnit.Framework;
using UnityEngine;

namespace HotLaps.Tests
{
    /// <summary>Tests del auto completo con Physics.simulationMode = Script y Physics.Simulate(0,005).</summary>
    public class CarPlayModeTests
    {
        private const float Dt = 0.005f;
        private GameObject ground;
        private CarController car;

        [SetUp]
        public void SetUp()
        {
            UnityEngine.Physics.simulationMode = SimulationMode.Script;
        }

        [TearDown]
        public void TearDown()
        {
            if (car != null) Object.DestroyImmediate(car.gameObject);
            if (ground != null) Object.DestroyImmediate(ground);
            UnityEngine.Physics.simulationMode = SimulationMode.FixedUpdate;
        }

        private void Build(float slopePercent)
        {
            float angle = Mathf.Atan(slopePercent / 100f) * Mathf.Rad2Deg;
            Quaternion tilt = Quaternion.Euler(-angle, 0f, 0f);
            ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.SetPositionAndRotation(Vector3.zero, tilt);
            ground.transform.localScale = new Vector3(100f, 1f, 100f);
            car = CarController.CreatePrimitiveCar(Vector3.zero, tilt);
            car.UseExternalControls = true;
            car.DrawGizmos = false;
            UnityEngine.Physics.SyncTransforms();
        }

        private void Run(float seconds, System.Action perStep = null)
        {
            int steps = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < steps; i++)
            {
                car.Step(Dt);
                UnityEngine.Physics.Simulate(Dt);
                perStep?.Invoke();
            }
        }

        private float TotalLoad()
        {
            float sum = 0f;
            foreach (WheelData w in car.Wheels) sum += w.Fz;
            return sum;
        }

        [Test]
        public void StandingStillDoesNotDriftOrVibrate()
        {
            Build(0f);
            Vector3 start = car.transform.position;
            float maxSpeedAfterSettle = 0f;
            float t = 0f;
            Run(5f, () =>
            {
                t += Dt;
                if (t > 1f) maxSpeedAfterSettle = Mathf.Max(maxSpeedAfterSettle, car.Body.linearVelocity.magnitude);
            });

            float drift = (car.transform.position - start).magnitude;
            float weight = car.Setup.Mass * CarSpecs.Gravity;
            Debug.Log($"[Quieto] deriva {drift * 100f:F2} cm, vel. máx. {maxSpeedAfterSettle:F4} m/s, cargas {TotalLoad():F0} N de {weight:F0} N");
            Assert.Less(drift, 0.02f, "deriva");
            Assert.Less(maxSpeedAfterSettle, 0.01f, "vibra");
            Assert.AreEqual(weight, TotalLoad(), 0.02f * weight, "suma de cargas");
        }

        [Test]
        public void BrakedOnTenPercentRampHolds()
        {
            Build(10f);
            // Caja manual: con la automática, el freno pisado y detenido pone reversa (R4).
            car.Powertrain.Automatic = false;
            car.ExternalControls = new CarControls { Brake = 1f };
            Vector3 start = car.transform.position;
            Run(5f);
            float drift = (car.transform.position - start).magnitude;
            Debug.Log($"[Rampa 10 %] deriva {drift * 100f:F2} cm");
            Assert.Less(drift, 0.05f);
        }

        [Test]
        public void BrakingMovesLoadForward()
        {
            Build(0f);
            car.SetInitialSpeed(20f, 3);
            car.ExternalControls = new CarControls { Brake = 1f };
            Run(0.5f);
            float front = car.Wheels[0].Fz + car.Wheels[1].Fz;
            float rear = car.Wheels[2].Fz + car.Wheels[3].Fz;
            Debug.Log($"[Frenando] delante {front:F0} N, detrás {rear:F0} N, {car.Speed * 3.6f:F0} km/h");
            Assert.Greater(front, rear * 1.2f);
        }

        [Test]
        public void TurningMovesLoadToOutsideWheels()
        {
            Build(0f);
            car.SetInitialSpeed(15f, 2);
            car.ExternalControls = new CarControls { Steer = 0.3f, Throttle = 0.3f };
            Run(2f);
            float left = car.Wheels[0].Fz + car.Wheels[2].Fz;
            float right = car.Wheels[1].Fz + car.Wheels[3].Fz;
            float yawRate = car.Body.angularVelocity.y;
            Debug.Log($"[Doblando a la derecha] izquierda {left:F0} N, derecha {right:F0} N, guiñada {yawRate:F2} rad/s");
            Assert.Greater(yawRate, 0.1f, "no dobla a la derecha");
            Assert.Greater(left, right * 1.2f, "la carga no pasó afuera");
        }
    }
}
