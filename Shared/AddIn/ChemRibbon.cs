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
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using Office = Microsoft.Office.Core;

namespace ChemExcel.AddIn
{
    /// <summary>
    /// The add-in's tab on Excel's ribbon.
    /// </summary>
    /// <remarks>
    /// <para>The ribbon is described in XML rather than built with the designer, so that
    /// one description serves both add-ins: the tab's name and the identifiers are the
    /// only things that differ, and they have to differ, or Excel would see the two
    /// tabs as one when both add-ins are installed.</para>
    /// </remarks>
    [ComVisible(true)]
    public sealed class ChemRibbon : Office.IRibbonExtensibility
    {
        private readonly string productName;
        private readonly Func<ChemExcelAddIn> resolveAddIn;
        private readonly string prefix;

        /// <param name="resolveAddIn">
        /// How to reach the add-in, asked only when a button is pressed. Excel asks for
        /// the ribbon while the add-in is still being set up, before it has been handed
        /// the Excel it is to work with, so the add-in cannot be built here.
        /// </param>
        public ChemRibbon(string productName, Func<ChemExcelAddIn> resolveAddIn)
        {
            this.productName = productName;
            this.resolveAddIn = resolveAddIn;
            // "CDK-Excel" cannot be part of an XML identifier; "CDKExcel" can.
            prefix = productName.Replace("-", string.Empty);
        }

        public string GetCustomUI(string ribbonID)
        {
            var xml = new StringBuilder();
            xml.Append("<customUI xmlns=\"http://schemas.microsoft.com/office/2009/07/customui\">");
            xml.Append("<ribbon><tabs>");
            xml.AppendFormat("<tab id=\"{0}Tab\" label=\"{1}\">", prefix, Escape(productName));

            xml.AppendFormat("<group id=\"{0}GroupStructures\" label=\"Structures\">", prefix);
            Button(xml, "DrawStructures", "Draw", "PictureInsertFromFile", true,
                "Draws the structure each selected cell describes.");
            Button(xml, "RedrawStructures", "Redraw", "PictureBrightnessGallery", true,
                "Draws every structure on this sheet again, from what its cell says now.");
            Button(xml, "ShowStructures", "Show", "PictureShow", false,
                "Shows the structures on this sheet.");
            Button(xml, "HideStructures", "Hide", "PictureHide", false,
                "Hides the structures on this sheet, without deleting them.");
            xml.Append("</group>");

            xml.AppendFormat("<group id=\"{0}GroupData\" label=\"Data\">", prefix);
            Button(xml, "ImportSdf", "Import SD file", "ImportSavedImports", true,
                "Reads an SD file onto a new sheet: one row per record.");
            xml.Append("</group>");

            xml.AppendFormat("<group id=\"{0}GroupAddIn\" label=\"{1}\">", prefix, Escape(productName));
            Button(xml, "Preferences", "Preferences", "ControlProperties", true,
                "Chooses how structures are drawn.");
            Button(xml, "Status", "Status", "TentativeAcceptInvitation", true,
                "Reports whether the toolkit is working.");
            xml.Append("</group>");

            xml.Append("</tab></tabs></ribbon></customUI>");
            return xml.ToString();
        }

        private void Button(StringBuilder xml, string id, string label, string image, bool large,
                            string description)
        {
            xml.AppendFormat(
                "<button id=\"{0}{1}\" label=\"{2}\" imageMso=\"{3}\" size=\"{4}\" "
                + "screentip=\"{2}\" supertip=\"{5}\" onAction=\"On{1}\" />",
                prefix, id, Escape(label), image, large ? "large" : "normal", Escape(description));
        }

        private static string Escape(string text) => SecurityElement.Escape(text);

        // The ribbon calls these by name. Each is a single action, so a failure in one
        // is reported and the ribbon stays usable.

        public void OnDrawStructures(Office.IRibbonControl control) => resolveAddIn().GeneratePictures();

        public void OnRedrawStructures(Office.IRibbonControl control) => resolveAddIn().UpdatePictures();

        public void OnShowStructures(Office.IRibbonControl control) => resolveAddIn().ShowPictures(true);

        public void OnHideStructures(Office.IRibbonControl control) => resolveAddIn().ShowPictures(false);

        public void OnImportSdf(Office.IRibbonControl control) => resolveAddIn().ImportSdf();

        public void OnPreferences(Office.IRibbonControl control) => resolveAddIn().EditPreferences();

        public void OnStatus(Office.IRibbonControl control) => resolveAddIn().ShowStatus();
    }
}
