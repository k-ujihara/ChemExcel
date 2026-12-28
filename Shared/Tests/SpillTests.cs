/*
 * MIT License
 *
 * Copyright (c) 2018-2026 Kazuya Ujihara
 *
 * Permission is hereby granted, free of charge, to any person obtaining a copy
 * of this software and associated documentation files (the "Software"), to deal
 * in the Software without restriction, including without limitation the rights
 * to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
 * copies of the Software, and to permit persons to whom the Software is
 * furnished to do so, subject to the following conditions:
 *
 * The above copyright notice and this permission notice shall be included in all
 * copies or substantial portions of the Software.
 *
 * THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
 * IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
 * FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
 * AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
 * LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
 * OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
 * SOFTWARE.
 */

using ChemExcel.ExcelDna;
using ExcelDna.Integration;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ChemExcel.Tests
{
    /// <summary>Turning a cell of JSON into a range of cells.</summary>
    [TestClass]
    public class SpillTests
    {
        private static object[,] Grid(object value, object down = null)
        {
            object spilled = Spill.Expand(value, down);
            Assert.IsInstanceOfType(spilled, typeof(object[,]),
                $"'{value}' did not come back as a range.");
            return (object[,])spilled;
        }

        [TestMethod]
        public void APlainListRunsAcrossTheSheet()
        {
            object[,] cells = Grid("[1,2,3]");
            Assert.AreEqual(1, cells.GetLength(0));
            Assert.AreEqual(3, cells.GetLength(1));
            Assert.AreEqual(1.0, cells[0, 0]);
            Assert.AreEqual(3.0, cells[0, 2]);
        }

        [TestMethod]
        public void APlainListRunsDownIfAsked()
        {
            // 114 values across a sheet is not something anyone can read.
            object[,] cells = Grid("[1,2,3]", true);
            Assert.AreEqual(3, cells.GetLength(0));
            Assert.AreEqual(1, cells.GetLength(1));
            Assert.AreEqual(2.0, cells[1, 0]);
        }

        [TestMethod]
        public void TheFlagIsReadHoweverItWasWritten()
        {
            // Excel hands over TRUE as a boolean, but a cell holding 1, or the
            // word as text, means the same to whoever typed it.
            foreach (object yes in new object[] { true, 1.0, "TRUE", "true" })
            {
                Assert.AreEqual(3, Grid("[1,2,3]", yes).GetLength(0), $"for {yes}");
            }
            foreach (object no in new object[] { false, 0.0, "", null })
            {
                Assert.AreEqual(1, Grid("[1,2,3]", no).GetLength(0), $"for {no}");
            }
        }

        [TestMethod]
        public void AListOfListsBecomesATable()
        {
            object[,] cells = Grid("[[1,2,3],[4,5,6]]");
            Assert.AreEqual(2, cells.GetLength(0));
            Assert.AreEqual(3, cells.GetLength(1));
            Assert.AreEqual(6.0, cells[1, 2]);
        }

        [TestMethod]
        public void ShortRowsAreFilledOutWithBlanks()
        {
            // A range has to be a rectangle, so the width is the longest row and
            // the rest is padding. It must not be a zero: a column of padding
            // zeros reads as data and would be averaged with the rest.
            object[,] cells = Grid("[[1,2],[3,4,5,6]]");
            Assert.AreEqual(2, cells.GetLength(0));
            Assert.AreEqual(4, cells.GetLength(1));
            Assert.AreEqual(2.0, cells[0, 1]);
            Assert.AreEqual("", cells[0, 2]);
            Assert.AreEqual("", cells[0, 3]);
            Assert.AreEqual(6.0, cells[1, 3]);
        }

        [TestMethod]
        public void AValueAmongListsKeepsARowToItself()
        {
            object[,] cells = Grid("[[1,2],3,[4,5,6]]");
            Assert.AreEqual(3, cells.GetLength(0));
            Assert.AreEqual(3, cells.GetLength(1));
            Assert.AreEqual(3.0, cells[1, 0]);
            Assert.AreEqual("", cells[1, 1]);
        }

        [TestMethod]
        public void AValueWithNoAnswerIsNotAValueOfZero()
        {
            object[,] cells = Grid("[1,null,3]");
            Assert.AreEqual(1.0, cells[0, 0]);
            Assert.AreEqual(ExcelError.ExcelErrorNA, cells[0, 1]);
            Assert.AreEqual(3.0, cells[0, 2]);
        }

        [TestMethod]
        public void StringsAndFlagsArriveAsThemselves()
        {
            object[,] cells = Grid("[\"catechol\",true]");
            Assert.AreEqual("catechol", cells[0, 0]);
            Assert.AreEqual(true, cells[0, 1]);
        }

        [TestMethod]
        public void SomethingDeeperThanATableKeepsItsText()
        {
            // Two levels is what a sheet can hold. A third is left as its JSON
            // rather than dropped, so that nothing goes missing silently.
            object[,] cells = Grid("[[1,[2,3]],[4,5]]");
            Assert.AreEqual(1.0, cells[0, 0]);
            Assert.AreEqual("[2,3]", cells[0, 1]);
        }

        [TestMethod]
        public void WhatIsNotAListIsLeftAlone()
        {
            // Only a leading bracket means JSON. Text that is not a list is
            // that text, and a number from a cell arrives as a number already.
            Assert.AreEqual("42", Spill.Expand("42", null));
            Assert.AreEqual("not json", Spill.Expand("not json", null));
            Assert.AreEqual(2.5, Spill.Expand(2.5, null));
            Assert.AreEqual(true, Spill.Expand(true, null));
        }

        [TestMethod]
        public void NothingToSpreadOutSaysSo()
        {
            Assert.AreEqual(ExcelError.ExcelErrorNA, Spill.Expand("[]", null));
            Assert.AreEqual(ExcelError.ExcelErrorNA, Spill.Expand("", null));
            Assert.AreEqual(ExcelError.ExcelErrorNA, Spill.Expand(null, null));
            // An error on the way in should not become the text "#VALUE!".
            Assert.AreEqual(ExcelError.ExcelErrorNA,
                Spill.Expand(ExcelError.ExcelErrorValue, null));
        }

        [TestMethod]
        public void BrokenJsonIsRefused()
        {
            Assert.AreEqual(ExcelError.ExcelErrorValue, Spill.Expand("[1,2", null));
            Assert.AreEqual(ExcelError.ExcelErrorValue, Spill.Expand("[{]", null));

            // The reader is forgiving about a gap, and reading it as a missing
            // value rather than refusing the lot is the kinder answer.
            object[,] gap = Grid("[1,,2]");
            Assert.AreEqual(3, gap.GetLength(1));
        }
    }
}
