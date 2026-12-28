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

using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace ChemExcel.Worker
{
    /// <summary>
    /// Talks to the toolkit worker: a child process that does the chemistry.
    /// </summary>
    /// <remarks>
    /// <para>The chemistry toolkits this add-in is built on are a Java library and a
    /// Python library. Neither can be called from .NET directly, and neither should be
    /// loaded into Excel's own process: a crash deep in a native library would take the
    /// workbook down with it. So each runs as a child process and is spoken to over its
    /// standard input and output, one line of JSON per request and per reply.</para>
    /// <para>The process is started the first time something is asked of it, and lives
    /// until Excel closes. If it dies, the next call starts a new one, so a worksheet
    /// recovers by recalculating.</para>
    /// </remarks>
    public sealed class WorkerClient : IDisposable
    {
        /// <summary>The wire format this client speaks; the worker must agree.</summary>
        public const int ProtocolVersion = 1;

        private readonly WorkerLaunch launch;
        private readonly object gate = new object();

        private Process process;
        private StreamWriter requests;
        private StreamReader replies;
        private int nextId;
        private bool disposed;

        public WorkerClient(WorkerLaunch launch)
        {
            this.launch = launch ?? throw new ArgumentNullException(nameof(launch));
        }

        /// <summary>What went wrong the last time, for the diagnostics function.</summary>
        public string LastError { get; private set; }

        /// <summary>Whether a worker process is running right now.</summary>
        public bool IsRunning
        {
            get
            {
                lock (gate)
                {
                    return process != null && !process.HasExited;
                }
            }
        }

        public string Description => launch.Description;

        /// <summary>
        /// Calls a worker function and returns its result: a <see cref="double"/>,
        /// <see cref="string"/>, <see cref="bool"/>, or <see langword="null"/> when the
        /// function has no answer for this input.
        /// </summary>
        /// <exception cref="WorkerException">
        /// The worker refused the call, or could not be reached.
        /// </exception>
        public object Call(string function, params object[] arguments)
        {
            lock (gate)
            {
                try
                {
                    return CallLocked(function, arguments);
                }
                catch (WorkerException e)
                {
                    LastError = e.Message;
                    throw;
                }
                catch (Exception e) when (e is IOException || e is ObjectDisposedException
                                          || e is InvalidOperationException)
                {
                    // The pipe broke: the worker is gone. Drop it so the next call
                    // starts a fresh one, and tell the caller this one did not happen.
                    Stop();
                    LastError = $"{launch.Description} stopped unexpectedly: {e.Message}";
                    throw new WorkerException(LastError, e);
                }
            }
        }

        private object CallLocked(string function, object[] arguments)
        {
            EnsureStarted();

            int id = ++nextId;
            var request = new JObject
            {
                ["id"] = id,
                ["fn"] = function,
                ["args"] = ToJsonArguments(arguments),
            };

            requests.Write(request.ToString(Formatting.None));
            requests.Write('\n');
            requests.Flush();

            string line = replies.ReadLine();
            if (line == null)
            {
                Stop();
                throw new WorkerException($"{launch.Description} stopped without answering.");
            }

            JObject reply;
            try
            {
                reply = JObject.Parse(line);
            }
            catch (JsonException e)
            {
                Stop();
                throw new WorkerException($"{launch.Description} sent something unreadable.", e);
            }

            if (reply.Value<bool?>("ok") != true)
            {
                throw new WorkerException(reply.Value<string>("error") ?? "The call failed.");
            }

            return FromJson(reply["value"]);
        }

        private static JArray ToJsonArguments(object[] arguments)
        {
            var array = new JArray();
            if (arguments != null)
            {
                foreach (object argument in arguments)
                {
                    array.Add(argument == null ? JValue.CreateNull() : new JValue(argument));
                }
            }
            return array;
        }

        private static object FromJson(JToken value)
        {
            if (value == null || value.Type == JTokenType.Null || value.Type == JTokenType.Undefined)
            {
                return null;
            }
            switch (value.Type)
            {
                case JTokenType.Integer:
                case JTokenType.Float:
                    return value.Value<double>();
                case JTokenType.Boolean:
                    return value.Value<bool>();
                case JTokenType.String:
                    return value.Value<string>();
                default:
                    // An object or array: the add-in's own calls know how to read these.
                    return value;
            }
        }

        /// <summary>The raw JSON a call returned, for the add-in's own structured calls.</summary>
        public JToken CallForJson(string function, params object[] arguments)
        {
            object value = Call(function, arguments);
            return value as JToken ?? (value == null ? null : JToken.FromObject(value));
        }

        private void EnsureStarted()
        {
            if (disposed)
            {
                throw new WorkerException($"{launch.Description} has been shut down.");
            }
            if (process != null && !process.HasExited)
            {
                return;
            }

            Stop();
            Start();
        }

        private void Start()
        {
            if (!File.Exists(launch.FileName))
            {
                throw new WorkerException(
                    $"{launch.Description} is not installed: '{launch.FileName}' is missing.");
            }

            var startInfo = new ProcessStartInfo(launch.FileName, launch.Arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = launch.WorkingDirectory,
                StandardOutputEncoding = new UTF8Encoding(false),
            };
            foreach (var variable in launch.Environment)
            {
                startInfo.EnvironmentVariables[variable.Key] = variable.Value;
            }

            try
            {
                process = Process.Start(startInfo);
            }
            catch (Exception e)
            {
                throw new WorkerException($"{launch.Description} could not be started: {e.Message}", e);
            }

            // A worker must never outlive Excel: it holds a hundred megabytes, and one
            // left behind is invisible. Excel does not always unload an add-in before
            // it exits, and an Excel that crashes unloads nothing, so Windows is asked
            // to end the worker with this process whatever happens to it.
            WorkerJob.TieToThisProcess(process);

            // Standard input has to be UTF-8 without a byte order mark: the worker reads
            // the very first line as JSON.
            requests = new StreamWriter(process.StandardInput.BaseStream, new UTF8Encoding(false));
            replies = process.StandardOutput;

            // The worker reports its diagnostics on standard error. Reading it keeps the
            // pipe from filling up and stopping the worker, and puts the text somewhere
            // a developer can see it.
            process.ErrorDataReceived += (sender, e) =>
            {
                if (!string.IsNullOrEmpty(e.Data))
                {
                    Trace.WriteLine($"{launch.Description}: {e.Data}");
                }
            };
            process.BeginErrorReadLine();

            CheckProtocol();
        }

        private void CheckProtocol()
        {
            object answer;
            try
            {
                answer = CallLocked("$ping", new object[0]);
            }
            catch (Exception e)
            {
                Stop();
                throw new WorkerException($"{launch.Description} did not answer when it started. "
                                          + "It may be missing part of its runtime.", e);
            }

            int version = answer is double number ? (int)number : -1;
            if (version != ProtocolVersion)
            {
                Stop();
                throw new WorkerException(
                    $"{launch.Description} speaks version {version.ToString(CultureInfo.InvariantCulture)}"
                    + $" but this add-in speaks version {ProtocolVersion}."
                    + " The add-in and its worker are from different builds.");
            }
        }

        private void Stop()
        {
            Process stopping = process;
            process = null;
            requests = null;
            replies = null;

            if (stopping == null)
            {
                return;
            }

            try
            {
                if (!stopping.HasExited)
                {
                    // Closing standard input is how the worker is asked to finish: it
                    // reads to the end of input and returns.
                    try
                    {
                        stopping.StandardInput.Close();
                    }
                    catch (Exception)
                    {
                        // Already gone.
                    }
                    if (!stopping.WaitForExit(2000))
                    {
                        stopping.Kill();
                    }
                }
            }
            catch (Exception e)
            {
                Trace.WriteLine($"{launch.Description} could not be stopped cleanly: {e.Message}");
            }
            finally
            {
                stopping.Dispose();
            }
        }

        public void Dispose()
        {
            lock (gate)
            {
                if (disposed)
                {
                    return;
                }
                disposed = true;
                Stop();
            }
        }
    }
}
