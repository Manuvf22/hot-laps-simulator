using HotLaps.Physics;
using NUnit.Framework;

namespace HotLaps.Tests
{
    /// <summary>
    /// Los tests usan siempre el MX-5: sin esto tomaban el auto guardado en PlayerPrefs (el último elegido en el menú).
    /// </summary>
    [SetUpFixture]
    public class TestCarFixture
    {
        private CarData previous;

        [OneTimeSetUp]
        public void UseMx5()
        {
            previous = CarSpecs.Current;
            CarSpecs.Current = CarData.Mx5;
        }

        [OneTimeTearDown]
        public void Restore() => CarSpecs.Current = previous;
    }
}
