// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR GPL-3.0-only

using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Qt.DotNet;
using Qt.Quick;
using Qt.Threading;

[assembly: Qt.Generate(Packages = "Test Quick", Libraries = "Qt6::Test Qt6::Quick")]

namespace HostLifecycle
{
    internal class Program
    {
        public static bool KeepRunning { get; set; } = true;

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void QuitEngine();

        private static int waiterReady, exitObserved, quitterFinished, callbackFinished,
            shutdownOrdered;

        public static bool WaiterReady() => Volatile.Read(ref waiterReady) != 0;
        public static bool ExitObserved() => Volatile.Read(ref exitObserved) != 0;
        public static bool ShutdownOrdered() => Volatile.Read(ref shutdownOrdered) != 0;

        public static void PrepareExitWaiter(IntPtr quitEngine)
        {
            var quit = Marshal.GetDelegateForFunctionPointer<QuitEngine>(quitEngine);
            _ = Task.Run(() =>
            {
                Volatile.Write(ref waiterReady, 1);
                Qml.WaitForExit();
                var done = Volatile.Read(ref quitterFinished) != 0
                    && Volatile.Read(ref callbackFinished) != 0;
                Volatile.Write(ref shutdownOrdered, done ? 1 : 0);
                Volatile.Write(ref exitObserved, 1);
            });
            // The sleeps keep the drain open long enough to expose an early WaitForExit return.
            Dispatcher.UIThread.Post(() =>
            {
                // Quits again while the drain runs: Main must still wait for this callback.
                quit();
                Thread.Sleep(200);
                Volatile.Write(ref quitterFinished, 1);
            });
            Dispatcher.UIThread.Post(() =>
            {
                Thread.Sleep(200);
                Volatile.Write(ref callbackFinished, 1);
            });
        }

        // -1 until the probe ran, then 1 if the UI thread was known once the adapter was ready.
        private static int uiThreadState = -1;

        public static int UiThreadState() => Volatile.Read(ref uiThreadState);

        // -1 until the probe ran, then 1 if a thread that asked before the adapter was ready was
        // told that it is not the UI thread. Read through hostfxr entry points, as the test reads
        // them before the adapter exists.
        private static int earlyAccessAsking, earlyAccessState = -1;

        public static int EarlyAccessAsking(IntPtr arg, int size) =>
            Volatile.Read(ref earlyAccessAsking);

        public static int EarlyAccessState(IntPtr arg, int size) =>
            Volatile.Read(ref earlyAccessState);

        static int Main(string[] args)
        {
            new Thread(() =>
            {
                Volatile.Write(ref earlyAccessAsking, 1);
                Volatile.Write(ref earlyAccessState, Dispatcher.UIThread.CheckAccess() ? 0 : 1);
            }).Start();

            // Code that waits for the adapter, as Qml.Load() does, must find the UI thread set.
            new Thread(() =>
            {
                _ = Qt.DotNet.Adapter.Static;
                Volatile.Write(ref uiThreadState, MainThreadDispatcher.IsAvailable ? 1 : 0);
            }).Start();

            Console.WriteLine("HostLifecycle managed app ready");

            while (KeepRunning)
                Thread.Sleep(50);

            Console.WriteLine("HostLifecycle managed app stopping");
            return 0;
        }
    }
}
