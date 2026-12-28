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
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ChemExcel.Worker
{
    /// <summary>
    /// Ties the workers' lifetime to Excel's, so that none can outlive it.
    /// </summary>
    /// <remarks>
    /// <para>A worker holds a hundred megabytes or so. Asking it to finish when the
    /// add-in closes is not enough on its own: Excel does not always unload an add-in
    /// before it exits, and an Excel that crashes unloads nothing. A worker left behind
    /// is invisible, and another is left behind every time Excel runs.</para>
    /// <para>So every worker is put in a job object that Windows closes when this
    /// process ends, however it ends, and closing it ends the workers with it. Asking
    /// politely still comes first; this is what catches the rest.</para>
    /// </remarks>
    internal static class WorkerJob
    {
        private static readonly object Gate = new object();

        private static IntPtr job = IntPtr.Zero;

        private static bool unavailable;

        /// <summary>
        /// Arranges for <paramref name="process"/> to be ended when this process ends.
        /// </summary>
        public static void TieToThisProcess(Process process)
        {
            lock (Gate)
            {
                if (unavailable)
                {
                    return;
                }

                try
                {
                    if (job == IntPtr.Zero)
                    {
                        job = CreateJob();
                    }
                    if (job != IntPtr.Zero)
                    {
                        AssignProcessToJobObject(job, process.Handle);
                    }
                }
                catch (Exception e)
                {
                    // Windows may refuse, for instance where another job already holds
                    // this process and will not nest. The worker is still asked to
                    // finish when the add-in closes; only the safety net is lost.
                    Trace.WriteLine($"A worker could not be tied to Excel's lifetime: {e.Message}");
                    unavailable = true;
                }
            }
        }

        private static IntPtr CreateJob()
        {
            IntPtr created = CreateJobObject(IntPtr.Zero, null);
            if (created == IntPtr.Zero)
            {
                unavailable = true;
                return IntPtr.Zero;
            }

            var limits = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
            limits.BasicLimitInformation.LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE;

            int size = Marshal.SizeOf(typeof(JOBOBJECT_EXTENDED_LIMIT_INFORMATION));
            IntPtr buffer = Marshal.AllocHGlobal(size);
            try
            {
                Marshal.StructureToPtr(limits, buffer, false);
                if (!SetInformationJobObject(created, ExtendedLimitInformation, buffer, (uint)size))
                {
                    CloseHandle(created);
                    unavailable = true;
                    return IntPtr.Zero;
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }

            // The handle is deliberately never closed: Windows closes it when this
            // process ends, and that is the moment the workers are to be ended.
            return created;
        }

        private const int ExtendedLimitInformation = 9;

        private const uint JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x2000;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateJobObject(IntPtr attributes, string name);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetInformationJobObject(IntPtr job, int infoClass,
                                                           IntPtr info, uint length);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr handle);

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
        {
            public long PerProcessUserTimeLimit;
            public long PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize;
            public UIntPtr MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass;
            public uint SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IO_COUNTERS
        {
            public ulong ReadOperationCount;
            public ulong WriteOperationCount;
            public ulong OtherOperationCount;
            public ulong ReadTransferCount;
            public ulong WriteTransferCount;
            public ulong OtherTransferCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
        {
            public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
            public IO_COUNTERS IoInfo;
            public UIntPtr ProcessMemoryLimit;
            public UIntPtr JobMemoryLimit;
            public UIntPtr PeakProcessMemoryUsed;
            public UIntPtr PeakJobMemoryUsed;
        }
    }
}
