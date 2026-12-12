using System;

namespace HotLaps.Vehicle
{
    /// <summary>
    /// Ruidos del auto generados por código: chillido de cubiertas, rodar sobre tierra y pasto, viento y golpe al tope de
    /// suspensión. El hilo principal pone los volúmenes (0..1) y el de audio llena el buffer.
    /// </summary>
    public sealed class CarSoundSynth
    {
        public float Squeal;       // 0..1
        public float Gravel;       // 0..1, rodando sobre tierra
        public float Grass;        // 0..1, rodando sobre pasto
        public float Wind;         // 0..1
        public float Volume;       // 0..1
        private float bump;        // pedido de golpe (0..1), lo consume el hilo de audio

        private float squeal, gravel, grass, wind;
        private float bumpLevel, bumpPhase, squealPhase, wobblePhase;
        private float low1, band1, lowGravel, lowGrass, lowWind, lowBump;
        private uint seed = 12345u;

        public void Bump(float strength) => bump = Math.Max(bump, Math.Min(1f, strength));

        // Ruido blanco en [−1, 1] (xorshift, sin reservar memoria en el hilo de audio)
        private float Noise()
        {
            seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5;
            return seed / (float)uint.MaxValue * 2f - 1f;
        }

        public void Fill(float[] data, int channels, int sampleRate)
        {
            float dt = 1f / sampleRate;
            float smooth = 1f - (float)Math.Exp(-dt / 0.04f);
            if (bump > 0f) { bumpLevel = Math.Max(bumpLevel, bump); bump = 0f; bumpPhase = 0f; }
            for (int i = 0; i < data.Length; i += channels)
            {
                squeal += (Squeal - squeal) * smooth;
                gravel += (Gravel - gravel) * smooth;
                grass += (Grass - grass) * smooth;
                wind += (Wind - wind) * smooth;
                float n = Noise(), sample = 0f;

                // Chillido: ruido por un filtro resonante (~900 Hz, Q alto) más un tono que ondula
                wobblePhase = (wobblePhase + 7f * dt) % 1f;
                float frequency = 880f + 90f * (float)Math.Sin(2 * Math.PI * wobblePhase) + 140f * squeal;
                float f = 2f * (float)Math.Sin(Math.PI * frequency * dt);
                low1 += f * band1;
                band1 += f * (n - low1 - 0.08f * band1);
                squealPhase = (squealPhase + frequency * dt) % 1f;
                sample += squeal * squeal * (0.035f * band1 + 0.10f * (float)Math.Sin(2 * Math.PI * squealPhase));

                // Tierra: ruido medio con piedritas sueltas; pasto: ruido grave y opaco
                lowGravel += (n - lowGravel) * 0.18f;
                float stones = Math.Abs(n) > 0.995f ? n * 2.5f : 0f;
                sample += gravel * (0.55f * lowGravel + 0.25f * stones);
                lowGrass += (n - lowGrass) * 0.05f;
                sample += grass * 0.9f * lowGrass;

                // Viento: ruido muy filtrado
                lowWind += (n - lowWind) * 0.025f;
                sample += wind * 1.3f * lowWind;

                // Golpe de tope: 65 Hz que se apaga en ~0,1 s más un chasquido grave
                if (bumpLevel > 0.001f)
                {
                    bumpPhase = (bumpPhase + 65f * dt) % 1f;
                    lowBump += (n - lowBump) * 0.1f;
                    sample += bumpLevel * (0.6f * (float)Math.Sin(2 * Math.PI * bumpPhase) + 0.5f * lowBump);
                    bumpLevel *= 1f - dt / 0.07f;
                }

                sample *= Volume;
                sample = Math.Max(-1f, Math.Min(1f, sample));
                for (int c = 0; c < channels; c++) data[i + c] = sample;
            }
        }
    }
}
