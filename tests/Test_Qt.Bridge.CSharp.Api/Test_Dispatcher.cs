// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR GPL-3.0-only

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Qt.DotNet;
using Qt.Threading;

namespace Test_Qt.Bridge.CSharp.Api
{
    [TestClass]
    public class Test_Dispatcher
    {
        // Simulate the Qt GUI thread and its event loop.
        private sealed class GuiThread : IDisposable
        {
            private readonly BlockingCollection<Action> events = [];
            private readonly Thread thread;

            public GuiThread()
            {
                MainThreadDispatcher.Reset();
                MainThreadDispatcher.SchedulePendingCallbacks
                    = () => events.Add(MainThreadDispatcher.ProcessPendingCallbacks);
                thread = new Thread(() =>
                {
                    SynchronizationContext.SetSynchronizationContext(
                        new DispatcherSynchronizationContext());
                    foreach (var next in events.GetConsumingEnumerable())
                        next();
                });
                Adapter.MainThread = thread;
                thread.Start();
            }

            // Runs an action on this thread and waits for it.
            public void Run(Action action)
            {
                using var done = new ManualResetEventSlim();
                events.Add(() =>
                {
                    action();
                    done.Set();
                });
                Assert.IsTrue(done.Wait(5000));
            }

            // A nested event loop: runs the events waiting now. Call it on this thread.
            public void ProcessEvents()
            {
                while (events.TryTake(out var next))
                    next();
            }

            // Waits until the events waiting now have run.
            public void Flush() => Run(() => { });

            public T Invoke<T>(Func<T> func)
            {
                T result = default;
                Run(() => result = func());
                return result;
            }

            public void Dispose()
            {
                events.CompleteAdding();
                thread.Join();
                Adapter.MainThread = null;
                MainThreadDispatcher.Reset();
            }
        }

        // A runs a nested event loop, which must run B, queued before C, first.
        [TestMethod]
        public void NestedEventLoop_RunsQueuedWorkInOrder()
        {
            using var gui = new GuiThread();
            var ui = Dispatcher.UIThread;
            var entries = new List<string>();

            ui.Post(() =>
            {
                entries.Add("A-start");
                ui.Post(() => entries.Add("C"));
                gui.ProcessEvents();
                entries.Add("A-end");
            });
            ui.Post(() => entries.Add("B"));

            // The nested loop also runs a flush of the test, so wait for the entries instead.
            Assert.IsTrue(SpinWait.SpinUntil(() => gui.Invoke(() => entries.Count) == 4, 5000));
            Assert.AreEqual("A-start,B,C,A-end", gui.Invoke(() => string.Join(",", entries)));
        }

        // A runs a nested event loop, which must run B, queued before A started, although
        // nothing is posted while A runs.
        [TestMethod]
        public void NestedEventLoop_RunsWorkQueuedBeforeIt()
        {
            using var gui = new GuiThread();
            var ui = Dispatcher.UIThread;
            var entries = new List<string>();

            // Queued on the GUI thread, so that no pass of the queue starts in between.
            gui.Run(() =>
            {
                ui.Post(() =>
                {
                    entries.Add("A-start");
                    gui.ProcessEvents();
                    entries.Add("A-end");
                });
                ui.Post(() => entries.Add("B"));
            });

            Assert.IsTrue(SpinWait.SpinUntil(() => gui.Invoke(() => entries.Count) == 3, 5000));
            Assert.AreEqual("A-start,B,A-end", gui.Invoke(() => string.Join(",", entries)));
        }

        // A shuts the dispatcher down. The work queued before still runs, in order.
        [TestMethod]
        public void Stop_RunsQueuedWorkInOrder_AndDropsLaterWork()
        {
            using var gui = new GuiThread();
            var ui = Dispatcher.UIThread;
            var entries = new List<string>();

            ui.Post(() =>
            {
                entries.Add("A");
                ui.Post(() => entries.Add("C"));
                MainThreadDispatcher.Stop();
                ui.Post(() => entries.Add("dropped"));
            });
            ui.Post(() => entries.Add("B"));
            gui.Flush();

            Assert.AreEqual("A,B,C", string.Join(",", entries));
        }

        [TestMethod]
        public void AfterStop_InvokeAsyncIsCanceled_AndInvokeThrowsOffTheGuiThread()
        {
            using var gui = new GuiThread();
            var ui = Dispatcher.UIThread;
            gui.Run(MainThreadDispatcher.Stop);

            Assert.IsTrue(ui.InvokeAsync(() => { }).IsCanceled);
            Assert.ThrowsExactly<OperationCanceledException>(() => ui.Invoke(() => { }));
        }

        // Invoke on the GUI thread queues nothing, so it runs after Stop() as before.
        [TestMethod]
        public void AfterStop_InvokeOnTheGuiThreadStillRuns()
        {
            using var gui = new GuiThread();
            var ui = Dispatcher.UIThread;
            var ran = false;

            gui.Run(() =>
            {
                MainThreadDispatcher.Stop();
                ui.Invoke(() => ran = true);
            });

            Assert.IsTrue(ran);
        }

        [TestMethod]
        public async Task AsyncWork_ContinuesOnTheGuiThread()
        {
            using var gui = new GuiThread();
            var ui = Dispatcher.UIThread;

            var onGui = await ui.InvokeAsync(async () =>
            {
                await Task.Delay(10);
                return ui.CheckAccess();
            });

            Assert.IsTrue(onGui);
        }

        // The work awaits when the dispatcher stops; its continuation has no thread to run on.
        [TestMethod]
        public void AfterStop_StartedAsyncWorkIsCanceled()
        {
            using var gui = new GuiThread();
            var ui = Dispatcher.UIThread;
            var resume = new TaskCompletionSource();
            var resumed = false;

            var work = ui.InvokeAsync(async () =>
            {
                await resume.Task;
                resumed = true;
            });
            gui.Flush();
            gui.Run(MainThreadDispatcher.Stop);
            resume.SetResult();

            Assert.IsTrue(SpinWait.SpinUntil(() => work.IsCompleted, 5000));
            Assert.IsTrue(work.IsCanceled);
            Assert.IsFalse(resumed);
        }

        // A continuation queued before Stop() runs in it, and its work completes. One that
        // would be queued while Stop() runs is dropped, like any later work.
        [TestMethod]
        public void Stop_CompletesAsyncWorkWhoseContinuationIsQueued()
        {
            using var gui = new GuiThread();
            var ui = Dispatcher.UIThread;
            var resume = new TaskCompletionSource();

            var work = ui.InvokeAsync(async () => await resume.Task);
            gui.Flush();
            gui.Run(() =>
            {
                resume.SetResult();
                MainThreadDispatcher.Stop();
            });

            Assert.IsTrue(SpinWait.SpinUntil(() => work.IsCompleted, 5000));
            Assert.IsTrue(work.IsCompletedSuccessfully);
        }

        [TestMethod]
        public void Invoke_ReturnsTheResult_AndRethrowsTheException()
        {
            using var gui = new GuiThread();
            var ui = Dispatcher.UIThread;

            Assert.IsTrue(ui.Invoke(ui.CheckAccess));
            Assert.IsFalse(ui.CheckAccess());
            Assert.ThrowsExactly<FormatException>(() => ui.Invoke(() => throw new FormatException()));
            Assert.ThrowsExactly<InvalidOperationException>(ui.VerifyAccess);
        }
    }
}
