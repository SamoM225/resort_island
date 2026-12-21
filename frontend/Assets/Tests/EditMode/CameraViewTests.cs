using NUnit.Framework;
using ResortIsland.Resort;

namespace ResortIsland.Tests
{
    public class CameraViewTests
    {
        [TestCase(16f / 9f, 7f)]
        [TestCase(20f / 9f, 7f)]
        public void FittedSize_WideScreens_KeepTheDesignZoom(float aspect, float expected)
        {
            Assert.AreEqual(expected, CameraController.FittedSize(7f, aspect), 1e-4);
        }

        [Test]
        public void FittedSize_Tablet_ZoomsOutToTheSameIslandWidth()
        {
            float size = CameraController.FittedSize(7f, 4f / 3f);

            Assert.AreEqual(7f * 16f / 9f, size * 4f / 3f, 1e-4, "the visible width equals the 16:9 design width");
        }

        [TestCase(0f, 20f, 0f)]
        [TestCase(0.4f, 20f, 4f)]
        [TestCase(2f, 20f, 10f)]
        public void InsetShift_MovesTheViewByHalfOfTheCoveredPart(float covered, float viewWidth, float expected)
        {
            Assert.AreEqual(expected, CameraController.InsetShift(covered, viewWidth), 1e-4);
        }
    }
}
