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
using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using Excel = Microsoft.Office.Interop.Excel;

namespace ChemExcel.AddIn
{
    /// <summary>
    /// What the ribbon does: everything CDK-Excel and RDKit-Excel have in common.
    /// </summary>
    /// <remarks>
    /// The two add-ins differ only in which toolkit answers and in what they are called.
    /// Each supplies those when it starts; the behaviour below is shared, so the ribbon
    /// of either is a few lines that call into this.
    /// </remarks>
    public sealed class ChemExcelAddIn : IDisposable
    {
        private readonly Func<WorkerLaunch> describeWorker;
        private WorkerClient worker;

        /// <param name="productName">"CDK-Excel" or "RDKit-Excel".</param>
        /// <param name="picturePrefix">
        /// What this add-in names the pictures it draws. It must differ between the two
        /// add-ins, so that each leaves the other's pictures alone.
        /// </param>
        public ChemExcelAddIn(string productName, string picturePrefix,
                              Excel.Application application, Func<WorkerLaunch> describeWorker)
        {
            ProductName = productName;
            PicturePrefix = picturePrefix;
            Application = application;
            this.describeWorker = describeWorker;

            ChemLog.Open(productName);
            Settings = ChemSettings.Load(productName);
        }

        public string ProductName { get; }

        public string PicturePrefix { get; }

        public Excel.Application Application { get; }

        public ChemSettings Settings { get; }

        /// <summary>The toolkit, started when it is first needed.</summary>
        public WorkerClient Worker => worker ?? (worker = new WorkerClient(describeWorker()));

        private ChemPictureTool Pictures =>
            new ChemPictureTool(Application, new PictureGenerator(Worker, Settings), PicturePrefix);

        /// <summary>
        /// Loads the worksheet functions, which live in an Excel-DNA add-in beside this
        /// one. Registering them from here means one entry in Excel's add-in list turns
        /// both the ribbon and the functions on and off together.
        /// </summary>
        /// <remarks>
        /// <para>The work is not done now. Excel will not load an .xll while an add-in
        /// is still starting: the call is accepted, answers that it worked, and leaves
        /// every formula reading #NAME?. It is therefore posted to Excel's message loop
        /// and tried again from there, where it works.</para>
        /// <para>A timer on this thread is what posts it: Excel's object model may only
        /// be used from the thread it was handed to, so a background thread is not an
        /// option.</para>
        /// </remarks>
        /// <param name="xllName">The .xll's file name, without a path.</param>
        public void RegisterFunctions(string xllName)
        {
            int attemptsLeft = 20;
            var timer = new Timer { Interval = 250 };
            timer.Tick += (sender, e) =>
            {
                if (TryRegisterFunctions(xllName) || --attemptsLeft <= 0)
                {
                    timer.Stop();
                    timer.Dispose();
                    if (!FunctionsLoaded)
                    {
                        ChemLog.Write($"{ProductName} gave up loading its worksheet "
                            + $"functions: {lastRegistrationProblem ?? "Excel never accepted them."}");
                    }
                }
            };
            timer.Start();
        }

        /// <summary>Whether the worksheet functions are loaded.</summary>
        public bool FunctionsLoaded { get; private set; }

        /// <summary>Why the last attempt to load them failed, if one did.</summary>
        private string lastRegistrationProblem;

        private bool TryRegisterFunctions(string xllName)
        {
            string folder = WorkerLaunch.AddInFolder();
            if (folder == null)
            {
                ChemLog.Write($"{ProductName} could not work out where it is installed.");
                return true;
            }

            string path = Path.Combine(folder, xllName);
            if (!File.Exists(path))
            {
                ChemLog.Write($"{ProductName} has no worksheet functions: '{path}' is missing.");
                return true;
            }

            try
            {
                FunctionsLoaded = Application.RegisterXLL(path);
                if (FunctionsLoaded)
                {
                    ChemLog.Write($"The worksheet functions are loaded, from '{path}'.");
                }
                return FunctionsLoaded;
            }
            catch (Exception e)
            {
                // Excel refuses while it is busy; that is what the retries are for, so
                // this is only worth saying once the retries have run out.
                lastRegistrationProblem = e.Message;
                return false;
            }
        }

        /// <summary>Draws the structure each selected cell describes.</summary>
        public void GeneratePictures()
        {
            WithSelectionKept(() =>
            {
                if (!(Application.Selection is Excel.Range selection))
                {
                    return;
                }
                ChemPictureTool tool = Pictures;
                ProgressDialog.Run($"{ProductName}: drawing structures",
                    report => tool.AddPictures(selection, report));
            });
        }

        /// <summary>Draws every picture on the sheet again, from what its cell says now.</summary>
        public void UpdatePictures()
        {
            WithSelectionKept(() =>
            {
                ChemPictureTool tool = Pictures;
                ProgressDialog.Run($"{ProductName}: redrawing structures",
                    report => tool.UpdatePictures(report));
            });
        }

        /// <summary>Shows or hides the pictures this add-in drew on the sheet.</summary>
        public void ShowPictures(bool visible)
        {
            Run(() => Pictures.SetPicturesVisible(visible));
        }

        /// <summary>Asks for an SD file and reads it onto a new sheet.</summary>
        public void ImportSdf()
        {
            string fileName;
            using (var open = new OpenFileDialog
            {
                Filter = "SD file (*.sdf;*.sd)|*.sdf;*.sd|All files (*.*)|*.*",
                FilterIndex = 1,
                Title = $"{ProductName}: import an SD file",
            })
            {
                if (open.ShowDialog() != DialogResult.OK)
                {
                    return;
                }
                fileName = open.FileName;
            }

            ImportSdf(fileName);
        }

        /// <summary>Reads an SD file onto a new sheet.</summary>
        public void ImportSdf(string fileName)
        {
            Run(() =>
            {
                var importer = new SdfImporter(Application, Worker);
                ProgressDialog.Run($"{ProductName}: importing {Path.GetFileName(fileName)}",
                    report => importer.Import(fileName, report));
            });
        }

        /// <summary>
        /// Lets the person change how structures are drawn and how long a function may
        /// take, and offers to bring what is already on the sheet up to date, so that the
        /// change is visible at once.
        /// </summary>
        public void EditPreferences()
        {
            var drawing = (Settings.ColoringStyle, Settings.ImageType, Settings.MinimumEdgePixels);
            int seconds = Settings.CalculationTimeoutSeconds;
            if (!PreferencesDialog.Edit($"{ProductName}: preferences", Settings))
            {
                return;
            }

            if (Settings.CalculationTimeoutSeconds != seconds)
            {
                Run(OfferToTryAgain);
            }
            if (drawing.Equals((Settings.ColoringStyle, Settings.ImageType, Settings.MinimumEdgePixels)))
            {
                return;
            }

            DialogResult redraw = MessageBox.Show(
                "Redraw the structures already on this sheet with the new settings?",
                ProductName, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (redraw == DialogResult.Yes)
            {
                UpdatePictures();
            }
        }

        /// <summary>
        /// Offers to calculate the cells of this sheet that ran out of time again. The
        /// worksheet functions take up the new limit by themselves, but Excel sees no
        /// reason to ask them again.
        /// </summary>
        private void OfferToTryAgain()
        {
            Excel.Range cells = Application.ActiveSheet is Excel.Worksheet sheet
                ? ExcelTool.OutOfTimeCells(Application, sheet)
                : null;
            if (cells == null)
            {
                return;
            }

            DialogResult again = MessageBox.Show(
                $"{cells.Count} cells on this sheet ran out of time. Calculate them again with the new limit?",
                ProductName, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (again == DialogResult.Yes)
            {
                cells.Dirty();
                Application.Calculate();
            }
        }

        /// <summary>Reports whether the toolkit is working, for the ribbon's About.</summary>
        public void ShowStatus()
        {
            string status;
            try
            {
                Worker.Call("$ping");
                status = "The toolkit is running.";
            }
            catch (WorkerException e)
            {
                status = "The toolkit is not answering:" + Environment.NewLine + e.Message;
            }

            status += Environment.NewLine + Environment.NewLine
                + (FunctionsLoaded
                    ? "The worksheet functions are loaded."
                    : "The worksheet functions are not loaded.");

            if (ChemLog.Path != null)
            {
                status += Environment.NewLine + Environment.NewLine
                    + "A record of what this add-in has done is kept in:"
                    + Environment.NewLine + ChemLog.Path;
            }

            MessageBox.Show(status, ProductName, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        /// <summary>
        /// Runs a ribbon action, telling the person plainly when the toolkit refuses.
        /// A button press, unlike a formula, deserves an explanation rather than an
        /// error value in a cell.
        /// </summary>
        private void Run(Action action)
        {
            try
            {
                action();
            }
            catch (WorkerException e)
            {
                MessageBox.Show(e.Message, ProductName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception e)
            {
                ChemLog.Write($"{ProductName}: {e}");
                MessageBox.Show(
                    "Something went wrong:" + Environment.NewLine + e.Message,
                    ProductName, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// Runs an action and puts the selection back afterwards. Drawing a picture
        /// activates the cell it goes on, which would otherwise leave the person
        /// somewhere they did not ask to be.
        /// </summary>
        private void WithSelectionKept(Action action)
        {
            dynamic selection = null;
            try
            {
                selection = Application.Selection;
            }
            catch (Exception)
            {
                // No selection, such as when no workbook is open.
            }

            Run(action);

            if (selection != null)
            {
                try
                {
                    selection.Select();
                }
                catch (Exception e)
                {
                    ChemLog.Write($"The selection could not be restored: {e.Message}");
                }
            }
        }

        public void Dispose()
        {
            Settings.Save();
            worker?.Dispose();
            worker = null;
        }
    }
}
