using HotLaps.Physics;
using UnityEngine;

namespace HotLaps.Vehicle
{
    /// <summary>
    /// Sonido del motor (Fase 9c/9d): pasa rpm, acelerador y corte de la planta motriz al generador de audio.
    /// Si hay loops grabados en Resources/Engine/&lt;auto&gt; (on_rpm / off_rpm) usa EngineSampler; si no, EngineSynth.
    /// En el corte la carga cae a casi nada, así se escucha el limitador.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class EngineAudio : MonoBehaviour
    {
        public CarController Car;
        [Range(0f, 1f)] public float Volume = 0.5f;

        public const string LoopFolder = "Engine";   // Resources/Engine/<id del auto>
        public float RecordingGain = 2.0f;           // los loops están normalizados más bajo que el sintetizador

        private readonly EngineSynth synth = new EngineSynth();
        private readonly EngineSampler sampler = new EngineSampler();
        private bool useSampler;

        /// <summary>true si suenan las grabaciones, false si suena el sintetizador.</summary>
        public bool UsingRecordings => useSampler;
        private int sampleRate;

        private void Awake()
        {
            if (Car == null) Car = GetComponent<CarController>();
            sampleRate = AudioSettings.outputSampleRate;
            synth.Sound = EngineSynth.ForCar(CarSpecs.Current.Id);
            LoadLoops();
            AudioSource source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;   // 2D: el auto del jugador suena igual con cualquier cámara
            source.Play();
        }

        private void Update()
        {
            if (Car == null) return;
            float rpm = Car.Powertrain.EngineRpm;
            float throttle = Car.LastControls.Throttle;
            bool cut = rpm >= CarSpecs.RedlineRpm - 50f && throttle > 0.3f;
            float load = cut ? 0.1f : throttle;
            float gain = Time.timeScale > 0f ? Volume * GameSettings.EngineVolume * 2f : 0f;   // opción 50 % = como antes
            synth.TargetRpm = sampler.TargetRpm = rpm;
            synth.TargetLoad = sampler.TargetLoad = load;
            synth.TargetGain = gain;
            sampler.TargetGain = gain * RecordingGain;
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            if (useSampler) sampler.Fill(data, channels, sampleRate);
            else synth.Fill(data, channels, sampleRate);
        }

        /// <summary>Carga los loops (tienen que importarse como "Decompress On Load" para poder leer las muestras).</summary>
        private void LoadLoops()
        {
            foreach (AudioClip clip in Resources.LoadAll<AudioClip>(LoopFolder + "/" + CarSpecs.Current.Id))
            {
                if (!EngineSampler.TryParseName(clip.name, out bool onLoad, out float rpm)) continue;
                if (clip.loadType != AudioClipLoadType.DecompressOnLoad) clip.LoadAudioData();
                var raw = new float[clip.samples * clip.channels];
                if (!clip.GetData(raw, 0)) continue;
                var mono = new float[clip.samples];
                for (int i = 0; i < clip.samples; i++)
                {
                    float sum = 0f;
                    for (int c = 0; c < clip.channels; c++) sum += raw[i * clip.channels + c];
                    mono[i] = sum / clip.channels;
                }
                sampler.Add(new EngineSampler.Loop { Rpm = rpm, OnLoad = onLoad, Samples = mono, SampleRate = clip.frequency });
            }
            useSampler = sampler.HasLoops;
        }
    }
}
