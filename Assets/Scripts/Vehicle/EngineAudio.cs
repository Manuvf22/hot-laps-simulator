using HotLaps.Physics;
using UnityEngine;

namespace HotLaps.Vehicle
{
    /// <summary>
    /// Sonido del motor (Fase 9c): pasa rpm, acelerador y corte de la planta motriz al sintetizador, que genera el
    /// audio en OnAudioFilterRead. En el corte la carga cae a casi nada, así se escucha el limitador.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class EngineAudio : MonoBehaviour
    {
        public CarController Car;
        [Range(0f, 1f)] public float Volume = 0.5f;

        private readonly EngineSynth synth = new EngineSynth();
        private int sampleRate;

        private void Awake()
        {
            if (Car == null) Car = GetComponent<CarController>();
            sampleRate = AudioSettings.outputSampleRate;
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
            synth.TargetRpm = rpm;
            synth.TargetLoad = cut ? 0.1f : throttle;
            synth.TargetGain = Time.timeScale > 0f ? Volume : 0f;
        }

        private void OnAudioFilterRead(float[] data, int channels) => synth.Fill(data, channels, sampleRate);
    }
}
