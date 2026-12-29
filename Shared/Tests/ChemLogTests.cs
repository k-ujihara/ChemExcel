using ChemExcel.AddIn;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;

namespace ChemExcel.Tests
{
    /// <summary>A log nobody looks at must not fill the disk.</summary>
    [TestClass]
    public class ChemLogTests
    {
        [TestMethod]
        public void AFullLogIsPutAsideAndOnlyTheLastOneIsKept()
        {
            ChemLog.Open("ChemExcel-Tests-" + Guid.NewGuid().ToString("N"));
            string folder = Path.GetDirectoryName(ChemLog.Path);
            string old = Path.Combine(folder, "log.old.txt");
            try
            {
                ChemLog.Write("small");
                Assert.IsFalse(File.Exists(old));

                File.WriteAllText(ChemLog.Path, "first" + new string('x', 1024 * 1024));
                ChemLog.Write("after the first");
                StringAssert.StartsWith(File.ReadAllText(old), "first");
                StringAssert.Contains(File.ReadAllText(ChemLog.Path), "after the first");
                Assert.IsTrue(new FileInfo(ChemLog.Path).Length < 1000);

                File.WriteAllText(ChemLog.Path, "second" + new string('x', 1024 * 1024));
                ChemLog.Write("after the second");
                StringAssert.StartsWith(File.ReadAllText(old), "second");
                Assert.AreEqual(2, Directory.GetFiles(folder).Length);
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [TestMethod]
        public void ALogThatCannotBePutAsideIsStillWritten()
        {
            ChemLog.Open("ChemExcel-Tests-" + Guid.NewGuid().ToString("N"));
            string folder = Path.GetDirectoryName(ChemLog.Path);
            string old = Path.Combine(folder, "log.old.txt");
            try
            {
                File.WriteAllText(ChemLog.Path, new string('x', 1024 * 1024));
                using (new FileStream(old, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    ChemLog.Write("while it is held");
                }
                StringAssert.Contains(File.ReadAllText(ChemLog.Path), "while it is held");
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }
    }
}
