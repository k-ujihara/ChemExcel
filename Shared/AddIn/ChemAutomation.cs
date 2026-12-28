// MIT License
//
// Copyright (c) 2026 Kazuya Ujihara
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
using System.Runtime.InteropServices;

namespace ChemExcel.AddIn
{
    /// <summary>
    /// What the ribbon does, reachable from a macro.
    /// </summary>
    /// <remarks>
    /// <para>Everything here can also be done by hand from the ribbon. It is exposed so
    /// that a workbook that fills a column by formula can go on to draw it, without
    /// somebody having to press a button each time.</para>
    /// <para>From VBA:</para>
    /// <code>
    /// Application.COMAddIns("CDK-ExcelAddIn").Object.DrawStructures
    /// </code>
    /// </remarks>
    [ComVisible(true)]
    [ClassInterface(ClassInterfaceType.AutoDual)]
    public sealed class ChemAutomation
    {
        private readonly Func<ChemExcelAddIn> resolveAddIn;

        internal ChemAutomation(Func<ChemExcelAddIn> resolveAddIn)
        {
            this.resolveAddIn = resolveAddIn;
        }

        /// <summary>Whether the worksheet functions are loaded.</summary>
        public bool FunctionsLoaded => resolveAddIn().FunctionsLoaded;

        /// <summary>Whether the toolkit answers.</summary>
        public bool ToolkitIsRunning
        {
            get
            {
                try
                {
                    resolveAddIn().Worker.Call("$ping");
                    return true;
                }
                catch (Exception)
                {
                    return false;
                }
            }
        }

        /// <summary>Draws the structure each selected cell describes.</summary>
        public void DrawStructures() => resolveAddIn().GeneratePictures();

        /// <summary>Draws every structure on the sheet again, from what its cell says now.</summary>
        public void RedrawStructures() => resolveAddIn().UpdatePictures();

        /// <summary>Shows the structures on the sheet.</summary>
        public void ShowStructures() => resolveAddIn().ShowPictures(true);

        /// <summary>Hides the structures on the sheet, without deleting them.</summary>
        public void HideStructures() => resolveAddIn().ShowPictures(false);

        /// <summary>Reads an SD file onto a new sheet.</summary>
        public void ImportSdf(string fileName) => resolveAddIn().ImportSdf(fileName);
    }
}
