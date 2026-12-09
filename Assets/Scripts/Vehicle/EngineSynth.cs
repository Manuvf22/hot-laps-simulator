using System;

namespace HotLaps.Vehicle
{
    /// <summary>
    /// Sintetizador del motor (Fase 9c), sin archivos de audio. Corre en el hilo de audio: recibe rpm, carga y corte
    /// y genera muestras. La frecuencia de encendido de un 4 cilindros de 4 tiempos es f = rpm/60 · 4/2 = rpm/30 (Hz):
    /// cada vuelta del cigüeñal encienden dos cilindros. Se suman armónicos de f y medio orden (f/2) para el
    /// "rumble", más ruido de admisión que crece con el acelerador.
    /// </summary>
    public sealed class EngineSynth
    {
        public const int Cylinders = 4;
        private static readonly float[] Harmonics = { 1f, 0.55f, 0.35f, 0.22f, 0.12f, 0.07f };   // amplitud del armónico k = 1..6
        private const float HalfOrder = 0.35f;   // amplitud de f/2

        // Objetivos que escribe el hilo principal (se leen sin bloquear: un float es atómico)
        public volatile float TargetRpm = 850f;
        public volatile float TargetLoad;        // 0..1, acelerador efectivo
        public volatile float TargetGain;        // 0..1, volumen general (0 en pausa)

        private double phase;          // fase de f/2 (ciclos); los armónicos de f son múltiplos de 2·fase
        private float rpm = 850f, load, gain;
        private uint noiseState = 22222u;
        private float noiseLow;        // ruido filtrado (pasa bajos de un polo)

        /// <summary>Frecuencia de encendido (Hz) para unas rpm.</summary>
        public static float FiringFrequency(float rpm) => rpm / 60f * Cylinders / 2f;

        /// <summary>Llena el buffer intercalado de Unity con la misma señal en todos los canales.</summary>
        public void Fill(float[] data, int channels, int sampleRate)
        {
            float dt = 1f / sampleRate;
            // Suavizado por muestra para que no haya chasquidos: x += (objetivo − x)·(1 − e^(−dt/τ))
            float kRpm = 1f - (float)Math.Exp(-dt / 0.03f);
            float kLoad = 1f - (float)Math.Exp(-dt / 0.05f);
            float kNoise = 1f - (float)Math.Exp(-dt * 2f * Math.PI * 900f);   // corte del ruido en 900 Hz

            for (int i = 0; i < data.Length; i += channels)
            {
                rpm += (TargetRpm - rpm) * kRpm;
                load += (TargetLoad - load) * kLoad;
                gain += (TargetGain - gain) * kLoad;

                float f = FiringFrequency(Math.Max(rpm, 300f));
                phase += 0.5 * f * dt;
                if (phase > 1e6) phase -= Math.Floor(phase);
                double a = 2.0 * Math.PI * phase;   // ángulo de f/2

                float s = HalfOrder * (float)Math.Sin(a);
                for (int k = 0; k < Harmonics.Length; k++)
                    s += Harmonics[k] * (float)Math.Sin(2.0 * (k + 1) * a);

                // Ruido blanco (xorshift) filtrado: admisión y escape, más fuerte con carga
                noiseState ^= noiseState << 13; noiseState ^= noiseState >> 17; noiseState ^= noiseState << 5;
                float white = noiseState / (float)uint.MaxValue * 2f - 1f;
                noiseLow += (white - noiseLow) * kNoise;

                // Con carga el motor suena más fuerte y más áspero (saturación suave con tanh)
                float drive = 1f + 2.5f * load;
                float v = (float)Math.Tanh(s * 0.35f * drive) + noiseLow * (0.25f + 0.9f * load);
                v *= gain * (0.35f + 0.65f * load);

                for (int c = 0; c < channels; c++) data[i + c] = v;
            }
        }
    }
}
