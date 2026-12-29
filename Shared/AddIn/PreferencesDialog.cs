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
using System.Drawing;

using System.Windows.Forms;

namespace ChemExcel.AddIn
{
    /// <summary>
    /// Lets the person choose how structures are drawn, and how long a function may take.
    /// </summary>
    /// <remarks>
    /// There is no toolkit to choose any more: CDK-Excel draws with CDK and RDKit-Excel
    /// with RDKit. That was the one setting the two add-ins could not have agreed on,
    /// and splitting them removed it.
    /// </remarks>
    public sealed class PreferencesDialog : Form
    {
        /// <summary>The shortest edge of a drawn structure, before the person changes it.</summary>
        private const int DefaultMinimumPixels = 300;

        private readonly ComboBox coloring;
        private readonly ComboBox imageType;
        private readonly NumericUpDown minimumPixels;
        private readonly NumericUpDown seconds;

        private PreferencesDialog(string title, ChemSettings settings)
        {
            coloring = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            imageType = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            minimumPixels = new NumericUpDown
            {
                Minimum = 16,
                Maximum = 4000,
                Increment = 50,
                TextAlign = HorizontalAlignment.Right,
            };

            seconds = new NumericUpDown
            {
                Minimum = 0,
                Maximum = ChemSettings.MaximumCalculationSeconds,
                Increment = 5,
                TextAlign = HorizontalAlignment.Right,
            };

            coloring.Items.AddRange(ChemSettings.ColoringStyles);
            imageType.Items.AddRange(ChemSettings.ImageTypes);

            var layout = new TableLayoutPanel
            {
                ColumnCount = 2,
                Dock = DockStyle.Fill,
                Padding = new Padding(12),
                RowCount = 4,
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            AddRow(layout, 0, "Coloring:", coloring);
            AddRow(layout, 1, "Image type:", imageType);
            AddRow(layout, 2, "Minimum pixels:", minimumPixels);
            AddRow(layout, 3, "Seconds allowed per function (0: no limit):", seconds);

            var ok = new Button { DialogResult = DialogResult.OK, Text = "OK", AutoSize = true };
            var cancel = new Button { DialogResult = DialogResult.Cancel, Text = "Cancel", AutoSize = true };
            var reset = new Button { Text = "Reset", AutoSize = true };
            reset.Click += (sender, e) => Show(
                ChemSettings.ColoringStyles[0], ChemSettings.ImageTypes[0], DefaultMinimumPixels,
                ChemSettings.DefaultCalculationSeconds);

            var buttons = new FlowLayoutPanel
            {
                AutoSize = true,
                Dock = DockStyle.Bottom,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(12, 0, 12, 12),
            };
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(ok);
            buttons.Controls.Add(reset);

            Controls.Add(layout);
            Controls.Add(buttons);

            AcceptButton = ok;
            CancelButton = cancel;
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(460, 205);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterScreen;
            Text = title;

            Show(settings.ColoringStyle, settings.ImageType, settings.MinimumEdgePixels,
                settings.CalculationTimeoutSeconds);
        }

        private static void AddRow(TableLayoutPanel layout, int row, string caption, Control editor)
        {
            layout.Controls.Add(new Label
            {
                Anchor = AnchorStyles.Left,
                AutoSize = true,
                Margin = new Padding(3, 8, 12, 3),
                Text = caption,
            }, 0, row);
            editor.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            editor.Margin = new Padding(3, 5, 3, 5);
            layout.Controls.Add(editor, 1, row);
        }

        private void Show(string style, string type, int pixels, int allowed)
        {
            coloring.SelectedItem = style;
            imageType.SelectedItem = type;
            minimumPixels.Value = Math.Min(Math.Max(pixels, minimumPixels.Minimum), minimumPixels.Maximum);
            seconds.Value = Math.Min(Math.Max(allowed, seconds.Minimum), seconds.Maximum);
        }

        /// <summary>
        /// Shows the dialog and, if the person accepts, saves what they chose.
        /// </summary>
        /// <returns>Whether the person accepted.</returns>
        public static bool Edit(string title, ChemSettings settings)
        {
            using (var dialog = new PreferencesDialog(title, settings))
            {
                if (dialog.ShowDialog() != DialogResult.OK)
                {
                    return false;
                }

                settings.ColoringStyle = (string)dialog.coloring.SelectedItem;
                settings.ImageType = (string)dialog.imageType.SelectedItem;
                settings.MinimumEdgePixels = (int)dialog.minimumPixels.Value;
                settings.CalculationTimeoutSeconds = (int)dialog.seconds.Value;
                settings.Save();
                return true;
            }
        }

    }
}
