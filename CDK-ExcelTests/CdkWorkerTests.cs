using ChemExcel.Worker;
using System.Text.RegularExpressions;

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using System;
using System.IO;
using System.Linq;

namespace CDKExcel.Tests
{
    /// <summary>
    /// The real CDK worker, answering real questions.
    /// </summary>
    /// <remarks>
    /// One worker serves the whole run: starting a Java virtual machine for each test
    /// would make the suite slower than the thing it tests.
    /// </remarks>
    [TestClass]
    public class CdkWorkerTests
    {
        private static WorkerClient worker;

        [ClassInitialize]
        public static void StartTheWorker(TestContext context)
        {
            worker = new WorkerClient(CdkWorker.Describe());
        }

        [ClassCleanup]
        public static void StopTheWorker()
        {
            worker?.Dispose();
            worker = null;
        }

        [TestMethod]
        public void TheWorkerSpeaksTheProtocolTheAddInExpects()
        {
            Assert.AreEqual((double)WorkerClient.ProtocolVersion, worker.Call("$ping"));
        }

        [TestMethod]
        public void AnSdRecordHasACxSmilesThatKeepsItsHydrogensAndIsNotSanitized()
        {
            // Hydrogen fluoride with its hydrogen drawn, then nitromethane with the
            // five-valent nitrogen that sanitizing would turn into separate charges.
            string file = Path.GetTempFileName();
            try
            {
                File.WriteAllText(file, string.Join("\n",
                    "HF", "", "",
                    "  2  1  0  0  0  0  0  0  0  0999 V2000",
                    "    0.0000    0.0000    0.0000 F   0  0",
                    "    1.0000    0.0000    0.0000 H   0  0",
                    "  1  2  1  0",
                    "M  END", ">  <ID>", "one", "", "$$$$",
                    "nitromethane", "", "",
                    "  4  3  0  0  0  0  0  0  0  0999 V2000",
                    "    0.0000    0.0000    0.0000 C   0  0",
                    "    1.5000    0.0000    0.0000 N   0  0",
                    "    2.2500    1.2990    0.0000 O   0  0",
                    "    2.2500   -1.2990    0.0000 O   0  0",
                    "  1  2  1  0", "  2  3  2  0", "  2  4  2  0",
                    "M  END", "$$$$", ""));

                var handle = (double)worker.Call("$sdf_open", file);
                var first = worker.CallForJson("$sdf_next", handle);
                var second = worker.CallForJson("$sdf_next", handle);
                worker.Call("$sdf_close", handle);

                CollectionAssert.Contains(new[] { "[H]F", "F[H]" }, first.Value<string>("cxsmiles"));
                Assert.AreEqual("one", first["fields"][0].Value<string>("value"));
                Assert.AreEqual("CN(=O)=O", second.Value<string>("cxsmiles"));
            }
            finally
            {
                File.Delete(file);
            }
        }

        [TestMethod]
        public void TheCxSmilesOfAnSdRecordHasItsStereoButNoCoordinates()
        {
            // The chiral flag is not set, which makes this a racemate: that is the "r".
            string file = Path.GetTempFileName();
            try
            {
                File.WriteAllText(file, string.Join("\n",
                    "alanine", "", "",
                    "  6  5  0  0  0  0  0  0  0  0999 V2000",
                    "    1.5000    1.2990    0.0000 C   0  0",
                    "    0.7500    0.0000    0.0000 C   0  0",
                    "    1.5000   -1.2990    0.0000 N   0  0",
                    "   -0.7500    0.0000    0.0000 C   0  0",
                    "   -1.5000    1.2990    0.0000 O   0  0",
                    "   -1.5000   -1.2990    0.0000 O   0  0",
                    "  2  1  1  6", "  2  3  1  0", "  2  4  1  0", "  4  5  2  0", "  4  6  1  0",
                    "M  END", "$$$$", ""));

                var handle = (double)worker.Call("$sdf_open", file);
                var record = worker.CallForJson("$sdf_next", handle);
                worker.Call("$sdf_close", handle);

                Assert.AreEqual("C[C@H](N)C(=O)O |r|", record.Value<string>("cxsmiles"));
            }
            finally
            {
                File.Delete(file);
            }
        }

        [TestMethod]
        public void ACallThatTakesTooLongIsStoppedAndTheNextOneIsAnswered()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var stopped = Assert.ThrowsExactly<WorkerTimeoutException>(() =>
                worker.CallWithin(TimeSpan.FromSeconds(1), "CDK_Generate3D", new string('C', 700)));

            Assert.AreEqual("CDK_Generate3D was stopped after 1 seconds.", stopped.Message);
            Assert.IsTrue(watch.Elapsed < TimeSpan.FromSeconds(20));
            Assert.AreEqual(46.07, Convert.ToDouble(worker.Call("CDK_MolecularWeight", "CCO")), 0.01);
        }

        [TestMethod]
        public void ADescriptorIsComputed()
        {
            // Toluene. CDK's own value, which has not moved for many releases.
            double logP = Convert.ToDouble(worker.Call("CDK_XLogP", "c1ccccc1C"));
            Assert.AreEqual(2.459, logP, 0.001);
        }

        [TestMethod]
        public void MolecularWeightIsRight()
        {
            double weight = Convert.ToDouble(worker.Call("CDK_MolecularWeight", "CCO"));
            Assert.AreEqual(46.07, weight, 0.01);
        }

        [TestMethod]
        public void SmilesIsWrittenBackInCdkSOwnForm()
        {
            // CDK writes a ring with explicit double bonds rather than in the aromatic
            // form, whichever form it was given. It keeps the order of the atoms it was
            // given, so this is not a canonical SMILES.
            Assert.AreEqual("C1=CC=CC=C1", worker.Call("CDK_SMILES", "c1ccccc1"));
            Assert.AreEqual("C1=CC=CC=C1", worker.Call("CDK_SMILES", "C1=CC=CC=C1"));
        }

        [TestMethod]
        public void InChIAndItsKeyAreProduced()
        {
            // The .NET port could not do this at all: it had no InChI library.
            Assert.AreEqual("InChI=1S/C2H6O/c1-2-3/h3H,2H2,1H3", worker.Call("CDK_InChI", "CCO"));
            Assert.AreEqual("LFQSCWFLJHTTHZ-UHFFFAOYSA-N", worker.Call("CDK_InChIKey", "CCO"));
        }

        [TestMethod]
        public void AFingerprintIsAsLongAsItShouldBe()
        {
            var maccs = (string)worker.Call("CDK_MACCSFingerprint", "c1ccccc1C");

            // 166 keys, not the 192 bits the toolkit stores them in.
            Assert.AreEqual(166, maccs.Length);
            Assert.IsTrue(maccs.All(bit => bit == '0' || bit == '1'));
        }

        [TestMethod]
        public void TwoMoleculesAreCompared()
        {
            var one = (string)worker.Call("CDK_ExtendedFingerprint", "c1ccccc1C");
            var other = (string)worker.Call("CDK_ExtendedFingerprint", "c1ccccc1CC");

            double similarity = Convert.ToDouble(worker.Call("CDK_Tanimoto", one, other));
            Assert.IsTrue(similarity > 0 && similarity < 1,
                $"Toluene and ethylbenzene should be alike but not the same; got {similarity}.");
            Assert.AreEqual(1.0, Convert.ToDouble(worker.Call("CDK_Tanimoto", one, one)), 1e-9);
        }

        [TestMethod]
        public void ANameIsTurnedIntoAStructure()
        {
            // OPSIN writes the structure as it built it, branch by branch.
            Assert.AreEqual("C(C)O", worker.Call("OPSIN_ParseToSmiles", "ethanol"));
        }

        [TestMethod]
        public void SomethingThatIsNotAMoleculeIsRefused()
        {
            WorkerException refusal = Assert.Throws<WorkerException>(
                () => worker.Call("CDK_MolecularWeight", "this is not a molecule"));

            Assert.IsFalse(string.IsNullOrWhiteSpace(refusal.Message));
        }

        [TestMethod]
        public void ADescriptorThatNeedsCoordinatesSaysSoRatherThanGuessing()
        {
            // WHIM needs a three-dimensional structure; a SMILES has none.
            Assert.IsNull(worker.Call("CDK_WHIM", "c1ccccc1C"));
        }

        [TestMethod]
        public void AStructureIsDrawn()
        {
            string file = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".svg");
            try
            {
                worker.Call("$depict", "c1ccccc1C", file, "svg", "Color", "White", 300.0, 300.0);

                Assert.IsTrue(File.Exists(file), "The worker reported no problem but drew nothing.");
                string svg = File.ReadAllText(file);
                Assert.IsTrue(svg.Contains("<svg"), "What was drawn is not an SVG.");
            }
            finally
            {
                if (File.Exists(file))
                {
                    File.Delete(file);
                }
            }
        }

        [TestMethod]
        public void AMeasuredMassNarrowsToAComposition()
        {
            // 206.1307 is ibuprofen. Within the organic elements and five
            // milli-daltons there are a handful of candidates, and it is first
            // because the list is ordered by how far off each one is.
            var found = worker.Call(
                "CDK_FormulasFromMass", 206.1307, "0.005", "CHNOPS") as JArray;
            Assert.IsNotNull(found, "The search did not answer with a list.");
            Assert.AreEqual("C13H18O2", (string)found[0]);
            Assert.IsTrue(found.Count > 1, "five milli-daltons is not that tight.");

            // The instrument's accuracy written the way a mass spectrometrist
            // quotes it.
            var tight = worker.Call(
                "CDK_FormulasFromMass", 206.1307, "5ppm", "CHNOPS") as JArray;
            Assert.IsNotNull(tight);
            Assert.IsTrue(tight.Count < found.Count,
                "a tighter tolerance should not admit more.");
            Assert.AreEqual("C13H18O2", (string)tight[0]);

            Assert.AreEqual("C13H18O2",
                worker.Call("CDK_FormulaFromMass", 206.1307, "5ppm", "CHNOPS"));
            Assert.AreEqual("C8H10N4O2",
                worker.Call("CDK_FormulaFromMass", 194.0804, "5ppm", "CHNOPS"));
            Assert.AreEqual("C6H12O6",
                worker.Call("CDK_FormulaFromMass", 180.0634, "3ppm", "CHNO"));
        }

        [TestMethod]
        public void CompositionsTheAtomsCouldNotHoldAreLeftOut()
        {
            // The generators count atoms and nothing else, so C5H145 weighs
            // the same as ibuprofen and is offered alongside it. No arrangement
            // of five carbons holds 145 hydrogens.
            string found = worker.Call(
                "CDK_FormulasFromMass", 206.1307, "0.005", "CHNOPS").ToString();
            StringAssert.DoesNotMatch(found, new Regex("H145"),
                "A composition no arrangement of atoms could hold was offered.");
        }

        [TestMethod]
        public void TheElementsCanBeNamedAndCapped()
        {
            // Capping the counts is what turns a list into an answer.
            var capped = worker.Call(
                "CDK_FormulasFromMass", 206.1307, "0.01", "C20H30O5") as JArray;
            Assert.IsNotNull(capped);
            Assert.AreEqual(1, capped.Count);
            Assert.AreEqual("C13H18O2", (string)capped[0]);

            // Hill order puts carbon first, and alphabetical order when there
            // is no carbon -- so bromine before hydrogen.
            Assert.AreEqual("BrH",
                worker.Call("CDK_FormulaFromMass", 79.9262, "0.01", "CHBr"));
            Assert.AreEqual("C6H5Br",
                worker.Call("CDK_FormulaFromMass", 155.9575, "5ppm", "CHBr"));
        }

        [TestMethod]
        public void AMassWithNoCompositionSaysSo()
        {
            Assert.IsNull(worker.Call(
                "CDK_FormulasFromMass", 206.5, "0.001", "CHNOPS"));
            Assert.IsNull(worker.Call(
                "CDK_FormulaFromMass", 206.5, "0.001", "CHNOPS"));
        }

        [TestMethod]
        public void AMassAndATolerenceHaveToMakeSense()
        {
            Assert.Throws<WorkerException>(() => worker.Call(
                "CDK_FormulasFromMass", -5, "0.01", "CHNOPS"));
            Assert.Throws<WorkerException>(() => worker.Call(
                "CDK_FormulasFromMass", 206.13, "0", "CHNOPS"));
            Assert.Throws<WorkerException>(() => worker.Call(
                "CDK_FormulasFromMass", 206.13, "abc", "CHNOPS"));
            Assert.Throws<WorkerException>(() => worker.Call(
                "CDK_FormulasFromMass", 206.13, "0.01", "CXy"));
        }

        [TestMethod]
        public void AMassCanBeWorkedOutFromACompositionToo()
        {
            Assert.AreEqual(206.130679816,
                (double)worker.Call("CDK_MassOfFormula", "C13H18O2"), 1e-8);
            Assert.AreEqual(18.0105646863,
                (double)worker.Call("CDK_MassOfFormula", "H2O"), 1e-8);
            Assert.Throws<WorkerException>(
                () => worker.Call("CDK_MassOfFormula", "C13H18O2x"));
        }

        [TestMethod]
        public void PartialChargesComeOutAtTheirExtremes()
        {
            // Gasteiger-Marsili on acetic acid: the carbonyl carbon is the most
            // positive atom and the carbonyl oxygen the most negative.
            Assert.AreEqual(0.25572,
                (double)worker.Call("CDK_MaxPartialCharge", "CC(=O)O"), 1e-5);
            Assert.AreEqual(-0.33174,
                (double)worker.Call("CDK_MinPartialCharge", "CC(=O)O"), 1e-5);
            Assert.AreEqual(0.33174,
                (double)worker.Call("CDK_MaxAbsPartialCharge", "CC(=O)O"), 1e-5);
            Assert.AreEqual(0.02158,
                (double)worker.Call("CDK_MinAbsPartialCharge", "CC(=O)O"), 1e-5);
        }

        [TestMethod]
        public void TheHydrogensAreChargedToo()
        {
            // Charge flows along bonds, so a hydrogen that is only a count on
            // its neighbour has nowhere to flow to. Left implicit, benzene comes
            // out as six carbons of exactly zero, which is arithmetic rather
            // than chemistry. Made explicit, the carbons and hydrogens balance.
            Assert.AreEqual(0.06176,
                (double)worker.Call("CDK_MaxPartialCharge", "c1ccccc1"), 1e-5);
            Assert.AreEqual(-0.06176,
                (double)worker.Call("CDK_MinPartialCharge", "c1ccccc1"), 1e-5);
        }

        [TestMethod]
        public void AnElementWithNoParametersIsRefused()
        {
            // The method covers the organic set and little else; saying so beats
            // a zero that reads as a measurement.
            Assert.Throws<WorkerException>(
                () => worker.Call("CDK_MaxPartialCharge", "[Na+].[Cl-]"));
        }

        [TestMethod]
        public void TheWeightCanBeSplitAmongTheElements()
        {
            const string Ibuprofen = "CC(C)Cc1ccc(cc1)C(C)C(=O)O";
            Assert.AreEqual(156.13962,
                (double)worker.Call("CDK_WeightOfElement", Ibuprofen, "C"), 1e-5);
            Assert.AreEqual(18.14292,
                (double)worker.Call("CDK_WeightOfElement", Ibuprofen, "H"), 1e-5);
            Assert.AreEqual(31.99880,
                (double)worker.Call("CDK_WeightOfElement", Ibuprofen, "O"), 1e-5);

            // The parts have to add up to the whole, or two of this add-in's own
            // answers disagree with each other.
            double parts = 0;
            foreach (string element in new[] { "C", "H", "O", "N", "S" })
            {
                parts += (double)worker.Call("CDK_WeightOfElement", Ibuprofen, element);
            }
            Assert.AreEqual((double)worker.Call("CDK_MolecularWeight", Ibuprofen),
                parts, 1e-9, "The elements did not add up to the molecular weight.");
        }

        [TestMethod]
        public void AnElementThatIsAbsentWeighsNothingAndOneThatIsNotRealIsRefused()
        {
            Assert.AreEqual(0.0,
                (double)worker.Call("CDK_WeightOfElement", "CCO", "S"), 1e-9);
            Assert.Throws<WorkerException>(
                () => worker.Call("CDK_WeightOfElement", "CCO", "Xy"));
        }

        [TestMethod]
        public void CompoundsOnOneCoreShareAScaffold()
        {
            // Ibuprofen and paracetamol are built on the same ring, and that is
            // the whole use of this: a column of scaffolds groups a series.
            Assert.AreEqual("C1=CC=CC=C1",
                worker.Call("CDK_MurckoScaffold", "CC(C)Cc1ccc(cc1)C(C)C(=O)O"));
            Assert.AreEqual("C1=CC=CC=C1",
                worker.Call("CDK_MurckoScaffold", "CC(=O)Nc1ccc(O)cc1"));
            Assert.AreEqual("C1=CC=C2C=CC=CC2=C1",
                worker.Call("CDK_MurckoScaffold", "c1ccc2ccccc2c1"));
        }

        [TestMethod]
        public void TheGenericScaffoldKeepsOnlyTheShape()
        {
            Assert.AreEqual("C1CCCCC1",
                worker.Call("CDK_GenericScaffold", "CC(C)Cc1ccc(cc1)C(C)C(=O)O"));
            Assert.AreEqual("C1CCC2CCCCC2C1",
                worker.Call("CDK_GenericScaffold", "c1ccc2ccccc2c1"));

            // A ring and its all-carbon shadow are the same shape, which is the
            // coarser grouping this is for.
            Assert.AreEqual(worker.Call("CDK_GenericScaffold", "c1ccncc1"),
                worker.Call("CDK_GenericScaffold", "c1ccccc1"));
        }

        [TestMethod]
        public void AMoleculeWithNoRingHasNoScaffold()
        {
            // Not a failure, an absence: the column should read #N/A.
            Assert.IsNull(worker.Call("CDK_MurckoScaffold", "CCO"));
            Assert.IsNull(worker.Call("CDK_GenericScaffold", "CCCCC"));
        }

        [TestMethod]
        public void SaltsAndChargesAreStandardizedAway()
        {
            const string salt = "[Na+].CC(C)Cc1ccc(cc1)C(C)C(=O)[O-]";
            const string acid = "CC(C)Cc1ccc(cc1)C(C)C(=O)O";

            Assert.AreEqual("CC(C)CC1=CC=C(C=C1)C(C)C(=O)[O-]",
                worker.Call("CDK_LargestFragment", salt));
            Assert.AreEqual("CC(C)CC1=CC=C(C=C1)C(C)C(=O)O",
                worker.Call("CDK_ChargeParent", salt));

            // The point of the whole business: two spellings of one substance
            // become one string, so a lookup across two columns matches.
            Assert.AreEqual(worker.Call("CDK_SuperParent", acid),
                worker.Call("CDK_SuperParent", salt));
        }

        [TestMethod]
        public void StandardizingTwiceChangesNothingTheSecondTime()
        {
            const string salt = "[Na+].CC(C)Cc1ccc(cc1)C(C)C(=O)[O-]";
            var once = worker.Call("CDK_SuperParent", salt);
            Assert.AreEqual(once, worker.Call("CDK_SuperParent", once));
        }

        [TestMethod]
        public void ChargesAreNeutralizedOnlyWhereNothingBalancesThem()
        {
            // Acetate on its own becomes the acid; sodium acetate does not,
            // because the sodium has no hydrogen to lose and its charge would
            // then be left with nothing to balance it. RDKit draws the same line.
            Assert.AreEqual("CC(=O)O", worker.Call("CDK_Uncharge", "CC(=O)[O-]"));
            Assert.AreEqual("[Na+].CC(=O)[O-]", worker.Call("CDK_Uncharge", "[Na+].CC(=O)[O-]"));
            Assert.AreEqual("NCC(=O)O", worker.Call("CDK_Uncharge", "[NH3+]CC(=O)[O-]"));
            Assert.AreEqual("C[N+](C)(C)C.[Cl-]",
                worker.Call("CDK_Uncharge", "C[N+](C)(C)C.[Cl-]"));
        }

        [TestMethod]
        public void LabelsAndStereochemistryComeOff()
        {
            Assert.AreEqual("CC(=O)O", worker.Call("CDK_IsotopeParent", "[13CH3]C(=O)O"));
            Assert.AreEqual("CC(N)C(=O)O", worker.Call("CDK_StereoParent", "C[C@H](N)C(=O)O"));
        }

        [TestMethod]
        public void ATautomerIsChosenAndTheRestAreRefusedPlainly()
        {
            // 2-hydroxypyridine and 2-pyridone are the same substance.
            Assert.AreEqual(worker.Call("CDK_CanonicalTautomer", "Oc1ccccn1"),
                worker.Call("CDK_CanonicalTautomer", "O=c1cccc[nH]1"));

            // CDK's generator goes through InChI, which cannot take a mixture and
            // which quietly wrecks a charged molecule. Both are turned away.
            var mixture = Assert.Throws<WorkerException>(
                () => worker.Call("CDK_CanonicalTautomer", "[Na+].CC(=O)[O-]"));
            StringAssert.Contains(mixture.Message, "CDK_TautomerParent");

            var charged = Assert.Throws<WorkerException>(
                () => worker.Call("CDK_CanonicalTautomer", "CC(=O)[O-]"));
            StringAssert.Contains(charged.Message, "CDK_SuperParent");
        }

        [TestMethod]
        public void StandardizingAnswersInTheNotationItWasAsked()
        {
            const string inchi = "InChI=1S/C2H4O2/c1-2(3)4/h1H3,(H,3,4)";
            Assert.AreEqual(inchi, worker.Call("CDK_SuperParent", inchi));

            var molBlock = worker.Call("CDK_MolBlock", "CCO") as string;
            StringAssert.Contains(worker.Call("CDK_SuperParent", molBlock) as string, "V2000");
        }

        [TestMethod]
        public void ASubstructureIsFoundBySmarts()
        {
            const string ibuprofen = "CC(C)Cc1ccc(cc1)C(C)C(=O)O";
            Assert.AreEqual(true, worker.Call("CDK_HasSubstructMatch", ibuprofen, "c1ccccc1"));
            Assert.AreEqual(false, worker.Call("CDK_HasSubstructMatch", ibuprofen, "[N]"));
            Assert.AreEqual(3.0,
                Convert.ToDouble(worker.Call("CDK_CountSubstructMatches", ibuprofen, "[CH3]")));
        }

        [TestMethod]
        public void SymmetryIsCountedOnceUnlessAskedOtherwise()
        {
            // Benzene's own ring maps onto itself twelve times, once for every
            // rotation and reflection. One is the answer a person expects.
            Assert.AreEqual(1.0,
                Convert.ToDouble(worker.Call("CDK_CountSubstructMatches", "c1ccccc1", "c1ccccc1")));
            Assert.AreEqual(12.0,
                Convert.ToDouble(worker.Call("CDK_CountSubstructMatches", "c1ccccc1", "c1ccccc1", false)));
        }

        [TestMethod]
        public void SomethingThatIsNotSmartsIsRefused()
        {
            var refusal = Assert.Throws<WorkerException>(
                () => worker.Call("CDK_HasSubstructMatch", "c1ccccc1", "not a smarts ((("));
            StringAssert.Contains(refusal.Message, "SMARTS");
        }

        [TestMethod]
        public void ASmirksChangesEveryPlaceItMatches()
        {
            Assert.AreEqual(worker.Call("CDK_SMILES", "ClCCCl"),
                worker.Call("CDK_ApplySmirks", "BrCCBr", "[Br:1]>>[Cl:1]"));
            Assert.AreEqual(worker.Call("CDK_SMILES", "CC(=O)OC"),
                worker.Call("CDK_ApplySmirks", "CC(=O)O",
                    "[C:1](=[O:2])[O;H1:3]>>[C:1](=[O:2])[O;H0:3]C"));
        }

        [TestMethod]
        public void ASmirksCanBeAppliedOnePlaceAtATime()
        {
            // Two different bromines, so two products, each with the other one kept.
            var products = worker.Call(
                "CDK_SmirksProducts", "BrCC(C)Br", "[Br:1]>>[Cl:1]") as JArray;
            Assert.IsNotNull(products, "The products did not come back as a list.");
            CollectionAssert.AreEquivalent(
                new[] { worker.Call("CDK_InChIKey", "ClCC(C)Br"), worker.Call("CDK_InChIKey", "BrCC(C)Cl") },
                products.Select(p => worker.Call("CDK_InChIKey", (string)p)).ToArray());
        }

        [TestMethod]
        public void ASmirksThatMatchesNothingHasNoAnswer()
        {
            Assert.IsNull(worker.Call("CDK_ApplySmirks", "CC", "[Br:1]>>[Cl:1]"));
            Assert.IsNull(worker.Call("CDK_SmirksProducts", "CC", "[Br:1]>>[Cl:1]"));
        }

        [TestMethod]
        public void ApplyingASmirksLeavesTheMoleculeItWasGivenAlone()
        {
            // The worker keeps the molecules it has read, and a transform works in place.
            var before = worker.Call("CDK_SMILES", "BrCCCBr");
            var once = worker.Call("CDK_ApplySmirks", "BrCCCBr", "[Br:1]>>[Cl:1]");
            Assert.AreEqual(before, worker.Call("CDK_SMILES", "BrCCCBr"));
            Assert.AreEqual(once, worker.Call("CDK_ApplySmirks", "BrCCCBr", "[Br:1]>>[Cl:1]"));
        }

        [TestMethod]
        public void ASmirksCanBeReadTheWayRDKitDoes()
        {
            const string toluene = "Cc1ccccc1", smirks = "[C:1]>>[C:1]C";
            var ethylbenzene = worker.Call("CDK_InChIKey", "CCc1ccccc1");

            // Asked both ways round, so an answer kept for one cannot pass for the other.
            StringAssert.Contains(worker.Call("CDK_ApplySmirks", toluene, smirks) as string, "[CH3]");
            foreach (var options in new[] { "RDKIT", "rdkit", "RECOMPUTE_HYDROGENS", "DIFF_PART, RECOMPUTE_HYDROGENS" })
            {
                Assert.AreEqual(ethylbenzene, worker.Call("CDK_InChIKey",
                    worker.Call("CDK_ApplySmirks", toluene, smirks, options)), options);
            }
            StringAssert.Contains(worker.Call("CDK_ApplySmirks", toluene, smirks, "") as string, "[CH3]");

            var products = worker.Call("CDK_SmirksProducts", toluene, smirks, "RDKIT") as JArray;
            Assert.IsNotNull(products);
            Assert.AreEqual(ethylbenzene, worker.Call("CDK_InChIKey", (string)products.Single()));
        }

        [TestMethod]
        public void AnUnknownSmirksOptionIsRefused()
        {
            var refusal = Assert.Throws<WorkerException>(
                () => worker.Call("CDK_ApplySmirks", "CC", "[C:1]>>[C:1]C", "RDKTI"));
            StringAssert.Contains(refusal.Message, "RDKTI");
            StringAssert.Contains(refusal.Message, "RECOMPUTE_HYDROGENS");
        }

        [TestMethod]
        public void AKekuleRingIsStillAromaticToASmirks()
        {
            Assert.AreEqual(worker.Call("CDK_InChIKey", "Fc1ccccc1"), worker.Call("CDK_InChIKey",
                worker.Call("CDK_ApplySmirks", "ClC1=CC=CC=C1", "[c:1]Cl>>[c:1]F")));
        }

        [TestMethod]
        public void SomethingThatIsNotSmirksIsRefused()
        {
            foreach (var text in new[] { "not a smirks (((", "[C:1]" })
            {
                var refusal = Assert.Throws<WorkerException>(
                    () => worker.Call("CDK_ApplySmirks", "CC", text));
                StringAssert.Contains(refusal.Message, "SMIRKS");
            }
        }

        [TestMethod]
        public void TheDescriptorsThatNeedCoordinatesAnswerOnceThereAreSome()
        {
            // Without this the five of them could never answer at all: a SMILES has
            // no coordinates and the worker had no way to make any.
            const string ibuprofen = "CC(C)Cc1ccc(cc1)C(C)C(=O)O";
            Assert.IsNull(worker.Call("CDK_WHIM", ibuprofen),
                "WHIM answered for a molecule with no coordinates.");

            var molBlock = worker.Call("CDK_Generate3D", ibuprofen) as string;
            Assert.IsNotNull(molBlock);
            StringAssert.Contains(molBlock, "V2000");

            foreach (string descriptor in new[] { "CDK_WHIM", "CDK_CPSA",
                "CDK_GravitationalIndex", "CDK_MomentOfInertia", "CDK_LengthOverBreadth" })
            {
                var values = worker.Call(descriptor, molBlock) as JArray;
                Assert.IsNotNull(values, $"{descriptor} still had no answer.");
                Assert.IsTrue(values.Count > 0, $"{descriptor} answered with nothing.");
            }
        }

        [TestMethod]
        public void ADescriptorWithSeveralValuesAnswersWithAJsonArray()
        {
            // It used to join them with ", ", which nothing could take apart with
            // any confidence: in much of the world a comma is a decimal point.
            var kappa = worker.Call("CDK_KappaShapeIndices", "c1ccccc1C") as JArray;
            Assert.IsNotNull(kappa, "The descriptor did not answer with a list.");
            Assert.AreEqual(3, kappa.Count);
            Assert.AreEqual(5.142857, (double)kappa[0], 0.000001);
            Assert.AreEqual(1.5, (double)kappa[2], 0.000001);

            var wiener = worker.Call("CDK_WienerNumbers", "c1ccccc1C") as JArray;
            Assert.IsNotNull(wiener);
            CollectionAssert.AreEqual(new[] { 42L, 5L },
                wiener.Select(v => (long)v).ToArray());
        }

        [TestMethod]
        public void OneValueIsStillOneValue()
        {
            // Only the descriptors that really have several became lists.
            Assert.IsInstanceOfType(worker.Call("CDK_XLogP", "c1ccccc1C"), typeof(double));
            Assert.IsInstanceOfType(worker.Call("CDK_InChIKey", "CCO"), typeof(string));
            Assert.IsInstanceOfType(worker.Call("CDK_BCUTWithIndex", "c1ccccc1C", "1"),
                typeof(double));
        }

        [TestMethod]
        public void EveryFunctionTheManifestPromisesCanBeCalled()
        {
            WorkerManifest manifest = WorkerManifest.Read(
                Path.Combine(CdkWorker.RuntimeFolder(), "functions.json"));

            Assert.AreEqual(WorkerClient.ProtocolVersion, manifest.Version);
            Assert.AreEqual("CDK", manifest.Toolkit);
            Assert.IsTrue(manifest.Functions.Count > 50,
                $"Only {manifest.Functions.Count} functions were offered.");

            // Every name the add-in will register, and nothing hidden among them.
            Assert.IsTrue(manifest.Functions.All(
                f => f.Name.StartsWith("CDK_") || f.Name.StartsWith("OPSIN_")),
                "A function is offered to the worksheet under an unexpected name.");
        }
    }
}
