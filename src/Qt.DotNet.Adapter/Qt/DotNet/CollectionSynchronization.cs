// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR LGPL-3.0-only

using System.Runtime.CompilerServices;

namespace Qt.DotNet
{
    /// <summary>
    /// Locks that applications register for collections that other threads change. Applications
    /// use Qt.Bridge.Models.BindingOperations; <see cref="CollectionMirror"/> reads the lock.
    /// </summary>
    public static class CollectionSynchronization
    {
        // Keyed weakly, so that a registration does not keep a collection alive.
        private static readonly ConditionalWeakTable<object, object> Locks = [];

        public static void Enable(object collection, object lockObject)
        {
            ArgumentNullException.ThrowIfNull(collection);
            ArgumentNullException.ThrowIfNull(lockObject);
            Locks.AddOrUpdate(collection, lockObject);
        }

        public static void Disable(object collection)
        {
            ArgumentNullException.ThrowIfNull(collection);
            Locks.Remove(collection);
        }

        /// <summary> The registered lock, or null if there is none. </summary>
        public static object LockOf(object collection) =>
            Locks.TryGetValue(collection, out var lockObject) ? lockObject : null;
    }
}
