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

using ChemExcel.Worker;
using ExcelDna.Integration;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace ChemExcel.ExcelDna
{
    /// <summary>
    /// Puts the worker's functions into Excel.
    /// </summary>
    /// <remarks>
    /// The functions are not written out one by one in C#. The worker declares them,
    /// the build dumps that declaration as a manifest, and this class turns the manifest
    /// into registered worksheet functions when Excel opens the add-in. Adding a function
    /// to the worker is all it takes to get it into Excel, with its description and the
    /// names of its arguments.
    /// </remarks>
    public static class FunctionRegistrar
    {
        /// <summary>The most arguments a worksheet function may take.</summary>
        public const int MaximumParameters = 8;

        /// <summary>
        /// Registers every function in the manifest.
        /// </summary>
        /// <param name="manifest">What the worker offers.</param>
        /// <param name="call">Runs one call and returns its result.</param>
        /// <returns>How many functions were registered.</returns>
        public static int Register(WorkerManifest manifest, Func<string, object[], object> call)
        {
            if (manifest == null)
            {
                throw new ArgumentNullException(nameof(manifest));
            }
            if (call == null)
            {
                throw new ArgumentNullException(nameof(call));
            }

            var delegates = new List<Delegate>();
            var functionAttributes = new List<object>();
            var argumentAttributes = new List<List<object>>();

            foreach (WorkerFunction function in manifest.Functions)
            {
                var parameters = function.Parameters ?? new List<WorkerParameter>();
                if (parameters.Count > MaximumParameters)
                {
                    Trace.WriteLine($"{function.Name} takes more arguments than Excel is offered"
                                    + $" here ({parameters.Count}); it was not registered.");
                    continue;
                }

                delegates.Add(MakeDelegate(function.Name, parameters.Count, call));
                functionAttributes.Add(new ExcelFunctionAttribute
                {
                    Name = function.Name,
                    Description = function.Description,
                    IsHidden = false,
                });
                argumentAttributes.Add(parameters
                    .Select(parameter => (object)new ExcelArgumentAttribute
                    {
                        Name = parameter.Name,
                        Description = parameter.Optional
                            ? parameter.Description + " Optional."
                            : parameter.Description,
                        AllowReference = false,
                    })
                    .ToList());
            }

            ExcelIntegration.RegisterDelegates(delegates, functionAttributes, argumentAttributes);
            return delegates.Count;
        }

        /// <summary>
        /// A delegate of the right shape for a function of <paramref name="count"/>
        /// arguments. Excel-DNA needs a real signature, so there is one case per arity.
        /// </summary>
        private static Delegate MakeDelegate(string name, int count, Func<string, object[], object> call)
        {
            switch (count)
            {
                case 0:
                    return new Func<object>(
                        () => call(name, new object[0]));
                case 1:
                    return new Func<object, object>(
                        a => call(name, new[] { a }));
                case 2:
                    return new Func<object, object, object>(
                        (a, b) => call(name, new[] { a, b }));
                case 3:
                    return new Func<object, object, object, object>(
                        (a, b, c) => call(name, new[] { a, b, c }));
                case 4:
                    return new Func<object, object, object, object, object>(
                        (a, b, c, d) => call(name, new[] { a, b, c, d }));
                case 5:
                    return new Func<object, object, object, object, object, object>(
                        (a, b, c, d, e) => call(name, new[] { a, b, c, d, e }));
                case 6:
                    return new Func<object, object, object, object, object, object, object>(
                        (a, b, c, d, e, f) => call(name, new[] { a, b, c, d, e, f }));
                case 7:
                    return new Func<object, object, object, object, object, object, object, object>(
                        (a, b, c, d, e, f, g) => call(name, new[] { a, b, c, d, e, f, g }));
                case 8:
                    return new Func<object, object, object, object, object, object, object, object, object>(
                        (a, b, c, d, e, f, g, h) => call(name, new[] { a, b, c, d, e, f, g, h }));
                default:
                    throw new ArgumentOutOfRangeException(nameof(count));
            }
        }
    }
}
