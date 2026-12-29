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

using ChemExcel.AddIn;
using ChemExcel.Worker;
using ExcelDna.Integration;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;

namespace ChemExcel.ExcelDna
{
    /// <summary>
    /// The worksheet half of an add-in: the worker, the cache of what it has answered,
    /// and the conversion between Excel's values and the worker's.
    /// </summary>
    /// <remarks>
    /// Both add-ins are the same program with a different worker behind it, so all of
    /// this is shared. Each add-in supplies its worker and its name.
    /// </remarks>
    public sealed class ToolkitAddIn : IDisposable
    {
        /// <summary>The name the manifest is embedded under in each add-in.</summary>
        public const string ManifestResourceName = "functions.json";

        private readonly ResultCache cache = new ResultCache();
        private readonly string productName;

        private WorkerClient worker;
        private WorkerManifest manifest;
        private string startupError;
        private TimeSpan limit = Timeout.InfiniteTimeSpan;
        private DateTime settingsSaved;
        private int settingsLookedAt;
        private int registeredCount;

        public ToolkitAddIn(string productName, Func<WorkerLaunch> describeWorker)
        {
            this.productName = productName;
            DescribeWorker = describeWorker;
        }

        private Func<WorkerLaunch> DescribeWorker { get; }

        /// <summary>The worker, started if it was not running.</summary>
        public WorkerClient Worker
        {
            get
            {
                if (worker == null)
                {
                    worker = new WorkerClient(DescribeWorker());
                }
                return worker;
            }
        }

        /// <summary>
        /// Registers the worksheet functions. The worker is not started here: a
        /// workbook that uses none of these functions should not pay for a toolkit.
        /// </summary>
        public void Open()
        {
            ReadSettings();
            try
            {
                manifest = ReadManifest();
                registeredCount = FunctionRegistrar.Register(manifest, Invoke);
            }
            catch (Exception e)
            {
                // Excel must still open. The diagnostics function explains what is wrong.
                startupError = e.Message;
                Trace.WriteLine($"{productName} could not register its functions: {e}");
            }
        }

        private void ReadSettings()
        {
            settingsLookedAt = Environment.TickCount;
            settingsSaved = ChemSettings.LastSaved(productName);
            limit = ChemSettings.Load(productName).CalculationLimit;
        }

        /// <summary>
        /// Takes up a limit changed in the ribbon's preferences, which belong to the other
        /// half of the application, without Excel having to be started again.
        /// </summary>
        private void FollowSettings()
        {
            // A recalculation can ask for a hundred thousand remembered answers, and looking
            // at the file for each would cost more than the answers do.
            if (unchecked(Environment.TickCount - settingsLookedAt) < 1000)
            {
                return;
            }
            settingsLookedAt = Environment.TickCount;
            if (ChemSettings.LastSaved(productName) == settingsSaved)
            {
                return;
            }

            TimeSpan before = limit;
            ReadSettings();
            if (limit != before)
            {
                // What ran out of time under the old limit deserves another try.
                cache.Forget(answer => answer is string text && CellText.IsWarning(text));
            }
        }

        public void Close()
        {
            Dispose();
        }

        private static WorkerManifest ReadManifest()
        {
            var assembly = Assembly.GetExecutingAssembly();
            string resource = Array.Find(assembly.GetManifestResourceNames(),
                name => name.EndsWith(ManifestResourceName, StringComparison.Ordinal));
            if (resource == null)
            {
                throw new WorkerException(
                    "This add-in was built without its function list. Build the worker first.");
            }

            using (Stream stream = assembly.GetManifestResourceStream(resource))
            using (var reader = new StreamReader(stream, Encoding.UTF8))
            {
                return WorkerManifest.Parse(reader.ReadToEnd());
            }
        }

        /// <summary>
        /// Runs one worksheet call: converts Excel's arguments, asks the worker unless
        /// the answer is already known, and converts the result back.
        /// </summary>
        public object Invoke(string function, object[] rawArguments)
        {
            // Handed on as it is, so that the last cell of a chain says what went wrong
            // in the first. An Excel error value has no room for a reason.
            string warning = CellText.WarningIn(rawArguments);
            if (warning != null)
            {
                return warning;
            }

            FollowSettings();

            object[] arguments;
            try
            {
                arguments = ConvertArguments(rawArguments);
            }
            catch (WorkerException)
            {
                return ExcelError.ExcelErrorValue;
            }

            try
            {
                return ToExcel(cache.Get(function, arguments, () => Ask(function, arguments)));
            }
            catch (WorkerException e)
            {
                Trace.WriteLine($"{function}: {e.Message}");
                return ExcelError.ExcelErrorValue;
            }
        }

        /// <summary>
        /// Asks the worker, for no longer than the person allows.
        /// </summary>
        /// <remarks>
        /// Running out of time is an answer like any other, so the cell says so, and it is
        /// remembered: otherwise each recalculation would wait as long all over again.
        /// </remarks>
        private object Ask(string function, object[] arguments)
        {
            try
            {
                return Worker.CallWithin(limit, function, arguments);
            }
            catch (WorkerTimeoutException e)
            {
                Trace.WriteLine($"{productName}: {e.Message}");
                return CellText.Error(e.Message);
            }
        }

        private static object[] ConvertArguments(object[] rawArguments)
        {
            if (rawArguments == null)
            {
                return new object[0];
            }

            var arguments = new object[rawArguments.Length];
            for (int i = 0; i < rawArguments.Length; i++)
            {
                arguments[i] = ConvertArgument(rawArguments[i]);
            }
            return arguments;
        }

        private static object ConvertArgument(object value)
        {
            switch (value)
            {
                case null:
                case ExcelMissing _:
                case ExcelEmpty _:
                    return null;
                case ExcelError _:
                    throw new WorkerException("An argument is an error value.");
                case double _:
                case bool _:
                case string _:
                    return value;
                case object[,] _:
                    throw new WorkerException("An argument is a range; a single cell is needed.");
                default:
                    return value.ToString();
            }
        }

        private static object ToExcel(object value)
        {
            object answer = Convert(value);
            return answer is string text ? CellText.Fit(text) : answer;
        }

        private static object Convert(object value)
        {
            switch (value)
            {
                case null:
                    // The function has no answer for this input, such as a descriptor
                    // that needs 3D coordinates the molecule does not have.
                    return ExcelError.ExcelErrorNA;
                case double number:
                    return double.IsNaN(number) ? (object)ExcelError.ExcelErrorNA
                         : double.IsInfinity(number) ? (object)ExcelError.ExcelErrorNum
                         : number;
                case string text:
                    return text;
                case bool flag:
                    return flag;
                case JArray list:
                    return AsJsonText(list);
                case JToken json:
                    return json.ToString(Newtonsoft.Json.Formatting.None);
                default:
                    return value.ToString();
            }
        }

        /// <summary>
        /// A descriptor's several values, as the JSON text to put in the cell.
        /// </summary>
        /// <remarks>
        /// Written here rather than by the serializer, which renders a double the
        /// shortest way that reads back as the same double: 5.142857142857143 comes
        /// out as 5.1428571428571432, and a small value as 4.88E-07. The worker sent
        /// plain digits on purpose, and a cell is read by a person before it is
        /// parsed by anything.
        /// </remarks>
        private static string AsJsonText(JArray list)
        {
            var text = new StringBuilder("[");
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0) { text.Append(','); }
                text.Append(ElementText(list[i]));
            }
            return text.Append(']').ToString();
        }

        private static string ElementText(JToken element)
        {
            switch (element.Type)
            {
                case JTokenType.Null:
                    // One value of several that the toolkit could not work out.
                    return "null";
                case JTokenType.Integer:
                    return ((long)element).ToString(CultureInfo.InvariantCulture);
                case JTokenType.Float:
                    return PlainDigits((double)element);
                case JTokenType.Boolean:
                    return (bool)element ? "true" : "false";
                default:
                    return JsonConvert.ToString(element.ToString());
            }
        }

        private static string PlainDigits(double number)
        {
            try
            {
                // The conversion rounds to the fifteen digits a double is worth,
                // which is what drops the trailing noise, and a decimal is never
                // written as an exponent.
                return ((decimal)number).ToString(CultureInfo.InvariantCulture);
            }
            catch (OverflowException)
            {
                // Larger or smaller than a decimal can hold. Rare enough that the
                // serializer's own form will do.
                return JsonConvert.ToString(number);
            }
        }

        /// <summary>
        /// A sentence or two saying whether the add-in is working, for the worksheet
        /// function each add-in exposes. It is the first thing to try when a formula
        /// returns an error and it is not clear why.
        /// </summary>
        public string Diagnostics()
        {
            var report = new StringBuilder();
            report.Append(productName).Append(": ");

            if (startupError != null)
            {
                return report.Append("not ready. ").Append(startupError).ToString();
            }

            report.Append(registeredCount.ToString(CultureInfo.InvariantCulture))
                  .Append(" functions");
            if (manifest != null && !string.IsNullOrEmpty(manifest.Toolkit))
            {
                report.Append(" from ").Append(manifest.Toolkit)
                      .Append(' ').Append(manifest.ToolkitVersion);
            }

            try
            {
                Worker.Call("$ping");
                report.Append("; the toolkit is running.");
            }
            catch (WorkerException e)
            {
                report.Append("; the toolkit is not answering: ").Append(e.Message);
                return report.ToString();
            }

            report.Append(" Remembering ")
                  .Append(cache.Count.ToString("N0", CultureInfo.InvariantCulture))
                  .Append(" answers in ").Append(Size(cache.Bytes))
                  .Append(" of ").Append(Size(cache.Budget));
            if (cache.Dropped > 0)
            {
                // Worth saying out loud: a sheet past the budget is still correct, but
                // it is recalculating things it used to get for nothing.
                report.Append(", having dropped ")
                      .Append(cache.Dropped.ToString("N0", CultureInfo.InvariantCulture))
                      .Append(" to stay inside it");
            }
            report.Append('.');

            if (!string.IsNullOrEmpty(Worker.LastError))
            {
                report.Append(" Last problem: ").Append(Worker.LastError);
            }
            return report.ToString();
        }

        /// <summary>A size somebody can read, rather than a count of bytes.</summary>
        private static string Size(long bytes)
        {
            if (bytes < 1024)
            {
                return bytes.ToString(CultureInfo.InvariantCulture) + " bytes";
            }
            if (bytes < 1024 * 1024)
            {
                return (bytes / 1024.0).ToString("0.#", CultureInfo.InvariantCulture) + " KB";
            }
            return (bytes / 1048576.0).ToString("0.#", CultureInfo.InvariantCulture) + " MB";
        }

        /// <summary>Forgets every remembered result, so the next recalculation is fresh.</summary>
        public void ClearCache()
        {
            cache.Clear();
        }

        public void Dispose()
        {
            worker?.Dispose();
            worker = null;
        }
    }
}
