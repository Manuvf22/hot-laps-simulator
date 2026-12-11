using System;

namespace HotLaps.Physics
{
    /// <summary>Suspensión por rueda y barra estabilizadora (R3).</summary>
    public static class SuspensionModel
    {
        // Tope progresivo: empieza 2 cm antes del final del recorrido, F = k_tope · (x − x_tope)²
        public static float BumpStopStart => CarSpecs.SuspensionTravel - 0.02f;   // m
        public const float BumpStopRate = 5e7f;                                  // N/m²

        /// <summary>
        /// Fz = precarga + k·x + c·ẋ + F_barra + F_tope, nunca menor que 0.
        /// x = compresión respecto de la altura estática (m, positiva al comprimir),
        /// ẋ = velocidad de compresión (m/s). La precarga es la carga estática de la rueda,
        /// así cambiar el resorte no cambia la altura.
        /// </summary>
        public static float WheelLoad(float preload, float wheelRate, float damperRate,
            float compression, float compressionSpeed, float antiRollForce)
        {
            float f = preload + wheelRate * compression + damperRate * compressionSpeed + antiRollForce;
            if (compression > BumpStopStart)
            {
                float e = compression - BumpStopStart;
                f += BumpStopRate * e * e;
            }
            return MathF.Max(0f, f);
        }

        /// <summary>
        /// Barra: F = K_barra · (x_izq − x_der). Se suma a la izquierda y se resta a la derecha (N).
        /// Si una rueda está en el aire, su compresión cuenta como el recorrido completo extendido.
        /// </summary>
        public static float AntiRollForce(float antiRollRate, float compressionLeft, float compressionRight)
        {
            return antiRollRate * (compressionLeft - compressionRight);
        }
    }
}
