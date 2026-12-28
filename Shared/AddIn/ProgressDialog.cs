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
using System.Drawing;
using System.Windows.Forms;

namespace ChemExcel.AddIn
{
    /// <summary>
    /// Raised inside the work when the person presses Cancel.
    /// </summary>
    [Serializable]
    public class OperationCancelledException : Exception
    {
        public OperationCancelledException()
            : base("The operation was cancelled.")
        {
        }

        protected OperationCancelledException(System.Runtime.Serialization.SerializationInfo info,
                                              System.Runtime.Serialization.StreamingContext context)
            : base(info, context)
        {
        }
    }

    /// <summary>
    /// Shows what a long job is doing, and lets the person stop it.
    /// </summary>
    /// <remarks>
    /// <para>The work runs on the thread that opened the dialog, not on a background
    /// one: it drives Excel through COM, and Excel's object model may only be used from
    /// the thread it was handed to. So the dialog is shown without blocking, and the
    /// message queue is pumped each time the work reports progress. That is also what
    /// makes Cancel responsive, since the work reports often.</para>
    /// </remarks>
    public sealed class ProgressDialog : Form
    {
        private readonly Label message;
        private readonly ProgressBar bar;
        private bool cancelled;

        private ProgressDialog(string title)
        {
            message = new Label
            {
                AutoEllipsis = true,
                Location = new Point(16, 16),
                Size = new Size(356, 24),
                Text = "Working...",
            };
            bar = new ProgressBar
            {
                Location = new Point(16, 44),
                Size = new Size(356, 20),
                Style = ProgressBarStyle.Marquee,
                MarqueeAnimationSpeed = 30,
            };
            var cancel = new Button
            {
                DialogResult = DialogResult.Cancel,
                Location = new Point(297, 76),
                Size = new Size(75, 26),
                Text = "Cancel",
                UseVisualStyleBackColor = true,
            };
            cancel.Click += (sender, e) => cancelled = true;

            Controls.Add(message);
            Controls.Add(bar);
            Controls.Add(cancel);

            CancelButton = cancel;
            ClientSize = new Size(388, 114);
            ControlBox = false;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterScreen;
            Text = title;
        }

        /// <summary>
        /// Runs <paramref name="work"/> behind a progress dialog.
        /// </summary>
        /// <param name="title">The dialog's title, such as "Drawing structures".</param>
        /// <param name="work">
        /// The work. It is given a method to call as it goes: that updates the dialog
        /// and throws <see cref="OperationCancelledException"/> once Cancel is pressed.
        /// </param>
        /// <returns>
        /// <see langword="false"/> when the person cancelled, otherwise <see langword="true"/>.
        /// </returns>
        public static bool Run(string title, Action<Action<string>> work)
        {
            using (var dialog = new ProgressDialog(title))
            {
                dialog.Show();
                dialog.Refresh();
                try
                {
                    work(dialog.Report);
                    return true;
                }
                catch (OperationCancelledException)
                {
                    return false;
                }
                finally
                {
                    dialog.Close();
                }
            }
        }

        /// <summary>
        /// Says what is happening now, and gives the dialog a chance to repaint and to
        /// notice Cancel.
        /// </summary>
        /// <exception cref="OperationCancelledException">Cancel has been pressed.</exception>
        private void Report(string what)
        {
            if (!string.IsNullOrEmpty(what))
            {
                message.Text = what;
            }
            Application.DoEvents();

            if (cancelled)
            {
                throw new OperationCancelledException();
            }
        }
    }
}
