using ChemExcel.AddIn;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChemExcel.Tests
{
    /// <summary>
    /// The settings decide how every picture is drawn, so what they say when they are
    /// damaged or missing matters as much as what they say when they are right.
    /// </summary>
    [TestClass]
    public class ChemSettingsTests
    {
        [TestMethod]
        public void SettingsOfAProductNobodyHasUsedAreTheDefaults()
        {
            ChemSettings settings = ChemSettings.Load("ChemExcel-Tests-" + System.Guid.NewGuid().ToString("N"));

            Assert.AreEqual("Color on White", settings.ColoringStyle);
            Assert.AreEqual("SVG", settings.ImageType);
            Assert.AreEqual(300, settings.MinimumEdgePixels);
        }

        [TestMethod]
        public void AColoringStyleIsSplitIntoItsForegroundAndBackground()
        {
            ChemSettings settings = Defaults();

            settings.ColoringStyle = "Black on Transparent";
            Assert.AreEqual("Black", settings.Foreground);
            Assert.AreEqual("Transparent", settings.Background);
            Assert.IsTrue(settings.BackgroundIsTransparent);

            settings.ColoringStyle = "Color on White";
            Assert.AreEqual("Color", settings.Foreground);
            Assert.AreEqual("White", settings.Background);
            Assert.IsFalse(settings.BackgroundIsTransparent);
        }

        [TestMethod]
        public void TheImageTypeBecomesTheFileExtension()
        {
            ChemSettings settings = Defaults();

            settings.ImageType = "PNG";
            Assert.AreEqual(".png", settings.ImageExtension);
        }

        [TestMethod]
        public void ACalculationHasTenSecondsUnlessToldOtherwise()
        {
            ChemSettings settings = Defaults();
            Assert.AreEqual(System.TimeSpan.FromSeconds(10), settings.CalculationLimit);

            settings.CalculationTimeoutSeconds = 0;
            Assert.AreEqual(System.Threading.Timeout.InfiniteTimeSpan, settings.CalculationLimit);
        }

        [TestMethod]
        public void ResetPutsEverythingBack()
        {
            ChemSettings settings = Defaults();
            settings.ColoringStyle = "White on Black";
            settings.ImageType = "PNG";
            settings.MinimumEdgePixels = 1000;

            settings.Reset();

            Assert.AreEqual("Color on White", settings.ColoringStyle);
            Assert.AreEqual("SVG", settings.ImageType);
            Assert.AreEqual(300, settings.MinimumEdgePixels);
        }

        private static ChemSettings Defaults()
        {
            return ChemSettings.Load("ChemExcel-Tests-" + System.Guid.NewGuid().ToString("N"));
        }
    }
}
