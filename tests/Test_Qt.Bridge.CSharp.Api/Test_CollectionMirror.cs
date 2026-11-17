// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR GPL-3.0-only

using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Qt.DotNet;

namespace Test_Qt.Bridge.CSharp.Api
{
    using Change = CollectionMirror.Change;

    [TestClass]
    public class Test_CollectionMirror
    {
        private sealed record Applied(Change Change, int First, int Target, int Length);

        // Raises events that do not describe the change of the list.
        private sealed class Scripted : ObservableCollection<string>
        {
            public void AddUnpositioned(string item)
            {
                Items.Add(item);
                OnCollectionChanged(new(NotifyCollectionChangedAction.Add, item));
            }

            public void AddSilently(string item) => Items.Add(item);

            public void MoveSilently(int oldIndex, int newIndex)
            {
                var item = Items[oldIndex];
                Items.RemoveAt(oldIndex);
                Items.Insert(newIndex, item);
            }

            public void RaiseMove(int oldIndex, int newIndex)
            {
                OnCollectionChanged(new(NotifyCollectionChangedAction.Move, Items[newIndex],
                    newIndex, oldIndex));
            }

            // The event carries an item of another type, which the mirror cannot store.
            public void AddWithWrongItem(string item)
            {
                Items.Add(item);
                OnCollectionChanged(new(NotifyCollectionChangedAction.Add, 42, Items.Count - 1));
            }
        }

        // A collection that cannot be copied while it is broken.
        private sealed class Breakable : IReadOnlyCollection<string>, INotifyCollectionChanged
        {
            private readonly List<string> items = [];

            public bool Broken { get; set; }

            public event NotifyCollectionChangedEventHandler CollectionChanged;

            public int Count => items.Count;

            public void Add(string item)
            {
                items.Add(item);
                CollectionChanged?.Invoke(this,
                    new(NotifyCollectionChangedAction.Add, item, items.Count - 1));
            }

            public void RaiseReset() =>
                CollectionChanged?.Invoke(this, new(NotifyCollectionChangedAction.Reset));

            public IEnumerator<string> GetEnumerator() =>
                Broken ? throw new InvalidOperationException("broken") : items.GetEnumerator();

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }

        private static CollectionMirror<T> Bound<T>(object collection)
        {
            var mirror = (CollectionMirror<T>)CollectionMirror.Create(collection);
            mirror.Bind();
            return mirror;
        }

        private static CollectionMirror<T> Bound<T>(ObservableCollection<T> collection) =>
            Bound<T>((object)collection);

        private static List<T> Rows<T>(CollectionMirror<T> mirror) =>
            [.. Enumerable.Range(0, mirror.Count).Select(row => mirror[row])];

        // Applies the stored changes as the model does.
        private static List<Applied> Replay(CollectionMirror mirror)
        {
            var applied = new List<Applied>();
            while ((Change)mirror.Next() is var change && change != Change.None) {
                applied.Add(new(change, mirror.First, mirror.Target, mirror.Length));
                mirror.Commit();
            }
            return applied;
        }

        private static void OnOtherThread(ThreadStart action)
        {
            var thread = new Thread(action);
            thread.Start();
            thread.Join();
        }

        [TestMethod]
        public void Bind_CopiesTheCollection()
        {
            var collection = new ObservableCollection<string> { "a", "b" };
            using var mirror = Bound(collection);

            CollectionAssert.AreEqual(new[] { "a", "b" }, Rows(mirror));
            Assert.IsEmpty(Replay(mirror));
        }

        [TestMethod]
        public void ChangesBeforeBind_AreReportedButNotStored()
        {
            var collection = new ObservableCollection<string>();
            using var mirror = (CollectionMirror<string>)CollectionMirror.Create(collection);
            var raised = 0;
            mirror.Changed += (_, _) => ++raised;

            collection.Add("a");

            Assert.AreEqual(1, raised);
            Assert.IsFalse(mirror.IsBound);
            Assert.IsEmpty(Replay(mirror));
            mirror.Bind();
            CollectionAssert.AreEqual(new[] { "a" }, Rows(mirror));
        }

        [TestMethod]
        public void EachAction_IsStoredAsItsChange()
        {
            var collection = new ObservableCollection<string> { "a", "b", "c" };
            using var mirror = Bound(collection);

            collection.Insert(1, "x");
            collection.RemoveAt(0);
            collection[0] = "y";
            collection.Move(0, 2);

            var applied = Replay(mirror);
            CollectionAssert.AreEqual(new Applied[]
            {
                new(Change.Insert, 1, 0, 1),
                new(Change.Remove, 0, 0, 1),
                new(Change.Replace, 0, 0, 1),
                new(Change.Move, 0, 2, 1)
            }, applied);
            CollectionAssert.AreEqual(collection.ToList(), Rows(mirror));
        }

        [TestMethod]
        public void ConsecutiveChanges_MergeIntoOneDelta()
        {
            var collection = new ObservableCollection<string> { "a", "b", "c", "d" };
            using var mirror = Bound(collection);

            collection.Add("e");
            collection.Add("f");
            collection.Insert(4, "x");
            collection.RemoveAt(1);
            collection.RemoveAt(1);
            collection.RemoveAt(0);
            collection[0] = "y";
            collection[1] = "z";

            // Rows stay as they were until the changes are applied.
            CollectionAssert.AreEqual(new[] { "a", "b", "c", "d" }, Rows(mirror));
            var applied = Replay(mirror);
            CollectionAssert.AreEqual(new Applied[]
            {
                new(Change.Insert, 4, 0, 3),
                new(Change.Remove, 0, 0, 3),
                new(Change.Replace, 0, 0, 2)
            }, applied);
            CollectionAssert.AreEqual(collection.ToList(), Rows(mirror));
        }

        [TestMethod]
        public void Reset_ReplacesTheChangesBeforeIt_AndAbsorbsTheChangesAfter()
        {
            var collection = new ObservableCollection<string> { "old" };
            using var mirror = Bound(collection);

            collection.Add("a");
            collection.Clear();
            collection.Add("b");
            collection.Add("c");

            CollectionAssert.AreEqual(new[] { "old" }, Rows(mirror));
            var applied = Replay(mirror);
            CollectionAssert.AreEqual(new Applied[] { new(Change.Reset, 0, 0, 2) }, applied);
            CollectionAssert.AreEqual(new[] { "b", "c" }, Rows(mirror));
        }

        [TestMethod]
        public void ChangeWithoutPosition_IsStoredAsReset()
        {
            var collection = new Scripted { "a" };
            using var mirror = Bound(collection);

            collection.AddUnpositioned("b");

            var applied = Replay(mirror);
            CollectionAssert.AreEqual(new Applied[] { new(Change.Reset, 0, 0, 2) }, applied);
            CollectionAssert.AreEqual(new[] { "a", "b" }, Rows(mirror));
        }

        [TestMethod]
        public void MissedChange_IsRepairedByTheNextEvent()
        {
            var collection = new Scripted { "a" };
            using var mirror = Bound(collection);

            collection.AddSilently("b");
            collection.Add("c");

            var applied = Replay(mirror);
            CollectionAssert.AreEqual(new Applied[] { new(Change.Reset, 0, 0, 3) }, applied);
            CollectionAssert.AreEqual(new[] { "a", "b", "c" }, Rows(mirror));
        }

        // The reset that replaces an event the mirror cannot store is the new base: the next
        // change of another thread stays a delta.
        [TestMethod]
        public void ChangeAfterAnUnstorableEvent_StaysDelta()
        {
            var collection = new Scripted { "a" };
            using var mirror = Bound(collection);

            collection.AddWithWrongItem("b");
            CollectionAssert.AreEqual(new Applied[] { new(Change.Reset, 0, 0, 2) }, Replay(mirror));
            OnOtherThread(() => collection.Add("c"));

            CollectionAssert.AreEqual(new Applied[] { new(Change.Insert, 2, 0, 1) }, Replay(mirror));
            CollectionAssert.AreEqual(new[] { "a", "b", "c" }, Rows(mirror));
        }

        // The writer holds the registered lock from its change to its event, so Bind() copies
        // the rows only after the event.
        [TestMethod]
        public void Bind_WaitsForAWriterThatHoldsTheRegisteredLock()
        {
            var collection = new Scripted { "a", "b", "c" };
            var itemsLock = new object();
            Qt.Bridge.Models.BindingOperations.EnableCollectionSynchronization(collection,
                itemsLock);
            using var mirror = (CollectionMirror<string>)CollectionMirror.Create(collection);
            using var changed = new ManualResetEventSlim();
            var writer = new Thread(() => {
                lock (itemsLock) {
                    collection.MoveSilently(0, 1);
                    changed.Set();
                    Thread.Sleep(100);
                    collection.RaiseMove(0, 1);
                }
            });
            writer.Start();
            changed.Wait();

            mirror.Bind();
            writer.Join();

            Assert.IsEmpty(Replay(mirror));
            CollectionAssert.AreEqual(new[] { "b", "a", "c" }, Rows(mirror));
        }

        // Against the contract, a writer on another thread changes, Bind() copies, and only
        // then the writer raises the event.
        [TestMethod]
        public void ChangeMadeBeforeBind_AndRaisedAfter_IsStoredAsReset()
        {
            var collection = new Scripted { "a", "b", "c" };
            collection.MoveSilently(0, 1);
            using var mirror = Bound(collection);

            OnOtherThread(() => collection.RaiseMove(0, 1));

            var applied = Replay(mirror);
            CollectionAssert.AreEqual(new Applied[] { new(Change.Reset, 0, 0, 3) }, applied);
            CollectionAssert.AreEqual(new[] { "b", "a", "c" }, Rows(mirror));
        }

        [TestMethod]
        public void ChangeMadeAfterBind_OnOtherThread_StaysDelta()
        {
            var collection = new ObservableCollection<string> { "a", "b", "c" };
            using var mirror = Bound(collection);

            OnOtherThread(() => collection.Move(0, 1));

            var applied = Replay(mirror);
            CollectionAssert.AreEqual(new Applied[] { new(Change.Move, 0, 1, 1) }, applied);
            CollectionAssert.AreEqual(new[] { "b", "a", "c" }, Rows(mirror));
        }

        [TestMethod]
        public void ChangesFromAnotherThread_AreRaisedThereAndAppliedLater()
        {
            var collection = new ObservableCollection<string>();
            using var mirror = Bound(collection);
            var caller = Environment.CurrentManagedThreadId;
            var raisedOn = new List<int>();
            mirror.Changed += (_, _) => raisedOn.Add(Environment.CurrentManagedThreadId);

            OnOtherThread(() => {
                collection.Add("a");
                collection.Add("b");
                collection.RemoveAt(0);
            });

            Assert.HasCount(3, raisedOn);
            Assert.IsTrue(raisedOn.All(thread => thread != caller));
            Assert.AreEqual(0, mirror.Count);
            var applied = Replay(mirror);
            CollectionAssert.AreEqual(new Applied[]
            {
                new(Change.Insert, 0, 0, 2),
                new(Change.Remove, 0, 0, 1)
            }, applied);
            CollectionAssert.AreEqual(new[] { "b" }, Rows(mirror));
        }

        // The model takes changes slower than the writer makes them. The writer waits instead of
        // the changes being dropped into a reset.
        [TestMethod]
        public void WriterOnOtherThread_WaitsWhileTheModelIsBehind()
        {
            var collection = new ObservableCollection<int>();
            using var mirror = Bound(collection);
            var writer = new Thread(() => {
                // A replace after an insert does not merge, so each change waits on its own.
                for (var i = 0; i < CollectionMirror.Capacity; ++i) {
                    collection.Add(i);
                    collection[^1] = -i;
                }
            });
            writer.Start();

            Assert.IsTrue(SpinWait.SpinUntil(() =>
                mirror.PendingCount == CollectionMirror.Capacity, 10000));
            Thread.Sleep(50);
            Assert.IsTrue(writer.IsAlive);
            Assert.AreEqual(CollectionMirror.Capacity, mirror.PendingCount);

            var applied = new List<Applied>();
            while (writer.IsAlive || mirror.PendingCount > 0)
                applied.AddRange(Replay(mirror));
            writer.Join();

            Assert.IsTrue(applied.All(change => change.Change != Change.Reset));
            CollectionAssert.AreEqual(collection.ToList(), Rows(mirror));
        }

        // Once the QML engine has quit, nothing applies the stored changes. A writer that waits
        // for the model must return without an exception, and later changes are not stored.
        [TestMethod]
        public void DispatcherStop_ReleasesAWaitingWriter_AndDisablesTheMirror()
        {
            MainThreadDispatcher.Reset();
            try {
                var collection = new ObservableCollection<int>();
                using var mirror = Bound(collection);
                var raised = 0;
                mirror.Changed += (_, _) => Interlocked.Increment(ref raised);
                Exception failure = null;
                var writer = new Thread(() => {
                    try {
                        for (var i = 0; i < CollectionMirror.Capacity; ++i) {
                            collection.Add(i);
                            collection[^1] = -i;
                        }
                    } catch (Exception e) {
                        failure = e;
                    }
                });
                writer.Start();
                Assert.IsTrue(SpinWait.SpinUntil(() =>
                    mirror.PendingCount == CollectionMirror.Capacity, 10000));

                MainThreadDispatcher.Stop();

                Assert.IsTrue(writer.Join(5000));
                Assert.IsNull(failure);
                Assert.IsFalse(mirror.IsBound);
                Assert.AreEqual(0, mirror.PendingCount);
                var raisedBefore = Volatile.Read(ref raised);
                collection.Add(-1);
                Assert.AreEqual(0, mirror.PendingCount);
                Assert.AreEqual(raisedBefore, Volatile.Read(ref raised));
            } finally {
                MainThreadDispatcher.Reset();
            }
        }

        [TestMethod]
        public void Bind_AfterDispatcherStop_LeavesTheMirrorDisabled()
        {
            MainThreadDispatcher.Reset();
            try {
                MainThreadDispatcher.Stop();
                var collection = new ObservableCollection<string>(["a"]);
                using var mirror = Bound(collection);

                collection.Add("b");

                Assert.IsFalse(mirror.IsBound);
                Assert.AreEqual(0, mirror.PendingCount);
            } finally {
                MainThreadDispatcher.Reset();
            }
        }

        [TestMethod]
        public void DispatcherStop_AfterDispose_LeavesTheMirrorAlone()
        {
            MainThreadDispatcher.Reset();
            try {
                var collection = new ObservableCollection<string>();
                var mirror = Bound(collection);
                mirror.Dispose();

                MainThreadDispatcher.Stop();
                mirror.Dispose();

                Assert.IsFalse(mirror.IsBound);
            } finally {
                MainThreadDispatcher.Reset();
            }
        }

        // The writer must not see an exception of the mirror. The next event repairs the copy.
        [TestMethod]
        public void FailedCopy_DoesNotReachTheWriter()
        {
            var collection = new Breakable { "a" };
            using var mirror = Bound<string>(collection);

            collection.Broken = true;
            collection.RaiseReset();
            collection.Broken = false;
            collection.Add("b");

            var applied = Replay(mirror);
            CollectionAssert.AreEqual(new Applied[] { new(Change.Reset, 0, 0, 2) }, applied);
            CollectionAssert.AreEqual(new[] { "a", "b" }, Rows(mirror));
        }

        [TestMethod]
        public void Invalidate_DropsTheChanges_AndTheNextEventReplacesTheCopy()
        {
            var collection = new ObservableCollection<string> { "a" };
            using var mirror = Bound(collection);

            collection.Add("b");
            mirror.Invalidate();
            collection.Add("c");

            var applied = Replay(mirror);
            CollectionAssert.AreEqual(new Applied[] { new(Change.Reset, 0, 0, 3) }, applied);
            CollectionAssert.AreEqual(new[] { "a", "b", "c" }, Rows(mirror));
        }

        [TestMethod]
        public void Dispose_StopsFollowingTheCollection()
        {
            var collection = new ObservableCollection<string>();
            var mirror = Bound(collection);
            var raised = 0;
            mirror.Changed += (_, _) => ++raised;

            mirror.Dispose();
            collection.Add("a");

            Assert.AreEqual(0, raised);
            Assert.IsEmpty(Replay(mirror));
        }

        [TestMethod]
        public void Create_UsesObjectRows_ForCollectionsWithoutGenericListInterface()
        {
            using var mirror = CollectionMirror.Create(new UntypedList());

            Assert.IsInstanceOfType<CollectionMirror<object>>(mirror);
        }

        private sealed class UntypedList : ArrayList, INotifyCollectionChanged
        {
#pragma warning disable CS0067 // never raised
            public event NotifyCollectionChangedEventHandler CollectionChanged;
#pragma warning restore CS0067
        }
    }
}
