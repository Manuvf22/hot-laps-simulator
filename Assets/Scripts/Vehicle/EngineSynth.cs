using System;

namespace HotLaps.Vehicle
{
    /// <summary>
    /// Sintetizador del motor (Fase 9c), sin archivos de audio. Corre en el hilo de audio: recibe rpm, carga y corte
    /// y genera muestras. La frecuencia de encendido de un 4 cilindros de 4 tiempos es f = rpm/60 · 4/2 = rpm/30 (Hz):
    /// cada vuelta del cigüeñal encienden dos cilindros. Se suman armónicos de f y medio orden (f/2) para el
    /// "rumble". El acelerador cambia el timbre (más armónicos altos), no el volumen: soltando, el motor sigue
    /// sonando igual de cerca. Un poco de ruido grave pulsado con cada encendido da la textura del escape.
    /// Cada auto tiene su Profile: el B6 del MX-5 es grave y redondo; el S14 del M3 E30 (mariposas individuales,
    /// 16 válvulas) suena más metálico y con el rugido de la admisión, que crece con el acelerador.
    /// </summary>
    public sealed class EngineSynth
    {
        public const int Cylinders = 4;

        public sealed class Profile
        {
            public float[] Harmonics;      // amplitud del armónico k = 1..n de f
            public float HalfOrder;        // amplitud de f/2
            public float ExhaustNoise;     // ruido grave pulsado del escape
            public float ExhaustCutoff;    // Hz, corte del pasa bajos del ruido del escape
            public float Drive;            // saturación con carga: drive = 1 + Drive·carga
            public float IntakeNoise;      // rugido de admisión (ruido pasa banda), escala con la carga
            public float IntakeOrder;      // centro del pasa banda = IntakeOrder·f (Hz)
            public float IntakeQ;          // selectividad del pasa banda
        }

        /// <summary>Mazda B6 1.6: el sonido de la Fase 9c, sin cambios.</summary>
        public static readonly Profile Mx5 = new Profile
        {
            Harmonics = new[] { 1f, 0.55f, 0.35f, 0.22f, 0.12f, 0.07f },
            HalfOrder = 0.35f, ExhaustNoise = 1f, ExhaustCutoff = 250f, Drive = 2.5f,
            IntakeNoise = 0f, IntakeOrder = 4f, IntakeQ = 2f
        };

        /// <summary>
        /// BMW S14 2.5: menos medio orden (cigüeñal de carreras, encendido más parejo), armónicos 2 a 5 más fuertes
        /// (timbre metálico), escape más áspero y la admisión de las mariposas individuales alrededor de 3·f.
        /// </summary>
        public static readonly Profile E30 = new Profile
        {
            Harmonics = new[] { 0.85f, 0.75f, 0.6f, 0.45f, 0.3f, 0.18f, 0.1f, 0.05f },
            HalfOrder = 0.18f, ExhaustNoise = 1.4f, ExhaustCutoff = 600f, Drive = 4f,
            IntakeNoise = 0.35f, IntakeOrder = 3f, IntakeQ = 3f
        };

        public static Profile ForCar(string id) => id == "e30" ? E30 : Mx5;

        public Profile Sound = Mx5;   // se elige una vez al crear el auto, antes de que corra el audio

        // Objetivos que escribe el hilo principal (se leen sin bloquear: un float es atómico)
        public volatile float TargetRpm = 850f;
        public volatile float TargetLoad;        // 0..1, acelerador efectivo
        public volatile float TargetGain;        // 0..1, volumen general (0 en pausa)

        private double phase;          // fase de f/2 (ciclos); los armónicos de f son múltiplos de 2·fase
        private float rpm = 850f, load, gain;
        private uint noiseState = 22222u;
        private float noiseLow;        // ruido filtrado (pasa bajos de un polo, grave)
        private float bandLow, bandBand;   // estados del filtro de variable de estado (admisión)

        /// <summary>Frecuencia de encendido (Hz) para unas rpm.</summary>
        public static float FiringFrequency(float rpm) => rpm / 60f * Cylinders / 2f;

        /// <summary>Llena el buffer intercalado de Unity con la misma señal en todos los canales.</summary>
        public void Fill(float[] data, int channels, int sampleRate)
        {
            Profile p = Sound;
            float dt = 1f / sampleRate;
            // Suavizado por muestra para que no haya chasquidos: x += (objetivo − x)·(1 − e^(−dt/τ))
            float kRpm = 1f - (float)Math.Exp(-dt / 0.03f);
            float kLoad = 1f - (float)Math.Exp(-dt / 0.05f);
            float kNoise = 1f - (float)Math.Exp(-dt * 2f * Math.PI * p.ExhaustCutoff);

            for (int i = 0; i < data.Length; i += channels)
            {
                rpm += (TargetRpm - rpm) * kRpm;
                load += (TargetLoad - load) * kLoad;
                gain += (TargetGain - gain) * kLoad;

                float f = FiringFrequency(Math.Max(rpm, 300f));
                phase += 0.5 * f * dt;
                if (phase > 1e6) phase -= Math.Floor(phase);
                double a = 2.0 * Math.PI * phase;   // ángulo de f/2

                float s = p.HalfOrder * (float)Math.Sin(a);
                for (int k = 0; k < p.Harmonics.Length; k++)
                    s += p.Harmonics[k] * (float)Math.Sin(2.0 * (k + 1) * a);

                // Ruido grave (xorshift filtrado) que solo suena en el pulso de cada encendido: textura del escape,
                // no un "viento" continuo. Pulso = max(0, sen(2·ángulo))², uno por encendido.
                noiseState ^= noiseState << 13; noiseState ^= noiseState >> 17; noiseState ^= noiseState << 5;
                float white = noiseState / (float)uint.MaxValue * 2f - 1f;
                noiseLow += (white - noiseLow) * kNoise;
                float pulse = Math.Max(0f, (float)Math.Sin(2.0 * a));
                float exhaust = p.ExhaustNoise * noiseLow * pulse * pulse * (0.4f + 0.6f * load);

                // Admisión: filtro de variable de estado (Chamberlin) con centro fc = IntakeOrder·f.
                // g = 2·sen(π·fc/fs); paso alto = x − bajo − band/Q; band += g·alto; bajo += g·band.
                float intake = 0f;
                if (p.IntakeNoise > 0f)
                {
                    float fc = Math.Min(p.IntakeOrder * f, 0.2f * sampleRate);
                    float g = 2f * (float)Math.Sin(Math.PI * fc / sampleRate);
                    float high = white - bandLow - bandBand / p.IntakeQ;
                    bandBand += g * high;
                    bandLow += g * bandBand;
                    intake = p.IntakeNoise * bandBand * load * (0.6f + 0.4f * pulse);
                }

                // Con carga el motor suena más áspero (saturación suave con tanh); la ganancia de salida
                // compensa la compresión de tanh para que el volumen quede casi igual con o sin acelerador.
                float drive = 1f + p.Drive * load;
                float v = (float)Math.Tanh(s * 0.35f * drive) / (float)Math.Tanh(0.35f * drive) * 0.8f + exhaust + intake;
                v *= gain * (0.85f + 0.15f * load);

                for (int c = 0; c < channels; c++) data[i + c] = v;
            }
        }
    }
}
