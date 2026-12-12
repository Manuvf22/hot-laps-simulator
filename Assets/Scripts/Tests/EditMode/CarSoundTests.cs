using System.Linq;
using HotLaps.Vehicle;
using NUnit.Framework;
using UnityEngine;

namespace HotLaps.Tests
{
    public class CarSoundTests
    {
        private static float Peak(System.Action<CarSoundSynth> set)
        {
            var synth = new CarSoundSynth { Volume = 1f };
            set(synth);
            var data = new float[48000];
            synth.Fill(data, 1, 48000);
            Assert.IsFalse(data.Any(float.IsNaN));
            return data.Max(Mathf.Abs);
        }

        [Test]
        public void EachNoiseSoundsOnlyWhenAsked()
        {
            Assert.AreEqual(0f, Peak(s => { }), 1e-6f);
            Assert.Greater(Peak(s => s.Squeal = 1f), 0.05f);
            Assert.Greater(Peak(s => s.Gravel = 1f), 0.05f);
            Assert.Greater(Peak(s => s.Grass = 1f), 0.05f);
            Assert.Greater(Peak(s => s.Wind = 1f), 0.05f);
            Assert.Greater(Peak(s => s.Bump(1f)), 0.05f);
        }

        [Test]
        public void CurbShakeGrowsWithSpeed()
        {
            Assert.AreEqual(0f, CameraRig.CurbShake(0f), 1e-6f);
            Assert.Greater(CameraRig.CurbShake(40f), CameraRig.CurbShake(10f));
        }
    }
}
