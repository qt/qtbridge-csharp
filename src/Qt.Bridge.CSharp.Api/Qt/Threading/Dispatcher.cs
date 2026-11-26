// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR LGPL-3.0-only

using Qt.DotNet;

namespace Qt.Threading
{
    /// <summary>
    /// Runs code on the UI thread used by QML.
    /// </summary>
    /// <remarks>
    /// <para>
    /// QML reads models and properties on the UI thread. <c>Main</c> runs on a different thread.
    /// Use <see cref="UIThread"/> to update data from <c>Main</c>, background tasks or thread-pool
    /// timers. A call from <c>Main</c> before the Qt host has set up the UI thread waits for it:
    /// </para>
    /// <![CDATA[
    /// ```csharp
    /// var values = await Task.Run(ReadSensors);
    /// await Dispatcher.UIThread.InvokeAsync(() => model.Update(values));
    /// ```
    /// ]]>
    /// <para>
    /// Queued work runs in the order it was queued, also when work opens a nested event loop.
    /// Once the QML engine has quit, work queued before still runs. Later work is dropped:
    /// <c>Post</c> does nothing, <c>InvokeAsync</c> returns a canceled task, and <c>Invoke</c>
    /// from another thread throws <see cref="OperationCanceledException"/>. <c>Invoke</c> on
    /// the UI thread queues nothing and runs in any case.
    /// </para>
    /// </remarks>
    public sealed class Dispatcher
    {
        internal const string WrongThreadMessage
            = "The calling thread cannot access this object because a different thread owns it.";

        private Dispatcher()
        { }

        /// <summary> The dispatcher of the UI thread. </summary>
        public static Dispatcher UIThread { get; } = new();

        /// <summary>
        /// Returns <see langword="true"/> on the UI thread, and in a process without one, such as
        /// a test that no Qt host started.
        /// </summary>
        public bool CheckAccess() => !MainThreadDispatcher.IsAvailable || Adapter.IsMainThread;

        /// <summary>
        /// Throws <see cref="InvalidOperationException"/> if the process has a UI thread and the
        /// calling thread is not that thread.
        /// </summary>
        public void VerifyAccess()
        {
            if (!CheckAccess())
                throw new InvalidOperationException(WrongThreadMessage);
        }

        /// <summary>
        /// Queues <paramref name="action"/> for the UI thread and returns at once.
        /// </summary>
        /// <remarks>
        /// An exception of a queued action is written to the error output, as there is no caller
        /// left to receive it. Without a UI thread, the action runs immediately on the calling
        /// thread, and an exception is thrown to the caller.
        /// </remarks>
        public void Post(Action action) => MainThreadDispatcher.Post(action);

        /// <summary>
        /// Runs <paramref name="action"/> on the UI thread and waits for it.
        /// </summary>
        /// <remarks>
        /// On the UI thread the action runs at once, also after the QML engine has quit.
        /// Without a UI thread, it runs immediately on the calling thread.
        /// An exception of the action is rethrown to the caller. The call never returns if the
        /// UI thread waits for the calling thread at the same time, for example in
        /// <see cref="Task.Wait()"/>; use <see cref="InvokeAsync(Action)"/> then.
        /// </remarks>
        /// <exception cref="OperationCanceledException">
        /// The QML engine has quit, and the calling thread is not the UI thread.
        /// </exception>
        public void Invoke(Action action) => MainThreadDispatcher.Send(action);

        /// <summary>
        /// Runs <paramref name="func"/> on the UI thread, waits for it and returns its result.
        /// </summary>
        /// <remarks><inheritdoc cref="Invoke(Action)" path="/remarks"/></remarks>
        /// <exception cref="OperationCanceledException">
        /// The QML engine has quit, and the calling thread is not the UI thread.
        /// </exception>
        public TResult Invoke<TResult>(Func<TResult> func)
        {
            ArgumentNullException.ThrowIfNull(func);
            TResult result = default;
            MainThreadDispatcher.Send(() => result = func());
            return result;
        }

        /// <summary>
        /// Queues <paramref name="action"/> for the UI thread and returns a task that
        /// completes when it has run.
        /// </summary>
        /// <remarks>
        /// The action is queued even when called on the UI thread, so it runs after the code that
        /// is running now. Without a UI thread, it runs immediately on the calling thread. The
        /// task fails with the exception of the action, and is canceled if the QML engine has
        /// quit.
        /// </remarks>
        public Task InvokeAsync(Action action)
        {
            ArgumentNullException.ThrowIfNull(action);
            return InvokeAsync(() =>
            {
                action();
                return true;
            });
        }

        /// <summary>
        /// Queues <paramref name="func"/> for the UI thread and returns a task with its
        /// result.
        /// </summary>
        /// <remarks><inheritdoc cref="InvokeAsync(Action)" path="/remarks"/></remarks>
        public Task<TResult> InvokeAsync<TResult>(Func<TResult> func)
        {
            ArgumentNullException.ThrowIfNull(func);
            var completion = new TaskCompletionSource<TResult>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            var queued = MainThreadDispatcher.Post(() =>
            {
                try {
                    completion.SetResult(func());
                } catch (Exception exception) {
                    completion.SetException(exception);
                }
            });
            if (!queued)
                completion.SetCanceled();
            return completion.Task;
        }

        /// <summary>
        /// Starts <paramref name="func"/> on the UI thread and returns a task that completes
        /// with the task that it returns.
        /// </summary>
        /// <remarks><inheritdoc cref="InvokeAsync(Action)" path="/remarks"/></remarks>
        public Task InvokeAsync(Func<Task> func)
        {
            ArgumentNullException.ThrowIfNull(func);
            return InvokeAsync<Task>(func).Unwrap();
        }

        /// <summary>
        /// Starts <paramref name="func"/> on the UI thread and returns a task with the result
        /// of the task that it returns.
        /// </summary>
        /// <remarks><inheritdoc cref="InvokeAsync(Action)" path="/remarks"/></remarks>
        public Task<TResult> InvokeAsync<TResult>(Func<Task<TResult>> func)
        {
            ArgumentNullException.ThrowIfNull(func);
            return InvokeAsync<Task<TResult>>(func).Unwrap();
        }
    }
}
