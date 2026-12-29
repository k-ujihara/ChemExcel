// MIT License
//
// Copyright (c) 2020-2026 Kazuya Ujihara
//
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
//
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using System;
using System.Collections.Generic;
using Excel = Microsoft.Office.Interop.Excel;

namespace ChemExcel.AddIn
{
    /// <summary>Small things that make working with Excel's object model bearable.</summary>
    public static class ExcelTool
    {
        /// <summary>All of the text in a cell, however long it is.</summary>
        /// <remarks>
        /// What Excel shows of a cell, its Text, stops after 8,221 characters, which cuts
        /// the MOL block of a large molecule short. The value has all of it. A cell that
        /// holds no text, such as a number, is still read as it is shown.
        /// </remarks>
        public static string TextOf(Excel.Range cell)
        {
            return cell.Value2 as string ?? Convert.ToString(cell.Text);
        }

        /// <summary>The cells of a sheet whose function ran out of time, or null.</summary>
        public static Excel.Range OutOfTimeCells(Excel.Application application, Excel.Worksheet sheet)
        {
            Excel.Range used = sheet.UsedRange;
            Excel.Range found = used.Find(ChemExcel.ExcelDna.CellText.OutOfTime,
                LookIn: Excel.XlFindLookIn.xlValues, LookAt: Excel.XlLookAt.xlPart);
            Excel.Range all = null;
            string first = found?.Address;
            while (found != null)
            {
                if ((bool)found.HasFormula
                    && ChemExcel.ExcelDna.CellText.IsOutOfTime(found.Value2 as string))
                {
                    all = all == null ? found : application.Union(all, found);
                }
                found = used.FindNext(found);
                if (found?.Address == first)
                {
                    break;
                }
            }
            return all;
        }

        /// <summary>
        /// The cells of <paramref name="range"/> that have something in them.
        /// </summary>
        /// <remarks>
        /// A selection can be a whole column, so visiting every cell is not an option.
        /// Excel's own Find walks only the used cells; the first cell is handled apart
        /// from the rest because Find does not start where the range does.
        /// </remarks>
        public static IEnumerable<Excel.Range> NonEmptyCells(Excel.Range range)
        {
            if (range == null)
            {
                yield break;
            }

            var first = (Excel.Range)range.Cells[1];
            var firstPosition = Tuple.Create(first.Column, first.Row);
            if (!string.IsNullOrEmpty(Convert.ToString(first.Text)))
            {
                yield return first;
            }

            // Find on a single cell looks outside it, which would wander off the range.
            if (range.Count == 1)
            {
                yield break;
            }

            Excel.Range found = range.Find("*");
            if (found == null)
            {
                yield break;
            }

            var firstFoundPosition = Tuple.Create(found.Column, found.Row);
            if (firstFoundPosition.Equals(firstPosition))
            {
                yield break;
            }
            yield return found;

            int cellCount = range.Count;
            for (int i = 0; i < cellCount; i++)
            {
                Excel.Range next = range.FindNext(found);
                if (next == null)
                {
                    yield break;
                }

                var position = Tuple.Create(next.Column, next.Row);
                if (position.Equals(firstPosition) || position.Equals(firstFoundPosition))
                {
                    // Back where we started: every non-empty cell has been seen.
                    yield break;
                }

                yield return next;
                found = next;
            }
        }

        /// <summary>
        /// Runs <paramref name="work"/> with screen updating and recalculation off, and
        /// puts both back afterwards. Adding hundreds of pictures is unusably slow
        /// otherwise.
        /// </summary>
        public static void WithoutRedrawing(Excel.Application application, Action work)
        {
            bool screenUpdating = true;
            Excel.XlCalculation calculation = Excel.XlCalculation.xlCalculationAutomatic;

            try
            {
                screenUpdating = application.ScreenUpdating;
                calculation = application.Calculation;
                application.ScreenUpdating = false;
                application.Calculation = Excel.XlCalculation.xlCalculationManual;
            }
            catch (Exception)
            {
                // Calculation cannot be set when no workbook is open; carry on anyway.
            }

            try
            {
                work();
            }
            finally
            {
                TryRestore(() => application.Calculation = calculation);
                TryRestore(() => application.ScreenUpdating = screenUpdating);
            }
        }

        private static void TryRestore(Action restore)
        {
            try
            {
                restore();
            }
            catch (Exception)
            {
                // Excel may be busy or closing; there is nothing useful to do.
            }
        }
    }
}
