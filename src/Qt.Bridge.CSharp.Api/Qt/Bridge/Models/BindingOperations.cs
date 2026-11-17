// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR LGPL-3.0-only

using System.Collections;
using Qt.DotNet;

namespace Qt.Bridge.Models
{
    /// <summary>
    /// Coordinates access to observable collections that QML views show and other threads change.
    /// </summary>
    public static class BindingOperations
    {
        /// <summary>
        /// Registers the lock that guards the changes of <paramref name="collection"/>.
        /// </summary>
        /// <param name="collection">An observable collection that QML shows.</param>
        /// <param name="lockObject">
        /// The object that a thread locks while it changes the collection.
        /// </param>
        /// <remarks>
        /// <para>
        /// When QML starts to show the collection, the bridge copies it while it holds
        /// <paramref name="lockObject"/>. A thread that holds the same lock while it changes the
        /// collection can therefore run at any time. Call this method before QML shows the
        /// collection.
        /// </para>
        /// <para>
        /// The copy needs the lock neither for changes on the Qt GUI thread nor for changes of a
        /// thread that starts only after QML shows the collection. Several threads that change
        /// the collection still have to exclude each other; if the Qt GUI thread is one of them,
        /// it takes the same lock.
        /// </para>
        /// <![CDATA[
        /// ```csharp
        /// private readonly object itemsLock = new();
        /// public ObservableCollection<string> Items { get; } = [];
        ///
        /// public Feed()
        /// {
        ///     BindingOperations.EnableCollectionSynchronization(Items, itemsLock);
        ///     Task.Run(() =>
        ///     {
        ///         foreach (var line in ReadLines()) {
        ///             lock (itemsLock)
        ///                 Items.Add(line);
        ///         }
        ///     });
        /// }
        /// ```
        /// ]]>
        /// </remarks>
        public static void EnableCollectionSynchronization(IEnumerable collection,
            object lockObject) => CollectionSynchronization.Enable(collection, lockObject);

        /// <summary>
        /// Removes the lock registered for <paramref name="collection"/>.
        /// </summary>
        public static void DisableCollectionSynchronization(IEnumerable collection) =>
            CollectionSynchronization.Disable(collection);
    }
}
