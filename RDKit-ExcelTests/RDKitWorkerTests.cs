using ChemExcel.Worker;
using System.Text.RegularExpressions;

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json.Linq;
using System;
using System.IO;
using System.Linq;

namespace RDKitExcel.Tests
{
    /// <summary>
    /// The real RDKit worker, answering real questions.
    /// </summary>
    /// <remarks>
    /// One worker serves the whole run: starting Python and loading RDKit for each test
    /// would make the suite slower than the thing it tests.
    /// </remarks>
    [TestClass]
    public class RDKitWorkerTests
    {
        private static WorkerClient worker;

        [ClassInitialize]
        public static void StartTheWorker(TestContext context)
        {
            worker = new WorkerClient(RDKitWorker.Describe());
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
            // Alanine marked as a racemate, an "and" group of one centre.
            string file = Path.GetTempFileName();
            try
            {
                File.WriteAllText(file, string.Join("\n",
                    "alanine", "", "",
                    "  0  0  0  0  0  0  0  0  0  0999 V3000",
                    "M  V30 BEGIN CTAB", "M  V30 COUNTS 6 5 0 0 0", "M  V30 BEGIN ATOM",
                    "M  V30 1 C 1.5 1.299 0 0", "M  V30 2 C 0.75 0 0 0", "M  V30 3 N 1.5 -1.299 0 0",
                    "M  V30 4 C -0.75 0 0 0", "M  V30 5 O -1.5 1.299 0 0", "M  V30 6 O -1.5 -1.299 0 0",
                    "M  V30 END ATOM", "M  V30 BEGIN BOND",
                    "M  V30 1 1 2 1 CFG=3", "M  V30 2 1 2 3", "M  V30 3 1 2 4", "M  V30 4 2 4 5", "M  V30 5 1 4 6",
                    "M  V30 END BOND", "M  V30 BEGIN COLLECTION", "M  V30 MDLV30/STERAC1 ATOMS=(1 2)",
                    "M  V30 END COLLECTION", "M  V30 END CTAB", "M  END", "$$$$", ""));

                var handle = (double)worker.Call("$sdf_open", file);
                var record = worker.CallForJson("$sdf_next", handle);
                worker.Call("$sdf_close", handle);

                Assert.AreEqual("C[C@H](N)C(=O)O |&1:1|", record.Value<string>("cxsmiles"));
            }
            finally
            {
                File.Delete(file);
            }
        }

        [TestMethod]
        public void ALargeMoleculeIsEmbeddedAtTheSecondTry()
        {
            // Twenty alanines, which embed only from random coordinates.
            string peptide = string.Concat(Enumerable.Repeat("N[C@@H](C)C(=O)", 20)) + "O";

            var block = worker.Call("RDKit_EmbedMolecule", peptide) as string;

            StringAssert.Contains(block, "M  END");
        }

        [TestMethod]
        public void AMoleculeThatCannotBeEmbeddedSaysSo()
        {
            // Norbornane with its bridge on opposite faces, which cannot be built.
            Assert.AreEqual("#ERROR: No 3D coordinates could be generated for this molecule.",
                worker.Call("RDKit_EmbedMolecule", "C1C[C@@H]2CC[C@@H]1C2"));
        }

        [TestMethod]
        public void ACallThatTakesTooLongIsStoppedAndTheNextOneIsAnswered()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var stopped = Assert.ThrowsExactly<WorkerTimeoutException>(() =>
                worker.CallWithin(TimeSpan.FromSeconds(1), "RDKit_EmbedMolecule", new string('C', 700)));

            Assert.AreEqual("RDKit_EmbedMolecule was stopped after 1 seconds.", stopped.Message);
            Assert.IsTrue(watch.Elapsed < TimeSpan.FromSeconds(20));
            Assert.AreEqual(46.07, Convert.ToDouble(worker.Call("RDKit_MolWt", "CCO")), 0.01);
        }

        [TestMethod]
        public void ADescriptorIsComputed()
        {
            double logP = Convert.ToDouble(worker.Call("RDKit_MolLogP", "c1ccccc1C"));
            Assert.AreEqual(1.99502, logP, 0.001);
        }

        [TestMethod]
        public void MolecularWeightIsRight()
        {
            double weight = Convert.ToDouble(worker.Call("RDKit_MolWt", "CCO"));
            Assert.AreEqual(46.07, weight, 0.01);
        }

        [TestMethod]
        public void SmilesIsCanonicalised()
        {
            Assert.AreEqual("c1ccccc1", worker.Call("RDKit_Smiles", "C1=CC=CC=C1"));
        }

        [TestMethod]
        [DataRow("C[C@H](N)C(=O)O")]
        [DataRow("C[C@@H](N)C(=O)O")]
        [DataRow("CN1CCC[C@H]1c1cccnc1")]
        public void HydrogensAddedToAMolBlockHavePlacesAndKeepTheStereochemistry(string smiles)
        {
            var flat = (string)worker.Call("RDKit_MolBlock", smiles);
            var block = (string)worker.Call("RDKit_AddHs", flat);

            Assert.AreEqual(worker.Call("RDKit_Smiles", smiles), worker.Call("RDKit_Smiles", block));
            var places = Regex.Matches(block, @"^(.{30}) H  ", RegexOptions.Multiline)
                .Cast<Match>().Select(match => match.Groups[1].Value).ToList();
            Assert.IsTrue(places.Count >= 7);
            Assert.AreEqual(places.Count, places.Distinct().Count());
        }

        [TestMethod]
        public void InChIAndItsKeyAreProduced()
        {
            // The key function keeps the spelling it has always had, so that formulas
            // written against earlier versions still work.
            Assert.AreEqual("InChI=1S/C2H6O/c1-2-3/h3H,2H2,1H3", worker.Call("RDKit_InChI", "CCO"));
            Assert.AreEqual("LFQSCWFLJHTTHZ-UHFFFAOYSA-N", worker.Call("RDKit_InchiKey", "CCO"));
        }

        [TestMethod]
        public void AFingerprintIsAStringOfBits()
        {
            var morgan = (string)worker.Call("RDKit_MorganFingerprint", "c1ccccc1C");

            Assert.AreEqual(2048, morgan.Length);
            Assert.IsTrue(morgan.All(bit => bit == '0' || bit == '1'));
        }

        [TestMethod]
        public void TwoMoleculesAreCompared()
        {
            var one = (string)worker.Call("RDKit_MorganFingerprint", "c1ccccc1C");
            var other = (string)worker.Call("RDKit_MorganFingerprint", "c1ccccc1CC");

            double similarity = Convert.ToDouble(worker.Call("RDKit_TanimotoSimilarity", one, other));
            Assert.IsTrue(similarity > 0 && similarity < 1,
                $"Toluene and ethylbenzene should be alike but not the same; got {similarity}.");
            Assert.AreEqual(1.0, Convert.ToDouble(worker.Call("RDKit_TanimotoSimilarity", one, one)), 1e-9);
        }

        [TestMethod]
        public void ASubstructureIsFound()
        {
            Assert.AreEqual(true, worker.Call("RDKit_HasSubstructMatch", "c1ccccc1C", "c1ccccc1"));
            Assert.AreEqual(false, worker.Call("RDKit_HasSubstructMatch", "CCO", "c1ccccc1"));
        }

        [TestMethod]
        public void SomethingThatIsNotAMoleculeIsRefused()
        {
            WorkerException refusal = Assert.Throws<WorkerException>(
                () => worker.Call("RDKit_MolWt", "this is not a molecule"));

            Assert.IsFalse(string.IsNullOrWhiteSpace(refusal.Message));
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
        public void TheDescriptorsRDKitNamesAreAllOffered()
        {
            // The descriptors are registered by reading RDKit's own list rather than
            // by being typed out, so what is checked here is that the reading worked:
            // the families that make up most of the list are all present.
            WorkerManifest manifest = WorkerManifest.Read(
                Path.Combine(RDKitWorker.RuntimeFolder(), "functions.json"));
            var names = manifest.Functions.Select(f => f.Name).ToList();

            Assert.AreEqual(85, names.Count(n => n.StartsWith("RDKit_fr_")),
                "The counts of functional groups are not all there.");
            Assert.AreEqual(57, names.Count(n => n.Contains("_VSA")),
                "The VSA descriptor families are not all there.");
            CollectionAssert.IsSubsetOf(
                new[] { "RDKit_BalabanJ", "RDKit_BertzCT", "RDKit_RingCount",
                        "RDKit_NumValenceElectrons", "RDKit_MaxPartialCharge" },
                names);
        }

        [TestMethod]
        public void ADescriptorReadFromRDKitsOwnListAnswers()
        {
            Assert.AreEqual(3.0215,
                Convert.ToDouble(worker.Call("RDKit_BalabanJ", "c1ccccc1C")), 0.001);
            Assert.AreEqual(1.0,
                Convert.ToDouble(worker.Call("RDKit_fr_benzene", "c1ccccc1C")), 0.001);
            Assert.AreEqual(36.0,
                Convert.ToDouble(worker.Call("RDKit_NumValenceElectrons", "c1ccccc1C")), 0.001);
        }

        [TestMethod]
        public void ADescriptorWithNoAnswerForThisMoleculeSaysSo()
        {
            // BCUT2D needs a partial charge for every atom and there is none for the
            // sodium. Nothing is returned, which the add-in turns into #N/A -- the
            // answer to "not for this molecule", as against "that is not a molecule".
            Assert.IsNull(worker.Call("RDKit_BCUT2D_MWHI", "[Na+].CC(=O)[O-]"));
            Assert.AreEqual(13.7821,
                Convert.ToDouble(worker.Call("RDKit_BCUT2D_MWHI", "c1ccccc1C")), 0.001);
        }

        [TestMethod]
        public void SaltsAndChargesAndTautomersAreStandardized()
        {
            Assert.AreEqual("CC(=O)[O-]", worker.Call("RDKit_LargestFragment", "[Na+].CC(=O)[O-]"));
            Assert.AreEqual("CCN", worker.Call("RDKit_Uncharge", "CC[NH3+]"));
            Assert.AreEqual("CC(=O)O", worker.Call("RDKit_ChargeParent", "[Na+].CC(=O)[O-]"));
            Assert.AreEqual("CC(=O)CC(C)=O", worker.Call("RDKit_CanonicalTautomer", "CC(=O)CC(=O)C"));
            Assert.AreEqual("C", worker.Call("RDKit_IsotopeParent", "[13CH4]"));
            Assert.AreEqual("CC(F)Cl", worker.Call("RDKit_StereoParent", "C[C@H](F)Cl"));
            Assert.AreEqual("CC(=O)[O-].[Na+]", worker.Call("RDKit_DisconnectMetals", "CC(=O)O[Na]"));
        }

        [TestMethod]
        public void StandardizingAnswersInTheNotationItWasAsked()
        {
            const string inchi = "InChI=1S/C2H4O2/c1-2(3)4/h1H3,(H,3,4)";
            Assert.AreEqual(inchi, worker.Call("RDKit_LargestFragment", inchi));
        }

        [TestMethod]
        public void TheDescriptorsThatNeedCoordinatesAreOffered()
        {
            // These are in rdMolDescriptors, not in Descriptors._descList, so the
            // sweep that registered the other 280 walked straight past them.
            const string ibuprofen = "CC(C)Cc1ccc(cc1)C(C)C(=O)O";
            var refusal = Assert.Throws<WorkerException>(
                () => worker.Call("RDKit_WHIM", ibuprofen));
            StringAssert.Contains(refusal.Message, "3D coordinates");

            var molBlock = worker.Call("RDKit_EmbedMolecule", ibuprofen, "", true) as string;
            Assert.IsNotNull(molBlock);

            foreach (var expected in new[] {
                new { Name = "RDKit_WHIM", Count = 114 },
                new { Name = "RDKit_GETAWAY", Count = 273 },
                new { Name = "RDKit_MORSE", Count = 224 },
                new { Name = "RDKit_RDF", Count = 210 },
                new { Name = "RDKit_AUTOCORR3D", Count = 80 } })
            {
                var values = worker.Call(expected.Name, molBlock) as JArray;
                Assert.IsNotNull(values, $"{expected.Name} had no answer.");
                Assert.AreEqual(expected.Count, values.Count, expected.Name);
            }

            foreach (string shape in new[] { "RDKit_PBF", "RDKit_PMI1", "RDKit_NPR1",
                "RDKit_RadiusOfGyration", "RDKit_Asphericity", "RDKit_Eccentricity",
                "RDKit_SpherocityIndex", "RDKit_InertialShapeFactor" })
            {
                Assert.IsInstanceOfType(worker.Call(shape, molBlock), typeof(double), shape);
            }
        }

        [TestMethod]
        public void OneValueOfManyCanBeAskedForByNumber()
        {
            // 273 numbers in a cell is a poor way to get at the second one.
            const string ibuprofen = "CC(C)Cc1ccc(cc1)C(C)C(=O)O";
            var molBlock = worker.Call("RDKit_EmbedMolecule", ibuprofen) as string;

            var all = worker.Call("RDKit_WHIM", molBlock) as JArray;
            Assert.IsNotNull(all);
            Assert.AreEqual((double)all[1],
                Convert.ToDouble(worker.Call("RDKit_WHIM", molBlock, 2)), 1e-9);

            var refusal = Assert.Throws<WorkerException>(
                () => worker.Call("RDKit_WHIM", molBlock, 999));
            StringAssert.Contains(refusal.Message, "114 values");
        }

        [TestMethod]
        public void AMeasuredMassNarrowsToAComposition()
        {
            // 206.1307 is ibuprofen. Within the organic elements and five
            // milli-daltons there are a handful of candidates, and it is first
            // because the list is ordered by how far off each one is.
            var found = worker.Call(
                "RDKit_FormulasFromMass", 206.1307, "0.005", "CHNOPS") as JArray;
            Assert.IsNotNull(found, "The search did not answer with a list.");
            Assert.AreEqual("C13H18O2", (string)found[0]);
            Assert.IsTrue(found.Count > 1, "five milli-daltons is not that tight.");

            // The instrument's accuracy written the way a mass spectrometrist
            // quotes it.
            var tight = worker.Call(
                "RDKit_FormulasFromMass", 206.1307, "5ppm", "CHNOPS") as JArray;
            Assert.IsNotNull(tight);
            Assert.IsTrue(tight.Count < found.Count,
                "a tighter tolerance should not admit more.");
            Assert.AreEqual("C13H18O2", (string)tight[0]);

            Assert.AreEqual("C13H18O2",
                worker.Call("RDKit_FormulaFromMass", 206.1307, "5ppm", "CHNOPS"));
            Assert.AreEqual("C8H10N4O2",
                worker.Call("RDKit_FormulaFromMass", 194.0804, "5ppm", "CHNOPS"));
            Assert.AreEqual("C6H12O6",
                worker.Call("RDKit_FormulaFromMass", 180.0634, "3ppm", "CHNO"));
        }

        [TestMethod]
        public void CompositionsTheAtomsCouldNotHoldAreLeftOut()
        {
            // The generators count atoms and nothing else, so C5H145 weighs
            // the same as ibuprofen and is offered alongside it. No arrangement
            // of five carbons holds 145 hydrogens.
            string found = worker.Call(
                "RDKit_FormulasFromMass", 206.1307, "0.005", "CHNOPS").ToString();
            StringAssert.DoesNotMatch(found, new Regex("H145"),
                "A composition no arrangement of atoms could hold was offered.");
        }

        [TestMethod]
        public void TheElementsCanBeNamedAndCapped()
        {
            // Capping the counts is what turns a list into an answer.
            var capped = worker.Call(
                "RDKit_FormulasFromMass", 206.1307, "0.01", "C20H30O5") as JArray;
            Assert.IsNotNull(capped);
            Assert.AreEqual(1, capped.Count);
            Assert.AreEqual("C13H18O2", (string)capped[0]);

            // Hill order puts carbon first, and alphabetical order when there
            // is no carbon -- so bromine before hydrogen.
            Assert.AreEqual("BrH",
                worker.Call("RDKit_FormulaFromMass", 79.9262, "0.01", "CHBr"));
            Assert.AreEqual("C6H5Br",
                worker.Call("RDKit_FormulaFromMass", 155.9575, "5ppm", "CHBr"));
        }

        [TestMethod]
        public void AMassWithNoCompositionSaysSo()
        {
            Assert.IsNull(worker.Call(
                "RDKit_FormulasFromMass", 206.5, "0.001", "CHNOPS"));
            Assert.IsNull(worker.Call(
                "RDKit_FormulaFromMass", 206.5, "0.001", "CHNOPS"));
        }

        [TestMethod]
        public void AMassAndATolerenceHaveToMakeSense()
        {
            Assert.Throws<WorkerException>(() => worker.Call(
                "RDKit_FormulasFromMass", -5, "0.01", "CHNOPS"));
            Assert.Throws<WorkerException>(() => worker.Call(
                "RDKit_FormulasFromMass", 206.13, "0", "CHNOPS"));
            Assert.Throws<WorkerException>(() => worker.Call(
                "RDKit_FormulasFromMass", 206.13, "abc", "CHNOPS"));
            Assert.Throws<WorkerException>(() => worker.Call(
                "RDKit_FormulasFromMass", 206.13, "0.01", "CXy"));
        }

        [TestMethod]
        public void AMassCanBeWorkedOutFromACompositionToo()
        {
            Assert.AreEqual(206.130679816,
                (double)worker.Call("RDKit_MassOfFormula", "C13H18O2"), 1e-8);
            Assert.AreEqual(18.0105646863,
                (double)worker.Call("RDKit_MassOfFormula", "H2O"), 1e-8);
            Assert.Throws<WorkerException>(
                () => worker.Call("RDKit_MassOfFormula", "C13H18O2x"));
        }

        [TestMethod]
        public void CompoundsOnOneCoreShareAScaffold()
        {
            Assert.AreEqual("c1ccccc1",
                worker.Call("RDKit_MurckoScaffold", "CC(C)Cc1ccc(cc1)C(C)C(=O)O"));
            Assert.AreEqual("c1ccccc1",
                worker.Call("RDKit_MurckoScaffold", "CC(=O)Nc1ccc(O)cc1"));
            Assert.AreEqual("c1ccc2ccccc2c1",
                worker.Call("RDKit_MurckoScaffold", "c1ccc2ccccc2c1"));
        }

        [TestMethod]
        public void TheGenericScaffoldKeepsOnlyTheShape()
        {
            Assert.AreEqual("C1CCCCC1",
                worker.Call("RDKit_GenericScaffold", "CC(C)Cc1ccc(cc1)C(C)C(=O)O"));
            Assert.AreEqual(worker.Call("RDKit_GenericScaffold", "c1ccncc1"),
                worker.Call("RDKit_GenericScaffold", "c1ccccc1"));

            // Both toolkits flatten a naphthalene to the same string, which is
            // worth knowing: the generic scaffolds can be compared across them.
            Assert.AreEqual("C1CCC2CCCCC2C1",
                worker.Call("RDKit_GenericScaffold", "c1ccc2ccccc2c1"));
        }

        [TestMethod]
        public void AMoleculeWithNoRingHasNoScaffold()
        {
            Assert.IsNull(worker.Call("RDKit_MurckoScaffold", "CCO"));
            Assert.IsNull(worker.Call("RDKit_GenericScaffold", "CCCCC"));
        }

        [TestMethod]
        public void AKnownNuisanceCompoundIsFlagged()
        {
            // A catechol chalcone: a Michael acceptor on a catechol, which is
            // about as PAINS as a molecule gets.
            const string chalcone = "O=C(c1ccccc1)C=Cc1ccc(O)c(O)c1";
            const string ibuprofen = "CC(C)Cc1ccc(cc1)C(C)C(=O)O";

            Assert.AreEqual(true, worker.Call("RDKit_HasStructuralAlert", chalcone));
            Assert.AreEqual(false, worker.Call("RDKit_HasStructuralAlert", ibuprofen));
            Assert.AreEqual(1.0,
                Convert.ToDouble(worker.Call("RDKit_CountStructuralAlerts", chalcone)));

            var named = worker.Call("RDKit_StructuralAlerts", chalcone) as JArray;
            Assert.IsNotNull(named);
            CollectionAssert.Contains(named.Select(v => (string)v).ToArray(), "catechol_A(92)");

            // Nothing matched is an empty list, not an error: a clean compound
            // is the ordinary case.
            var none = worker.Call("RDKit_StructuralAlerts", ibuprofen) as JArray;
            Assert.IsNotNull(none);
            Assert.AreEqual(0, none.Count);
        }

        [TestMethod]
        public void EachPublishedSetCanBeAskedForByName()
        {
            const string chalcone = "O=C(c1ccccc1)C=Cc1ccc(O)c(O)c1";

            var brenk = worker.Call("RDKit_StructuralAlerts", chalcone, "BRENK") as JArray;
            Assert.IsNotNull(brenk);
            CollectionAssert.Contains(brenk.Select(v => (string)v).ToArray(), "catechol");

            // Case should not matter, nor should remembering that RDKit spells
            // one of them CHEMBL_Dundee.
            var lower = worker.Call("RDKit_StructuralAlerts", chalcone, "brenk") as JArray;
            Assert.AreEqual(brenk.ToString(), lower.ToString());
            Assert.IsNotNull(worker.Call("RDKit_StructuralAlerts", chalcone, "chembl_dundee"));

            var unknown = Assert.Throws<WorkerException>(
                () => worker.Call("RDKit_HasStructuralAlert", chalcone, "nosuch"));
            StringAssert.Contains(unknown.Message, "PAINS");
        }

        [TestMethod]
        public void AGeometryCanBeSettledWithEitherForceField()
        {
            const string ibuprofen = "CC(C)Cc1ccc(cc1)C(C)C(=O)O";
            var embedded = worker.Call("RDKit_EmbedMolecule", ibuprofen) as string;
            Assert.IsNotNull(embedded);

            var mmff = worker.Call("RDKit_MMFFOptimize", embedded) as string;
            var uff = worker.Call("RDKit_UFFOptimize", embedded) as string;
            Assert.IsNotNull(mmff);
            Assert.IsNotNull(uff);
            Assert.AreNotEqual(embedded, mmff, "MMFF left the geometry alone.");
            Assert.AreNotEqual(mmff, uff, "The two force fields agreed exactly, which is suspect.");
        }

        [TestMethod]
        public void EitherMmffCanBeAskedForByName()
        {
            // MMFF94s holds a delocalized trigonal nitrogen flat where plain
            // MMFF94 lets it pyramidalize. Acetanilide has one; ibuprofen does
            // not, so the two agree there exactly and differ here.
            var amide = worker.Call("RDKit_EmbedMolecule", "CC(=O)Nc1ccccc1") as string;
            Assert.IsNotNull(amide);

            var plain = worker.Call("RDKit_MMFFOptimize", amide, "", "MMFF94") as string;
            var stat = worker.Call("RDKit_MMFFOptimize", amide, "", "MMFF94s") as string;
            Assert.AreNotEqual(plain, stat,
                "The two MMFF variants settled an amide identically.");

            // Unchanged by default, so a sheet built before this argument
            // existed keeps the numbers it had.
            Assert.AreEqual(plain, worker.Call("RDKit_MMFFOptimize", amide));

            // However it is typed.
            Assert.AreEqual(stat, worker.Call("RDKit_MMFFOptimize", amide, "", "mmff94s"));

            var ibuprofen = worker.Call(
                "RDKit_EmbedMolecule", "CC(C)Cc1ccc(cc1)C(C)C(=O)O") as string;
            Assert.AreEqual(worker.Call("RDKit_MMFFOptimize", ibuprofen, "", "MMFF94"),
                            worker.Call("RDKit_MMFFOptimize", ibuprofen, "", "MMFF94s"),
                            "With no such nitrogen the two should agree exactly.");

            Assert.Throws<WorkerException>(
                () => worker.Call("RDKit_MMFFOptimize", amide, "", "MMFF99"));
        }

        [TestMethod]
        public void EmbeddingSettlesWithTheMmffItWasAsked()
        {
            // Settling a geometry here and settling it with RDKit_MMFFOptimize
            // must not quietly disagree.
            const string Aniline = "Nc1ccccc1";
            var plain = worker.Call("RDKit_EmbedMolecule", Aniline, "", "TRUE") as string;
            var stat = worker.Call("RDKit_EmbedMolecule", Aniline, "", "TRUE", "MMFF94s") as string;
            Assert.IsNotNull(plain);
            Assert.AreNotEqual(plain, stat);
            Assert.AreEqual(plain, worker.Call("RDKit_EmbedMolecule", Aniline, "", "TRUE"));
        }

        [TestMethod]
        public void TheHydrogensSurviveBeingOptimized()
        {
            // A MOL block is read with removeHs on everywhere else, which would
            // quietly throw away the hydrogens a force field pushes on.
            const string ibuprofen = "CC(C)Cc1ccc(cc1)C(C)C(=O)O";
            var embedded = worker.Call("RDKit_EmbedMolecule", ibuprofen) as string;
            var settled = worker.Call("RDKit_MMFFOptimize", embedded) as string;

            Assert.AreEqual(CountAtoms(embedded), CountAtoms(settled));
            Assert.AreEqual(33, CountAtoms(settled), "Ibuprofen with its hydrogens is 33 atoms.");
        }

        private static int CountAtoms(string molBlock)
        {
            // The counts line is the fourth, and the atom count its first field.
            string[] lines = molBlock.Replace("\r\n", "\n").Split('\n');
            return int.Parse(lines[3].Substring(0, 3).Trim());
        }

        [TestMethod]
        public void AForceFieldSaysWhenItCannotHelp()
        {
            const string ibuprofen = "CC(C)Cc1ccc(cc1)C(C)C(=O)O";
            var embedded = worker.Call("RDKit_EmbedMolecule", ibuprofen) as string;

            // Still moving when the steps ran out: saying so beats handing back a
            // geometry that looks finished.
            var unsettled = Assert.Throws<WorkerException>(
                () => worker.Call("RDKit_MMFFOptimize", embedded, 1));
            StringAssert.Contains(unsettled.Message, "did not settle");

            var flat = Assert.Throws<WorkerException>(
                () => worker.Call("RDKit_MMFFOptimize", ibuprofen));
            StringAssert.Contains(flat.Message, "3D coordinates");

            // MMFF does not cover iron; UFF does, and the message says to try it.
            var iron = worker.Call("RDKit_EmbedMolecule", "[Fe]") as string;
            var unparameterized = Assert.Throws<WorkerException>(
                () => worker.Call("RDKit_MMFFOptimize", iron));
            StringAssert.Contains(unparameterized.Message, "RDKit_UFFOptimize");
            Assert.IsNotNull(worker.Call("RDKit_UFFOptimize", iron));
        }

        [TestMethod]
        public void TheTwoDimensionalAutocorrelationNeedsNoCoordinates()
        {
            // It sits with the 3D descriptors in RDKit, but it is not one of them.
            var values = worker.Call("RDKit_AUTOCORR2D", "CC(C)Cc1ccc(cc1)C(C)C(=O)O") as JArray;
            Assert.IsNotNull(values);
            Assert.AreEqual(192, values.Count);
        }

        [TestMethod]
        [DataRow("CC(C)Cc1ccc(cc1)C(C)C(=O)O", "2-[4-(2-methylpropyl)phenyl]propanoic acid")]
        [DataRow("C[C@H](N)C(=O)O", "(2S)-2-aminopropanoic acid")]
        [DataRow("C/C=C/C", "(2E)-but-2-ene")]
        [DataRow("[Na+].CC(=O)[O-]", "sodium acetate")]
        [DataRow("InChI=1S/C2H6O/c1-2-3/h3H,2H2,1H3", "ethanol")]
        public void AStructureIsTurnedIntoItsName(string molecule, string name)
        {
            Assert.AreEqual(name, worker.Call("Openclatura_IUPACName", molecule));
        }

        [TestMethod]
        public void ANameIsTheSameWithItsHydrogensDrawn()
        {
            var drawn = worker.Call("RDKit_EmbedMolecule", "CC(=O)Nc1ccccc1") as string;
            Assert.AreEqual("N-phenylacetamide", worker.Call("Openclatura_IUPACName", drawn));
        }

        [TestMethod]
        public void ANameCanBeSpelledTheTraditionalWay()
        {
            Assert.AreEqual("4-sulfanylbut-2-en-1-ol", worker.Call("Openclatura_IUPACName", "SCC=CCO"));
            Assert.AreEqual("4-mercapto-2-buten-1-ol",
                worker.Call("Openclatura_IUPACName", "SCC=CCO", "Traditional"));

            var refusal = Assert.Throws<WorkerException>(
                () => worker.Call("Openclatura_IUPACName", "SCC=CCO", "CAS"));
            StringAssert.Contains(refusal.Message, "TRADITIONAL");
        }

        [TestMethod]
        [DataRow("[2H]C([2H])([2H])O", "isotope")]
        [DataRow("[CH3]", "radical")]
        [DataRow("[Fe+2].c1cc[cH-]c1.c1cc[cH-]c1", "cannot be named")]
        public void AStructureWhoseNameWouldBeWrongIsRefused(string molecule, string reason)
        {
            var refusal = Assert.Throws<WorkerException>(
                () => worker.Call("Openclatura_IUPACName", molecule));
            StringAssert.Contains(refusal.Message, reason);
        }

        [TestMethod]
        public void EveryFunctionTheManifestPromisesIsNamedForTheToolkit()
        {
            WorkerManifest manifest = WorkerManifest.Read(
                Path.Combine(RDKitWorker.RuntimeFolder(), "functions.json"));

            Assert.AreEqual(WorkerClient.ProtocolVersion, manifest.Version);
            Assert.AreEqual("RDKit", manifest.Toolkit);
            Assert.IsTrue(manifest.Functions.Count > 50,
                $"Only {manifest.Functions.Count} functions were offered.");
            Assert.IsTrue(manifest.Functions.All(
                f => f.Name.StartsWith("RDKit_") || f.Name.StartsWith("Openclatura_")),
                "A function is offered to the worksheet under an unexpected name.");
        }
    }
}
