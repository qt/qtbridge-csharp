// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR LGPL-3.0-only

using System.Runtime.ExceptionServices;

namespace Qt.DotNet
{
    /// <summary>
    /// Runs callbacks on the Qt GUI thread, in the order they were posted.
    /// </summary>
    /// <remarks>
    /// The GUI thread is the one that called <see cref="Adapter.SetMainThread"/>. In a process
    /// without one, such as a test that no Qt host started, callbacks run on the calling thread.
    /// Once the QML engine has quit, <see cref="Stop"/> runs the callbacks still queued; later
    /// callbacks are refused. <see cref="Send"/> on the GUI thread is a direct call and runs in
    /// any case.
    /// </remarks>
    public static class MainThreadDispatcher
    {
        private static readonly object Sync = new();
        // A callback stays here until it runs, so that a nested event loop that a callback opens
        // runs the callbacks queued after it, in order.
        private static readonly Queue<Action> Queue = new();
        private static bool _callbackProcessingScheduled;
        private static bool _stopped;
        private static CancellationTokenSource _stopping = new();

        private static void PostCallbackProcessing() => Adapter.QQmlEngine().PostDispatch();

        // Queues a call of ProcessPendingCallbacks() in the Qt event loop.
        // Tests replace it with their own loop.
        internal static Action SchedulePendingCallbacks { get; set; } = PostCallbackProcessing;

        // Back to the state before the first callback, for tests.
        internal static void Reset()
        {
            lock (Sync) {
                Queue.Clear();
                _callbackProcessingScheduled = false;
                _stopped = false;
                _stopping = new CancellationTokenSource();
            }
            SchedulePendingCallbacks = PostCallbackProcessing;
        }

        /// <summary>
        /// Canceled by <see cref="Stop"/> once the callbacks still queued have run. Async work
        /// that would continue on the GUI thread cannot complete after that.
        /// </summary>
        public static CancellationToken Stopping
        {
            get
            {
                lock (Sync)
                    return _stopping.Token;
            }
        }

        /// <summary> False if no thread has been set as the GUI thread. </summary>
        /// <remarks>
        /// In an application that the Qt host started, Main runs before the host sets the GUI
        /// thread; this waits for the host, as Qml.Load() does.
        /// </remarks>
        public static bool IsAvailable
        {
            get
            {
                if (Adapter.MainThread == null && StartedByHost)
                    _ = Adapter.Static;
                return Adapter.MainThread != null;
            }
        }

        // Set by QDotNetHost::loadApp() before Main runs.
        private static bool StartedByHost => AppContext.GetData("QT_DOTNET_RESOLVE_FN") != null;

        /// <summary>
        /// Queues <paramref name="callback"/> for the GUI thread and returns at once.
        /// </summary>
        /// <returns> False if the dispatcher has stopped; the callback then never runs. </returns>
        public static bool Post(Action callback)
        {
            ArgumentNullException.ThrowIfNull(callback);
            if (!IsAvailable) {
                callback();
                return true;
            }
            bool scheduleCallbacks;
            lock (Sync) {
                if (_stopped)
                    return false;
                Queue.Enqueue(callback);
                scheduleCallbacks = !_callbackProcessingScheduled;
                _callbackProcessingScheduled = true;
            }
            if (scheduleCallbacks)
                SchedulePendingCallbacks();
            return true;
        }

        /// <summary>
        /// Runs <paramref name="callback"/> on the GUI thread and waits for it. An exception of
        /// the callback is rethrown on the calling thread.
        /// </summary>
        /// <exception cref="OperationCanceledException">
        /// The dispatcher has stopped before the callback was queued.
        /// </exception>
        /// <remarks>
        /// On the GUI thread the callback runs at once, also after <see cref="Stop"/>, as nothing
        /// is queued. Blocks forever if the GUI thread in turn waits for the calling thread.
        /// </remarks>
        public static void Send(Action callback)
        {
            ArgumentNullException.ThrowIfNull(callback);
            if (!IsAvailable || Adapter.IsMainThread) {
                callback();
                return;
            }
            ExceptionDispatchInfo failure = null;
            using var done = new ManualResetEventSlim();
            var posted = Post(() =>
            {
                try {
                    callback();
                } catch (Exception exception) {
                    failure = ExceptionDispatchInfo.Capture(exception);
                } finally {
                    done.Set();
                }
            });
            if (!posted)
                throw new OperationCanceledException(
                    "The QML engine has quit; the UI thread runs no more work.");
            done.Wait();
            failure?.Throw();
        }

        /// <summary>
        /// Runs the callbacks queued so far. Called by native code from the Qt event loop.
        /// </summary>
        /// <remarks>
        /// Callbacks posted while this runs wait for the next call, which their post requests,
        /// so that the event loop can process other events in between.
        /// </remarks>
        public static void ProcessPendingCallbacks()
        {
            int count;
            lock (Sync) {
                _callbackProcessingScheduled = false;
                count = Queue.Count;
            }
            for (var i = 0; i < count && TryTakeForPass(out var callback); ++i)
                Run(callback);
        }

        // Takes the next callback. If more are waiting, it requests another pass first, so that
        // a nested event loop that the callback opens runs them.
        private static bool TryTakeForPass(out Action callback)
        {
            bool requestPass;
            lock (Sync) {
                if (!Queue.TryDequeue(out callback))
                    return false;
                requestPass = Queue.Count > 0 && !_callbackProcessingScheduled;
                _callbackProcessingScheduled |= requestPass;
            }
            if (requestPass)
                SchedulePendingCallbacks();
            return true;
        }

        /// <summary>
        /// Runs the callbacks still queued and refuses later ones. Called by native code on the
        /// GUI thread when the QML engine quits.
        /// </summary>
        public static void Stop()
        {
            CancellationTokenSource source;
            lock (Sync) {
                _stopped = true;
                source = _stopping;
            }
            while (TryTake(out var callback))
                Run(callback);
            source.Cancel();
        }

        private static bool TryTake(out Action callback)
        {
            lock (Sync)
                return Queue.TryDequeue(out callback);
        }

        private static void Run(Action callback)
        {
            try {
                callback();
            } catch (Exception exception) {
                // The caller is native code, which cannot handle the exception.
                Console.Error.WriteLine(exception);
            }
        }
    }
}
