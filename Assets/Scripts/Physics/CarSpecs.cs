using System;

namespace HotLaps.Physics
{
    /// <summary>
    /// Datos fijos del Mazda MX-5 NA 1.6 (R1). Todo en SI.
    /// Los marcados "calibrable" se ajustaron con el banco de aceleraciÃƒÆ’Ã†â€™Ãƒâ€šÃ‚Â³n.
    /// </summary>
    public static class CarSpecs
    {
        public const float Gravity = 9.81f;

        // --- Auto real ---
        public const float Mass = 955f;
        public const float Wheelbase = 2.265f;
        public static readonly float[] GearRatios = { 3.136f, 1.888f, 1.330f, 1.000f, 0.814f };
        public const float ReverseRatio = 3.758f;

        // --- Motor ---
        // Curva de torque a plena carga: rpm -> Nm. Calibrable solo por debajo de 5000 rpm.
        public static readonly float[] TorqueCurveRpm = { 1000f, 2000f, 3000f, 4000f, 5500f, 6500f, 7200f };
        public static readonly float[] TorqueCurveNm = { 85f, 110f, 126f, 134f, 135f, 126f, 105f };
        public const float IdleRpm = 850f;
        public const float RedlineRpm = 7200f;
        public const float EngineInertia = 0.12f;      // kgÃƒÆ’Ã¢â‚¬Å¡Ãƒâ€šÃ‚Â·mÃƒÆ’Ã¢â‚¬Å¡Ãƒâ€šÃ‚Â²
        // Freno motor al soltar: T = 20 Nm + 0,004 Nm/rpm ÃƒÆ’Ã¢â‚¬Å¡Ãƒâ€šÃ‚Â· rpm
        public const float EngineBrakeBase = 20f;
        public const float EngineBrakePerRpm = 0.004f;

        // --- TransmisiÃƒÆ’Ã†â€™Ãƒâ€šÃ‚Â³n ---
        public const float FinalDrive = 4.30f;
        public const float DrivetrainEfficiency = 0.92f;   // calibrable 0,83ÃƒÆ’Ã‚Â¢ÃƒÂ¢Ã¢â‚¬Å¡Ã‚Â¬ÃƒÂ¢Ã¢â€šÂ¬Ã…â€œ0,92
        public const float ShiftTime = 0.25f;              // s, calibrable 0,25ÃƒÆ’Ã‚Â¢ÃƒÂ¢Ã¢â‚¬Å¡Ã‚Â¬ÃƒÂ¢Ã¢â€šÂ¬Ã…â€œ0,50
        public const float ClutchCapacity = 220f;          // Nm

        // --- Aire y rodadura ---
        public const float DragArea = 0.82f;               // CdÃƒÆ’Ã¢â‚¬Å¡Ãƒâ€šÃ‚Â·A en mÃƒÆ’Ã¢â‚¬Å¡Ãƒâ€šÃ‚Â², calibrable 0,60ÃƒÆ’Ã‚Â¢ÃƒÂ¢Ã¢â‚¬Å¡Ã‚Â¬ÃƒÂ¢Ã¢â€šÂ¬Ã…â€œ0,82
        public const float AirDensity = 1.20f;             // kg/mÃƒÆ’Ã¢â‚¬Å¡Ãƒâ€šÃ‚Â³
        public const float RollingCoefficient = 0.010f;    // calibrable 0,010ÃƒÆ’Ã‚Â¢ÃƒÂ¢Ã¢â‚¬Å¡Ã‚Â¬ÃƒÂ¢Ã¢â€šÂ¬Ã…â€œ0,016

        // --- Ruedas ---
        public const float WheelRadius = 0.289f;           // 185/60 R14
        public const float WheelInertia = 0.9f;            // kgÃƒÆ’Ã¢â‚¬Å¡Ãƒâ€šÃ‚Â·mÃƒÆ’Ã¢â‚¬Å¡Ãƒâ€šÃ‚Â² por rueda
        public const float TrackFront = 1.41f;
        public const float TrackRear = 1.43f;
        public const float MaxSteerAngle = 35f * (MathF.PI / 180f); // rad

        // --- Chasis ---
        public const float CgHeight = 0.46f;
        public const float PitchInertia = 1200f;           // kgÃƒÆ’Ã¢â‚¬Å¡Ãƒâ€šÃ‚Â·mÃƒÆ’Ã¢â‚¬Å¡Ãƒâ€šÃ‚Â²
        public const float YawInertia = 1350f;
        public const float RollInertia = 350f;

        // --- SuspensiÃƒÆ’Ã†â€™Ãƒâ€šÃ‚Â³n (en rueda) ---
        public const float MotionRatio = 0.72f;            // rigidez en rueda = k ÃƒÆ’Ã¢â‚¬Å¡Ãƒâ€šÃ‚Â· 0,72ÃƒÆ’Ã¢â‚¬Å¡Ãƒâ€šÃ‚Â²
        public const float DamperFront = 1500f;            // NÃƒÆ’Ã¢â‚¬Å¡Ãƒâ€šÃ‚Â·s/m
        public const float DamperRear = 1300f;
        public const float AntiRollFront = 8000f;          // N/m de diferencia entre ruedas
        public const float AntiRollRear = 4000f;
        public const float SuspensionTravel = 0.09f;       // ÃƒÆ’Ã¢â‚¬Å¡Ãƒâ€šÃ‚Â± m respecto de la altura estÃƒÆ’Ã†â€™Ãƒâ€šÃ‚Â¡tica

        // --- Frenos ---
        public const float BrakeTorqueTotal = 3200f;       // Nm entre las 4 ruedas al 100 %
        public const float HandbrakeTorque = 1200f;        // Nm por rueda trasera

        // --- NeumÃƒÆ’Ã†â€™Ãƒâ€šÃ‚Â¡tico (Pacejka) ---
        public const float LongB = 10f, LongC = 1.65f, LongE = 0.97f;
        public const float LatB = 9f, LatC = 1.30f, LatE = -0.5f;
        public const float RelaxationLengthLong = 0.30f;   // m
        public const float RelaxationLengthLat = 0.40f;    // m

        /// <summary>Carga estÃƒÆ’Ã†â€™Ãƒâ€šÃ‚Â¡tica de fÃƒÆ’Ã†â€™Ãƒâ€šÃ‚Â¡brica por rueda: Fz0 = mÃƒÆ’Ã¢â‚¬Å¡Ãƒâ€šÃ‚Â·g/4 (reparto 50/50).</summary>
        public const float NominalWheelLoad = Mass * Gravity / 4f;

        /// <summary>Torque a plena carga interpolado linealmente en la curva (Nm).</summary>
        public static float FullLoadTorque(float rpm)
        {
            float[] x = TorqueCurveRpm;
            float[] y = TorqueCurveNm;
            if (rpm <= x[0]) return y[0] * MathF.Max(0f, rpm / x[0]);
            for (int i = 1; i < x.Length; i++)
            {
                if (rpm <= x[i])
                {
                    float t = (rpm - x[i - 1]) / (x[i] - x[i - 1]);
                    return y[i - 1] + t * (y[i] - y[i - 1]);
                }
            }
            return y[y.Length - 1];
        }
    }
}
