using System.Collections.Generic;
using HotLaps.Physics;
using HotLaps.Track;
using HotLaps.Vehicle;
using NUnit.Framework;
using UnityEngine;

namespace HotLaps.Tests
{
    /// <summary>
    /// Prueba sin piloto en cada circuito: el piloto automático de depuración (F9) da dos vueltas seguidas a 60 km/h.
    /// Physics.Simulate(0,005) a mano, como CircuitPlayModeTests.
    /// </summary>
    public class TrackAutopilotPlayModeTests
    {
        private const float Dt = 0.005f;
        private const float MaxSpeed = 60f / 3.6f;   // m/s
        private GameObject trackRoot, sessionGo;
        private CarController car;
        private TrackSession session;
        private TrackDefinition def;
        private TrackPath path;
        private float time;

        private void Build(string id, float metersBeforeFinish = 30f)
        {
            UnityEngine.Physics.simulationMode = SimulationMode.Script;
            def = TrackCatalog.Get(id);
            path = def.Path;
            trackRoot = new GameObject("Track");
            TrackBuilder.Build(trackRoot.transform, def, path, default);
            (Vector3 p, Quaternion r) = TrackSession.StartPose(path, def.FinishDistance, metersBeforeFinish);
            Spawn(p, r);
        }

        private void Spawn(Vector3 p, Quaternion r)
        {
            car = CarController.CreatePrimitiveCar(p, r);
            car.UseExternalControls = true;
            car.DrawGizmos = false;
            car.Setup.Set(ParamId.Abs, 1f);
            car.Setup.Set(ParamId.TractionControl, 1f);
            sessionGo = new GameObject("TrackSession");
            sessionGo.SetActive(false);
            session = sessionGo.AddComponent<TrackSession>();
            session.TrackId = def.Id;
            session.Car = car;
            sessionGo.SetActive(true);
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

        private void Step(float lateralTarget = 0f)
        {
            car.ExternalControls = Autopilot.Drive(path, session.Distance, car.transform, car.Speed, MaxSpeed, lateralTarget);
            car.Step(Dt);
            UnityEngine.Physics.Simulate(Dt);
            time += Dt;
            session.Step(time);
        }

        /// <summary>Altura del auto y de la línea central en el tramo [s0, s1] de una vuelta.</summary>
        private struct Climb
        {
            public float CarStart, CarEnd, PathStart, PathEnd, MaxGap;
            public bool Seen;
        }

        [TestCase(TrackCatalog.OwnId)]
        [TestCase(TrackCatalog.LagunaSecaId)]
        public void AutopilotDrivesTwoValidLapsAt60(string id)
        {
            Build(id);
            float half = def.Width * 0.5f + TrackBuilder.CurbWidth;
            var laps = new List<LapResult>();
            session.Timer.LapCompleted += laps.Add;

            float maxLateral = 0f, maxGap = 0f, maxSpeed = 0f;
            float checkTime = 10f, checkDistance = 0f, travelled = 0f, lastS = session.Distance;
            bool laguna = id == TrackCatalog.LagunaSecaId;
            // Corkscrew: 140 m desde la entrada del T8; subida al T6: 300 m antes de su salida (ver validacion.txt).
            float corkS = laguna ? def.Landmarks["corkscrew"] : 0f;
            float t6S = laguna ? def.Landmarks["t6Exit"] : 0f;
            var cork = new Climb();
            var t6 = new Climb();

            while (laps.Count < 2)
            {
                Assert.Less(time, 900f, $"no terminó 2 vueltas (s = {session.Distance:F0} m, vueltas {laps.Count})");
                Step();
                Vector3 pos = car.transform.position;
                Assert.IsFalse(float.IsNaN(pos.x + pos.y + pos.z + car.Speed), $"NaN en t = {time:F2} s");

                float ds = path.DeltaDistance(lastS, session.Distance);
                lastS = session.Distance;
                travelled += ds;
                if (!session.Timer.Running) continue;

                maxLateral = Mathf.Max(maxLateral, Mathf.Abs(session.Lateral));
                maxSpeed = Mathf.Max(maxSpeed, car.Speed);
                float gap = pos.y - path.HeightAt(session.Distance);
                maxGap = Mathf.Max(maxGap, Mathf.Abs(gap));
                if (laguna)
                {
                    Follow(ref cork, corkS, corkS + 140f, pos.y);
                    Follow(ref t6, t6S - 300f, t6S, pos.y);
                }
                // Trabado: en cada ventana de 10 s tiene que avanzar al menos 50 m.
                if (time >= checkTime)
                {
                    Assert.Greater(travelled - checkDistance, 50f, $"quedó trabado cerca de s = {session.Distance:F0} m");
                    checkDistance = travelled;
                    checkTime += 10f;
                }
            }

            string summary = "";
            foreach (LapResult lap in laps)
            {
                float sum = lap.Sectors[0] + lap.Sectors[1] + lap.Sectors[2];
                summary += $"V{lap.Number} {lap.Time:F2} s ({lap.Sectors[0]:F2} + {lap.Sectors[1]:F2} + {lap.Sectors[2]:F2}) {lap.InvalidReason}; ";
                Assert.IsTrue(lap.Valid, $"vuelta {lap.Number} inválida: {lap.InvalidReason}");
                Assert.AreEqual(lap.Time, sum, 1e-3f, "los sectores no suman el total");
            }
            Debug.Log($"[Piloto {id}] {summary}desvío lateral máx {maxLateral:F1} m, altura auto−pista máx {maxGap:F2} m, " +
                      $"vel. máx {maxSpeed * 3.6f:F0} km/h");
            Assert.AreEqual(2, laps[1].Number - laps[0].Number + 1, "las vueltas no son seguidas");
            Assert.Less(maxLateral, half, "se fue de la pista");
            Assert.Less(maxGap, 1.0f, "el auto se separó de la altura de la pista (cayó o voló)");
            Assert.Less(maxSpeed, MaxSpeed + 1f, "pasó el límite de 60 km/h");

            if (laguna)
            {
                Debug.Log($"[Laguna] Corkscrew: auto {cork.CarStart:F1} → {cork.CarEnd:F1} m, pista {cork.PathStart:F1} → {cork.PathEnd:F1} m; " +
                          $"T6: auto {t6.CarStart:F1} → {t6.CarEnd:F1} m, pista {t6.PathStart:F1} → {t6.PathEnd:F1} m");
                Assert.IsTrue(cork.Seen && t6.Seen, "no pasó por el Corkscrew o el T6");
                Assert.Greater(cork.CarStart - cork.CarEnd, 12f, "no bajó el Corkscrew");
                Assert.AreEqual(cork.PathStart - cork.PathEnd, cork.CarStart - cork.CarEnd, 1.0f, "la bajada del auto no sigue a la pista");
                Assert.Greater(t6.CarEnd - t6.CarStart, 5f, "no subió al T6");
                Assert.AreEqual(t6.PathEnd - t6.PathStart, t6.CarEnd - t6.CarStart, 1.0f, "la subida del auto no sigue a la pista");
            }
        }

        private void Follow(ref Climb c, float s0, float s1, float carY)
        {
            float s = path.WrapDistance(session.Distance);
            float a = path.WrapDistance(s0), b = path.WrapDistance(s1);
            bool inside = a < b ? s >= a && s <= b : s >= a || s <= b;
            if (!inside) return;
            if (!c.Seen)
            {
                c.Seen = true;
                c.CarStart = carY;
                c.PathStart = path.HeightAt(s);
            }
            c.CarEnd = carY;
            c.PathEnd = path.HeightAt(s);
        }

        [TestCase(TrackCatalog.OwnId)]
        [TestCase(TrackCatalog.LagunaSecaId)]
        public void FourWheelsOffInvalidatesTheLap(string id)
        {
            Build(id);
            while (!session.Timer.Running && time < 30f) Step();
            Assert.IsTrue(session.Timer.Running, "no arrancó el crono");
            Assert.IsFalse(session.Timer.CurrentInvalid);

            // Al pasto, del lado que tenga más lugar al salir de la meta.
            int i = Mathf.RoundToInt(session.Distance / path.Step);
            float side = TrackBuilder.FreeWidth(path, -1f)[i] >= TrackBuilder.FreeWidth(path, 1f)[i] ? -1f : 1f;
            float target = side * (def.Width * 0.5f + TrackBuilder.CurbWidth + 4f);
            bool wasOff = false;
            for (float t = 0f; t < 6f; t += Dt)
            {
                Step(target);
                wasOff |= session.OffTrack;
            }
            Debug.Log($"[Límites {id}] lateral {session.Lateral:F1} m, afuera {wasOff}, inválida {session.Timer.CurrentInvalid} ({session.Timer.InvalidReason})");
            Assert.IsTrue(wasOff, "nunca quedaron las 4 ruedas afuera");
            Assert.IsTrue(session.Timer.CurrentInvalid);
            Assert.AreEqual("4 ruedas afuera", session.Timer.InvalidReason);
        }

        /// <summary>Frenado (caja manual, freno a fondo) en la pendiente más empinada de Laguna Seca: deriva &lt; 5 cm en 5 s.</summary>
        [Test]
        public void BrakedOnSteepestLagunaSlopeHolds()
        {
            def = TrackCatalog.Get(TrackCatalog.LagunaSecaId);
            path = def.Path;
            UnityEngine.Physics.simulationMode = SimulationMode.Script;
            trackRoot = new GameObject("Track");
            TrackBuilder.Build(trackRoot.transform, def, path, default);

            // Pendiente con base de 10 m: (y(s+10) − y(s)) / 10.
            float steepS = 0f, steep = 0f;
            for (float s = 0f; s < path.Length; s += 1f)
            {
                float g = (path.HeightAt(s + 10f) - path.HeightAt(s)) / 10f;
                if (Mathf.Abs(g) > Mathf.Abs(steep)) { steep = g; steepS = s + 5f; }
            }
            Vector3 p = path.PositionAt(steepS);
            Spawn(p + Vector3.up * 0.05f, Quaternion.LookRotation(path.ForwardAt(steepS), Vector3.up));
            car.Powertrain.Automatic = false;   // con la automática, freno pisado y detenido pone reversa (R4)
            car.ExternalControls = new CarControls { Brake = 1f };
            for (float t = 0f; t < 1f; t += Dt) { car.Step(Dt); UnityEngine.Physics.Simulate(Dt); }   // se apoya

            Vector3 start = car.transform.position;
            for (float t = 0f; t < 5f; t += Dt) { car.Step(Dt); UnityEngine.Physics.Simulate(Dt); }
            float drift = (car.transform.position - start).magnitude;
            Debug.Log($"[Laguna pendiente] {steep * 100f:F1} % en s = {steepS:F0} m, deriva {drift * 100f:F2} cm");
            Assert.Less(drift, 0.05f);
        }
    }
}
