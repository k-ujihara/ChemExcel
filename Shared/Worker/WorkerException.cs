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

namespace ChemExcel.Worker
{
    /// <summary>
    /// The worker refused a call, or could not be reached. The message is meant to be
    /// readable by the person at the worksheet.
    /// </summary>
    [Serializable]
    public class WorkerException : Exception
    {
        public WorkerException(string message)
            : base(message)
        {
        }

        public WorkerException(string message, Exception inner)
            : base(message, inner)
        {
        }

        protected WorkerException(System.Runtime.Serialization.SerializationInfo info,
                                  System.Runtime.Serialization.StreamingContext context)
            : base(info, context)
        {
        }
    }

    /// <summary>The call took longer than it was allowed, and the worker was ended.</summary>
    [Serializable]
    public class WorkerTimeoutException : WorkerException
    {
        public WorkerTimeoutException(string message)
            : base(message)
        {
        }

        protected WorkerTimeoutException(System.Runtime.Serialization.SerializationInfo info,
                                         System.Runtime.Serialization.StreamingContext context)
            : base(info, context)
        {
        }
    }
}
