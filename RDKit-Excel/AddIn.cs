// MIT License
//
// Copyright (c) 2018-2026 Kazuya Ujihara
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

using ChemExcel.ExcelDna;
using ChemExcel.Worker;
using ExcelDna.Integration;
using ExcelDna.IntelliSense;
using System;
using System.Diagnostics;
using System.IO;

namespace RDKitExcel
{
    /// <summary>
    /// RDKit-Excel: RDKit as worksheet functions.
    /// </summary>
    /// <remarks>
    /// Every RDKit_ and Openclatura_ function comes from the worker's manifest, so this class holds only
    /// what Excel itself needs: opening, closing, and the two functions that are about
    /// the add-in rather than about chemistry.
    /// </remarks>
    public sealed class AddIn : IExcelAddIn
    {
        private static ToolkitAddIn instance;

        /// <summary>The running add-in.</summary>
        internal static ToolkitAddIn Instance =>
            instance ?? throw new InvalidOperationException("RDKit-Excel is not open.");

        public void AutoOpen()
        {
            // Excel-DNA loads this assembly from bytes, so it cannot say where it came
            // from. The .xll's path is the one thing that is certain.
            try
            {
                WorkerLaunch.FolderOverride = Path.GetDirectoryName(ExcelDnaUtil.XllPath);
            }
            catch (Exception e)
            {
                Trace.WriteLine($"RDKit-Excel could not work out where it is installed: {e.Message}");
            }

            instance = new ToolkitAddIn("RDKit-Excel", RDKitWorker.Describe);
            instance.Open();

            IntelliSenseServer.Install();
        }

        public void AutoClose()
        {
            IntelliSenseServer.Uninstall();
            instance?.Close();
            instance = null;
        }

        [ExcelFunction(Name = "RDKit_Spill",
            Description = "Spreads a function's JSON list over the cells beside it.")]
        public static object SpillJson(
            [ExcelArgument(Name = "value",
                Description = "The JSON to spread out, usually another function's answer.")]
            object value,
            [ExcelArgument(Name = "down",
                Description = "Run a plain list down the sheet instead of across. Default FALSE.")]
            object down)
        {
            return Spill.Expand(value, down);
        }

        [ExcelFunction(Name = "RDKit_Diagnostics",
            Description = "Reports whether RDKit-Excel and its toolkit are working.")]
        public static string Diagnostics()
        {
            return instance == null ? "RDKit-Excel is not open." : instance.Diagnostics();
        }

        [ExcelFunction(Name = "RDKit",
            Description = "Calls an RDKit function by name, for example =RDKit(\"MolLogP\", A1).")]
        public static object ByName(
            [ExcelArgument(Name = "name", Description = "The function name without its RDKit_ prefix.")]
            string name,
            [ExcelArgument(Name = "molecule_ident", Description = "SMILES, InChI or MOL block.")]
            string moleculeIdent)
        {
            if (instance == null)
            {
                return ExcelError.ExcelErrorValue;
            }
            if (string.IsNullOrEmpty(name))
            {
                return ExcelError.ExcelErrorValue;
            }

            string function = name.StartsWith("RDKit_", StringComparison.OrdinalIgnoreCase)
                ? name
                : "RDKit_" + name;
            return instance.Invoke(function, new object[] { moleculeIdent });
        }
    }
}
