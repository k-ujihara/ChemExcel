/*
 * MIT License
 *
 * Copyright (c) 2018-2026 Kazuya Ujihara
 *
 * Permission is hereby granted, free of charge, to any person obtaining a copy
 * of this software and associated documentation files (the "Software"), to deal
 * in the Software without restriction, including without limitation the rights
 * to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
 * copies of the Software, and to permit persons to whom the Software is
 * furnished to do so, subject to the following conditions:
 *
 * The above copyright notice and this permission notice shall be included in all
 * copies or substantial portions of the Software.
 *
 * THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
 * IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
 * FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
 * AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
 * LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
 * OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
 * SOFTWARE.
 */

using System;
using System.Globalization;

namespace ChemExcel.ExcelDna
{
    /// <summary>
    /// Says in a cell why there is no answer, where Excel would hide the reason.
    /// </summary>
    /// <remarks>
    /// A cell holds 32,767 characters, and Excel drops the rest of a longer answer without
    /// a word. What is left can look whole: a fingerprint that lost its end is still a row
    /// of noughts and ones. So the cell says what happened instead, and no function of the
    /// add-in takes that sentence for a molecule.
    /// </remarks>
    public static class CellText
    {
        /// <summary>The most characters a cell holds.</summary>
        public const int MaximumLength = 32767;

        private const string Mark = "#TOO LONG: ";

        /// <summary>What a worker puts before the reason that it has no answer.</summary>
        private const string ErrorMark = "#ERROR: ";

        /// <summary>The text itself or, when a cell cannot hold it, a warning.</summary>
        public static string Fit(string text)
        {
            if (text == null || text.Length <= MaximumLength)
            {
                return text;
            }
            return Mark + text.Length.ToString("N0", CultureInfo.InvariantCulture)
                + " characters; a cell holds "
                + MaximumLength.ToString("N0", CultureInfo.InvariantCulture);
        }

        /// <summary>The text that gives a reason for having no answer.</summary>
        public static string Error(string reason)
        {
            return ErrorMark + reason;
        }

        /// <summary>Whether this is such a warning rather than an answer.</summary>
        public static bool IsWarning(string text)
        {
            return text != null
                && (text.StartsWith(Mark, StringComparison.Ordinal)
                    || text.StartsWith(ErrorMark, StringComparison.Ordinal));
        }

        /// <summary>The words by which a cell that ran out of time is recognised.</summary>
        public const string OutOfTime = " was stopped after ";

        /// <summary>Whether this says that a function ran out of time.</summary>
        public static bool IsOutOfTime(string text)
        {
            return text != null && text.StartsWith(ErrorMark, StringComparison.Ordinal)
                && text.Contains(OutOfTime);
        }

        /// <summary>The first such warning among a function's arguments, or null.</summary>
        public static string WarningIn(object[] arguments)
        {
            foreach (object argument in arguments ?? new object[0])
            {
                if (argument is string text && IsWarning(text))
                {
                    return text;
                }
            }
            return null;
        }
    }
}
