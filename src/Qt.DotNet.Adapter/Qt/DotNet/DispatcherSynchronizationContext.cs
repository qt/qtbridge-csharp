// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR LGPL-3.0-only

namespace Qt.DotNet
{
    /// <summary>
    /// Posts async continuations to the Qt GUI thread. <see cref="Adapter.SetMainThread"/> installs
    /// this synchronization context.
    /// </summary>
    /// <remarks>
    /// After <see cref="MainThreadDispatcher.Stop"/> a continuation is dropped, as no thread
    /// is left to run it. Tasks that Dispatcher.InvokeAsync() returns for such work are canceled
    /// through <see cref="MainThreadDispatcher.Stopping"/>.
    /// </remarks>
    internal sealed class DispatcherSynchronizationContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback callback, object state) =>
            MainThreadDispatcher.Post(() => callback(state));

        public override void Send(SendOrPostCallback callback, object state) =>
            MainThreadDispatcher.Send(() => callback(state));

        public override SynchronizationContext CreateCopy() => this;
    }
}
