using ChemExcel.ExcelDna;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChemExcel.Tests
{
    /// <summary>
    /// Excel cuts an answer that a cell cannot hold, and says nothing about it.
    /// </summary>
    [TestClass]
    public class CellTextTests
    {
        [TestMethod]
        public void WhatFitsIsLeftAlone()
        {
            string full = new string('1', 32767);

            Assert.AreEqual(full, CellText.Fit(full));
            Assert.AreEqual("CCO", CellText.Fit("CCO"));
            Assert.IsNull(CellText.Fit(null));
            Assert.IsFalse(CellText.IsWarning(full));
        }

        [TestMethod]
        public void WhatDoesNotFitBecomesAWarning()
        {
            string warning = CellText.Fit(new string('1', 40123));

            Assert.AreEqual("#TOO LONG: 40,123 characters; a cell holds 32,767", warning);
            Assert.IsTrue(CellText.IsWarning(warning));
            Assert.IsTrue(CellText.IsWarning(CellText.Fit(new string('1', 32768))));
        }

        [TestMethod]
        public void AWorkerSReasonIsAWarningToo()
        {
            Assert.IsTrue(CellText.IsWarning("#ERROR: No 3D coordinates could be generated."));
            Assert.IsTrue(CellText.IsWarning(CellText.Error("It took too long.")));
            Assert.IsFalse(CellText.IsWarning("C#N"));
        }

        [TestMethod]
        public void RunningOutOfTimeIsToldApartFromOtherReasons()
        {
            Assert.IsTrue(CellText.IsOutOfTime("#ERROR: RDKit_EmbedMolecule was stopped after 10 seconds."));
            Assert.IsFalse(CellText.IsOutOfTime("#ERROR: No 3D coordinates could be generated for this molecule."));
            Assert.IsFalse(CellText.IsOutOfTime("The bus was stopped after 10 seconds."));
        }

        [TestMethod]
        public void AWarningIsFoundAmongTheArguments()
        {
            string warning = CellText.Fit(new string('1', 40123));

            Assert.AreEqual(warning, CellText.WarningIn(new object[] { "CCO", 2.0, null, warning }));
            Assert.IsNull(CellText.WarningIn(new object[] { "CCO", 2.0, null }));
            Assert.IsNull(CellText.WarningIn(null));
        }
    }
}
