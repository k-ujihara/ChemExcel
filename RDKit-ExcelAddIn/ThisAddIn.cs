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

using ChemExcel.AddIn;
using ChemExcel.Worker;
using System;
using Office = Microsoft.Office.Core;

namespace RDKitExcelAddIn
{
    /// <summary>
    /// RDKit-Excel's Office add-in: the ribbon, and the worksheet functions it loads.
    /// </summary>
    /// <remarks>
    /// Almost nothing happens here. What the add-in does is in
    /// <see cref="ChemExcelAddIn"/>, which CDK-Excel shares; this class only says
    /// which toolkit answers and what this add-in is called.
    /// </remarks>
    public partial class ThisAddIn
    {
        /// <summary>The name this add-in is known by, in its window titles and settings.</summary>
        public const string ProductName = "RDKit-Excel";

        /// <summary>
        /// What this add-in names the pictures it draws. CDK-Excel uses a different
        /// prefix, so the two can draw in one workbook without disturbing each other.
        /// </summary>
        public const string PicturePrefix = "RDKit-Picture ";

        /// <summary>The Excel-DNA add-in holding the RDKit_ and Openclatura_ functions.</summary>
        /// <remarks>
        /// There is one for each bitness of Excel. This add-in runs inside Excel, so its
        /// own process says which one Excel can load.
        /// </remarks>
        public static string FunctionsXll => Environment.Is64BitProcess
            ? "RDKit-Excel-AddIn64-packed.xll"
            : "RDKit-Excel-AddIn-packed.xll";

        private ChemExcelAddIn chem;
        private ChemAutomation automation;

        /// <summary>
        /// The shared behaviour, made on first use: when Excel starts, or when a
        /// ribbon button is first pressed.
        /// </summary>
        internal ChemExcelAddIn Chem =>
            chem ?? (chem = new ChemExcelAddIn(ProductName, PicturePrefix, Application, RDKitWorker.Describe));

        protected override Office.IRibbonExtensibility CreateRibbonExtensibilityObject()
        {
            // Excel asks for the ribbon before this add-in has been handed the Excel it
            // is to work with, so the ribbon is given a way to find the add-in later
            // rather than the add-in itself.
            return new ChemRibbon(ProductName, () => Globals.ThisAddIn.Chem);
        }

        protected override object RequestComAddInAutomationService()
        {
            // Asked for before startup, like the ribbon, so the add-in is found later.
            return automation ?? (automation = new ChemAutomation(() => Globals.ThisAddIn.Chem));
        }

        private void ThisAddIn_Startup(object sender, EventArgs e)
        {
            Chem.RegisterFunctions(FunctionsXll);
        }

        private void ThisAddIn_Shutdown(object sender, EventArgs e)
        {
            chem?.Dispose();
            chem = null;
        }

        #region VSTO generated code

        /// <summary>
        /// Required by the designer. Do not change it in the editor.
        /// </summary>
        private void InternalStartup()
        {
            Startup += ThisAddIn_Startup;
            Shutdown += ThisAddIn_Shutdown;
        }

        #endregion
    }
}
