using System;
using HotLaps.Physics;
using NUnit.Framework;

namespace HotLaps.Tests
{
    /// <summary>Trazada de mínima curvatura sobre un óvalo: rectas de 400 m y curvas de 180° con R = 30 m, ancho 12 m.</summary>
    public class MinimumCurvatureTests
    {
        private const float Straight = 400f, Radius = 30f, HalfWidth = 6f, Step = 1f;
        private static float Limit => HalfWidth - MinimumCurvature.CarMargin;
        private static int CornerLength => (int)Math.Round(Math.PI * Radius / Step);
        private static int FirstCornerStart => (int)(Straight / Step);

        /// <summary>
        /// Central y vector a la derecha cada 1 m: recta hacia +z desde (0, 0), curva a la derecha con centro (30, 400),
        /// recta hacia −z por x = 60 y curva con centro (30, 0) de vuelta al origen.
        /// </summary>
        private static void Oval(out float[] px, out float[] pz, out float[] rx, out float[] rz)
        {
            int straight = (int)(Straight / Step), corner = CornerLength;
            int n = 2 * (straight + corner);
            px = new float[n]; pz = new float[n]; rx = new float[n]; rz = new float[n];
            for (int i = 0; i < n; i++)
            {
                int j = i;
                float x, z, fx, fz;
                if (j < straight) { x = 0f; z = j * Step; fx = 0f; fz = 1f; }
                else if ((j -= straight) < corner)
                {
                    float a = (float)Math.PI * j / corner;   // 0 → π, centro (30, 400)
                    x = Radius - Radius * (float)Math.Cos(a); z = Straight + Radius * (float)Math.Sin(a);
                    fx = (float)Math.Sin(a); fz = (float)Math.Cos(a);
                }
                else if ((j -= corner) < straight) { x = 2f * Radius; z = Straight - j * Step; fx = 0f; fz = -1f; }
                else
                {
                    j -= straight;
                    float a = (float)Math.PI * j / corner;   // centro (30, 0)
                    x = Radius + Radius * (float)Math.Cos(a); z = -Radius * (float)Math.Sin(a);
                    fx = -(float)Math.Sin(a); fz = -(float)Math.Cos(a);
                }
                px[i] = x; pz[i] = z;
                rx[i] = fz; rz[i] = -fx;   // derecha = arriba × adelante
            }
        }

        private static float[] SolveOval(out float[] px, out float[] pz, out float[] rx, out float[] rz)
        {
            Oval(out px, out pz, out rx, out rz);
            return MinimumCurvature.Solve(px, pz, rx, rz, Step, HalfWidth);
        }

        [Test]
        public void LineStaysInsideTheTrack()
        {
            float[] n = SolveOval(out _, out _, out _, out _);
            foreach (float x in n) Assert.LessOrEqual(Math.Abs(x), Limit + 1e-3f);
        }

        [Test]
        public void LineTouchesTheApexOnTheInside()
        {
            // En la mitad de la curva (que dobla a la derecha) la línea va pegada al borde de adentro: n ≈ +límite.
            float[] n = SolveOval(out _, out _, out _, out _);
            float apex = n[FirstCornerStart + CornerLength / 2];
            Assert.Greater(apex, 0.8f * Limit, $"n en el vértice = {apex:0.00} m");
        }

        [Test]
        public void LineEntersFromTheOutside()
        {
            // En los 100 m antes de la curva la línea se abre hacia el borde de afuera (izquierda, n negativo).
            float[] n = SolveOval(out _, out _, out _, out _);
            float widest = 0f;
            for (int i = FirstCornerStart - 100; i <= FirstCornerStart; i++) widest = Math.Min(widest, n[i]);
            Assert.Less(widest, -0.8f * Limit, $"n mínimo antes de la curva = {widest:0.00} m");
        }

        [Test]
        public void LineBendsLessThanTheCenterline()
        {
            // Curva de 180° con 4,7 m libres a cada lado: el mejor radio posible es 30 + 4,7 = 34,7 m (κ 13 % menor).
            float[] n = SolveOval(out float[] px, out float[] pz, out float[] rx, out float[] rz);
            var qx = new float[n.Length]; var qz = new float[n.Length];
            for (int i = 0; i < n.Length; i++) { qx[i] = px[i] + n[i] * rx[i]; qz[i] = pz[i] + n[i] * rz[i]; }
            float[] k = MinimumCurvature.Curvature(qx, qz, 3);
            float max = 0f;
            foreach (float x in k) max = Math.Max(max, Math.Abs(x));
            Assert.Less(max, 0.95f / Radius, $"κ máx de la línea = {max:0.0000} 1/m, central = {1f / Radius:0.0000}");
        }

        [Test]
        public void CurvatureOfCenterlineIsOneOverRadius()
        {
            Oval(out float[] px, out float[] pz, out _, out _);
            float[] k = MinimumCurvature.Curvature(px, pz, 3);
            Assert.AreEqual(1f / Radius, k[FirstCornerStart + CornerLength / 2], 0.02f / Radius);
        }

        [Test]
        public void CornerSpeedIsHigherOnTheLine()
        {
            float[] n = SolveOval(out float[] px, out float[] pz, out float[] rx, out float[] rz);
            var qx = new float[n.Length]; var qz = new float[n.Length];
            for (int i = 0; i < n.Length; i++) { qx[i] = px[i] + n[i] * rx[i]; qz[i] = pz[i] + n[i] * rz[i]; }
            var onLine = new RacingLine(MinimumCurvature.Curvature(qx, qz, 3), Step);
            var onCenter = new RacingLine(MinimumCurvature.Curvature(px, pz, 3), Step);
            float Min(float[] v) { float m = float.MaxValue; foreach (float x in v) m = Math.Min(m, x); return m; }
            Assert.Greater(Min(onLine.Speed), 1.03f * Min(onCenter.Speed));
        }
    }
}
