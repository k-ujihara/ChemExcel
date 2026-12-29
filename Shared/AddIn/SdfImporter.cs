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

using ChemExcel.Worker;
using ChemExcel.ExcelDna;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using Excel = Microsoft.Office.Interop.Excel;

namespace ChemExcel.AddIn
{
    /// <summary>
    /// Reads an SD file onto a new worksheet: one row per record, one column per field.
    /// </summary>
    /// <remarks>
    /// The worker reads the file a record at a time rather than all at once, so a file
    /// of any size can be imported, the progress bar keeps moving, and the import can
    /// be stopped part way. Text too long for a cell is replaced by a warning, as it is
    /// in a function's answer.
    /// </remarks>
    public sealed class SdfImporter
    {
        private const int TitleColumn = 1;
        private const int MolBlockColumn = 2;
        private const int CxSmilesColumn = 3;
        private const int FirstDataColumn = 4;

        private readonly Excel.Application application;
        private readonly WorkerClient worker;

        public SdfImporter(Excel.Application application, WorkerClient worker)
        {
            this.application = application;
            this.worker = worker;
        }

        /// <summary>
        /// Imports <paramref name="fileName"/> onto a new sheet.
        /// </summary>
        /// <param name="report">
        /// Called for each record, to show progress. It may throw to cancel the import;
        /// the rows read so far stay on the sheet.
        /// </param>
        /// <returns>How many records were read.</returns>
        public int Import(string fileName, Action<string> report = null)
        {
            int handle = (int)(double)worker.Call("$sdf_open", fileName);
            int count = 0;

            try
            {
                ExcelTool.WithoutRedrawing(application, () =>
                {
                    count = ReadInto(handle, report);
                });
            }
            finally
            {
                TryClose(handle);
            }
            return count;
        }

        private int ReadInto(int handle, Action<string> report)
        {
            var columnOfField = new Dictionary<string, int>(StringComparer.Ordinal);
            int nextColumn = FirstDataColumn;
            int row = 2;
            dynamic sheet = null;
            Excel.Range cells = null;

            while (true)
            {
                JToken record = worker.CallForJson("$sdf_next", (double)handle);
                if (record == null || record.Type == JTokenType.Null)
                {
                    break;
                }

                if (sheet == null)
                {
                    sheet = application.Sheets.Add();
                    cells = sheet.Cells;
                    cells[1, TitleColumn] = "Title";
                    cells[1, MolBlockColumn] = "MOL Text";
                    cells[1, CxSmilesColumn] = "CXSMILES";
                }

                cells[row, TitleColumn] = CellText.Fit(record.Value<string>("title") ?? "");
                cells[row, MolBlockColumn] = CellText.Fit(record.Value<string>("molblock") ?? "");
                cells[row, CxSmilesColumn] = CellText.Fit(record.Value<string>("cxsmiles") ?? "");

                foreach (JToken field in record["fields"] ?? new JArray())
                {
                    string name = field.Value<string>("name");
                    if (string.IsNullOrEmpty(name))
                    {
                        continue;
                    }
                    if (!columnOfField.TryGetValue(name, out int column))
                    {
                        column = nextColumn++;
                        columnOfField[name] = column;
                        cells[1, column] = CellText.Fit(name);
                    }
                    cells[row, column] = CellText.Fit(field.Value<string>("value") ?? "");
                }

                row++;
                report?.Invoke($"Reading record {row - 2}");
            }

            return row - 2;
        }

        private void TryClose(int handle)
        {
            try
            {
                worker.Call("$sdf_close", (double)handle);
            }
            catch (WorkerException)
            {
                // The worker has gone, which closed the file along with it.
            }
        }
    }
}
