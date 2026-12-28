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

using System.Globalization;
using System.Linq;

using Excel = Microsoft.Office.Interop.Excel;
using Office = Microsoft.Office.Core;

namespace ChemExcel.AddIn
{
    /// <summary>
    /// Puts pictures of chemical structures onto a worksheet, and manages the ones
    /// already there.
    /// </summary>
    /// <remarks>
    /// A picture this add-in made is recognised by its shape name, which starts with a
    /// prefix unique to the add-in. CDK-Excel and RDKit-Excel can therefore be used in
    /// the same workbook without either touching the other's pictures.
    /// </remarks>
    public sealed class ChemPictureTool
    {
        private readonly Excel.Application application;
        private readonly PictureGenerator pictures;
        private readonly string picturePrefix;

        /// <param name="picturePrefix">
        /// What this add-in names its pictures, such as "CDK-Picture ". It must end in
        /// a space and differ between add-ins.
        /// </param>
        public ChemPictureTool(Excel.Application application, PictureGenerator pictures,
                               string picturePrefix)
        {
            this.application = application;
            this.pictures = pictures;
            this.picturePrefix = picturePrefix;
        }

        /// <summary>Whether this shape is a picture this add-in made.</summary>
        public bool IsChemicalStructure(Excel.Shape shape)
        {
            return shape.Name.StartsWith(picturePrefix, StringComparison.Ordinal);
        }

        /// <summary>Draws the structure described by each non-empty cell in the range.</summary>
        /// <param name="report">
        /// Called before each cell, to show progress. It may throw to cancel.
        /// </param>
        public void AddPictures(Excel.Range range, Action<string> report = null)
        {
            if (range == null)
            {
                return;
            }

            ExcelTool.WithoutRedrawing(application, () =>
            {
                dynamic sheet = application.ActiveSheet;
                Excel.Shapes shapes = sheet.Shapes;
                var usedNames = new HashSet<string>(
                    shapes.Cast<Excel.Shape>().Select(shape => shape.Name), StringComparer.Ordinal);
                int done = 0;

                foreach (Excel.Range cell in ExcelTool.NonEmptyCells(range))
                {
                    report?.Invoke($"Drawing structure {++done}");
                    DrawOnCell(cell, usedNames);
                }

                ChemLog.Write($"Drew over {done} of the {range.Count} selected cells; "
                    + $"the sheet now has {shapes.Count} shapes.");
            });
        }

        private void DrawOnCell(Excel.Range cell, HashSet<string> usedNames)
        {
            try
            {
                string text = Convert.ToString(cell.Text);
                if (string.IsNullOrEmpty(text))
                {
                    return;
                }

                using (TempFile picture = pictures.Generate(
                    text, Convert.ToDouble(cell.Width), Convert.ToDouble(cell.Height)))
                {
                    if (picture == null)
                    {
                        return;
                    }
                    string name = NextPictureName(usedNames);
                    AddPicture(cell, picture.FileName, name);
                    usedNames.Add(name);
                }
            }
            catch (Exception e)
            {
                // One cell that will not draw must not stop the rest of the selection.
                ChemLog.Write($"This cell could not be drawn: {e.Message}");
            }
        }

        /// <summary>Puts an image file on a cell, scaled to fit and named.</summary>
        public void AddPicture(Excel.Range cell, string pictureFileName, string name)
        {
            cell.Activate();
            dynamic sheet = application.ActiveSheet;
            Excel.Shapes shapes = sheet.Shapes;

            // Excel hands these back as boxed doubles, and a boxed double cannot be
            // cast straight to float: it has to be converted.
            float left = Convert.ToSingle(cell.Left);
            float top = Convert.ToSingle(cell.Top);
            float cellWidth = Convert.ToSingle(cell.Width);
            float cellHeight = Convert.ToSingle(cell.Height);

            Excel.Shape shape = shapes.AddPicture(
                pictureFileName,
                Office.MsoTriState.msoFalse, Office.MsoTriState.msoTrue,
                left, top, cellWidth, cellHeight);
            shape.Placement = Excel.XlPlacement.xlMove;
            shape.Name = name;

            // Back to the picture's own size, then down to whichever of the cell's two
            // edges is reached first: the whole structure stays inside the cell.
            shape.ScaleHeight(1, Office.MsoTriState.msoTrue);
            shape.ScaleWidth(1, Office.MsoTriState.msoTrue);

            float cellRatio = cellWidth / cellHeight;
            float shapeRatio = shape.Width / shape.Height;
            float scale = cellRatio > shapeRatio
                ? cellHeight / shape.Height
                : cellWidth / shape.Width;

            shape.ScaleHeight(scale, Office.MsoTriState.msoTrue);
            shape.ScaleWidth(scale, Office.MsoTriState.msoTrue);
            shape.LockAspectRatio = Office.MsoTriState.msoTrue;
        }

        /// <summary>
        /// Draws every picture on the sheet again, from whatever its cell says now.
        /// Use it after changing how structures are drawn, or after editing the cells.
        /// </summary>
        public void UpdatePictures(Action<string> report = null)
        {
            dynamic sheet = application.ActiveSheet;
            Excel.Shapes shapes = sheet.Shapes;

            // Where each picture sits is noted first: the shapes are replaced below,
            // and a collection cannot be changed while it is being walked.
            var placements = shapes.Cast<Excel.Shape>()
                .Where(IsChemicalStructure)
                .Select(shape => new
                {
                    Shape = shape,
                    Row = shape.TopLeftCell.Row,
                    Column = shape.TopLeftCell.Column,
                })
                .ToList();

            ExcelTool.WithoutRedrawing(application, () =>
            {
                int done = 0;
                foreach (var placement in placements)
                {
                    report?.Invoke($"Redrawing structure {++done} of {placements.Count}");

                    Excel.Range cell = sheet.Cells[placement.Row, placement.Column];
                    string name = placement.Shape.Name;
                    placement.Shape.Delete();

                    using (TempFile picture = pictures.Generate(
                        Convert.ToString(cell.Text), Convert.ToDouble(cell.Width),
                        Convert.ToDouble(cell.Height)))
                    {
                        if (picture == null)
                        {
                            continue;
                        }
                        try
                        {
                            AddPicture(cell, picture.FileName, name);
                        }
                        catch (Exception e)
                        {
                            ChemLog.Write($"This picture could not be replaced: {e.Message}");
                        }
                    }
                }
            });
        }

        /// <summary>Shows or hides every picture this add-in made on the sheet.</summary>
        public void SetPicturesVisible(bool visible)
        {
            dynamic sheet = application.ActiveSheet;
            Excel.Shapes shapes = sheet.Shapes;
            Office.MsoTriState state = visible ? Office.MsoTriState.msoTrue : Office.MsoTriState.msoFalse;

            foreach (Excel.Shape shape in shapes.Cast<Excel.Shape>().Where(IsChemicalStructure))
            {
                shape.Visible = state;
            }
        }

        private string NextPictureName(ICollection<string> usedNames)
        {
            for (int i = 1; ; i++)
            {
                string candidate = picturePrefix + i.ToString(CultureInfo.InvariantCulture);
                if (!usedNames.Contains(candidate))
                {
                    return candidate;
                }
            }
        }
    }
}
