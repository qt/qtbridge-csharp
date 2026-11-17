// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR LGPL-3.0-only

using System.Collections;
using System.Collections.Specialized;
using System.Reflection;

namespace Qt.DotNet
{
    /// <summary>
    /// Copy of an observable collection for the list model that shows it.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The collection is read only in <see cref="Bind"/> and while it raises a change event, that
    /// is on the thread that changes it. Each event is stored as a change that carries its items.
    /// The model applies the stored changes in order, on its own thread, with <see cref="Next"/>
    /// and <see cref="Commit"/>. The model reads rows only from the copy, so a change that is
    /// applied late still refers to the rows the model reports.
    /// </para>
    /// <para>
    /// Contract for the writers of the collection:
    /// </para>
    /// <list type="bullet">
    /// <item>One thread changes the collection at a time, as for any collection.</item>
    /// <item>
    /// A writer raises the event of a change before it makes the next change, as
    /// <c>ObservableCollection&lt;T&gt;</c> does.
    /// </item>
    /// <item>
    /// While <see cref="Bind"/> runs, no other thread changes the collection. A writer on
    /// another thread either starts after the model is bound, or holds the lock registered with
    /// <see cref="CollectionSynchronization"/> while it changes the collection and raises the
    /// event. <see cref="Bind"/> holds the same lock.
    /// </item>
    /// </list>
    /// <para>
    /// If the first change of another thread was already in the copy, the contract was broken.
    /// The change is then replaced by a reset, and a warning is written.
    /// </para>
    /// </remarks>
    public abstract class CollectionMirror : IDisposable
    {
        /// <summary> Kind of a stored change; the values are shared with native code. </summary>
        public enum Change
        {
            None = 0,
            Insert = 1,
            Remove = 2,
            Replace = 3,
            Move = 4,
            Reset = 5
        }

        // Changes waiting before ThrottleWriter() holds back a writer on another thread.
        internal const int Capacity = 4096;

        private protected sealed class Op
        {
            public Change Change;
            public int First;
            public int Target;
            public int Length;
            public IList Items;
        }

        private readonly object sync = new();
        private readonly Queue<Op> pending = new();
        private readonly object source;
        // The lock registered for the collection when Bind() ran, or null.
        private object lockObject;
        private readonly INotifyCollectionChanged notifier;
        private readonly EventInfo namedEvent;
        private readonly Delegate namedHandler;
        // The change that the last enqueue stored; merged with while it waits, see Enqueue().
        private Op tail;
        private Op current;
        private bool bound;
        private bool disposed;
        // Disposes this mirror when the dispatcher stops; see DisposeWhenDispatcherStops().
        private CancellationTokenRegistration stopping;
        // Set when an event could not be stored. The next event then replaces the copy.
        private bool faulted;
        private bool warned;
        // Row count after all waiting changes, to check each new change against.
        private int expected;
        // The rows copied by Bind(), kept until the first change event; see Verify().
        private IList bindRows;
        // The thread of the model; Bind() runs on it.
        private int modelThread;

        /// <summary>
        /// Raised after each change event of the collection, on the thread that changed it.
        /// </summary>
        public event EventHandler Changed;

        /// <summary>
        /// Creates the mirror for <paramref name="collection"/>. The item type is that of the
        /// first generic list interface of the collection, else <see cref="object"/>.
        /// </summary>
        public static CollectionMirror Create(object collection)
        {
            ArgumentNullException.ThrowIfNull(collection);
            var mirrorType = typeof(CollectionMirror<>).MakeGenericType(ItemType(collection));
            return (CollectionMirror)Activator.CreateInstance(mirrorType,
                BindingFlags.Instance | BindingFlags.NonPublic, null, [collection], null);
        }

        private static Type ItemType(object collection)
        {
            foreach (var type in collection.GetType().GetInterfaces()) {
                if (!type.IsGenericType)
                    continue;
                var definition = type.GetGenericTypeDefinition();
                if (definition == typeof(IList<>) || definition == typeof(ICollection<>)
                    || definition == typeof(IEnumerable<>)
                    || definition == typeof(IReadOnlyList<>)) {
                    return type.GetGenericArguments()[0];
                }
            }
            return typeof(object);
        }

        private protected CollectionMirror(object collection)
        {
            source = collection;
            notifier = collection as INotifyCollectionChanged;
            if (notifier != null) {
                notifier.CollectionChanged += OnCollectionChanged;
                return;
            }
            // A collection can be treated as observable by its type name alone.
            namedEvent = collection.GetType().GetEvent("CollectionChanged");
            if (namedEvent?.EventHandlerType == null)
                return;
            var handler = typeof(CollectionMirror).GetMethod(nameof(OnNamedEvent),
                BindingFlags.Instance | BindingFlags.NonPublic);
            namedHandler = Delegate.CreateDelegate(namedEvent.EventHandlerType, this, handler);
            namedEvent.AddEventHandler(collection, namedHandler);
        }

        /// <summary> True once <see cref="Bind"/> has copied the collection. </summary>
        public bool IsBound
        {
            get
            {
                lock (sync)
                    return bound;
            }
        }

        /// <summary> Number of changes stored and not yet taken by <see cref="Next"/>. </summary>
        public int PendingCount
        {
            get
            {
                lock (sync)
                    return pending.Count;
            }
        }

        /// <summary>
        /// Copies the collection and starts storing its changes. Call on the model's thread.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// Another thread changed the collection during the copy, against the contract above.
        /// </exception>
        public void Bind()
        {
            // Lock order: the lock of the collection first, as a writer that holds it while it
            // raises the event takes the lock of the mirror second.
            var registered = CollectionSynchronization.LockOf(source);
            bool boundNow;
            if (registered == null) {
                boundNow = BindUnderLock(null);
            } else {
                lock (registered)
                    boundNow = BindUnderLock(registered);
            }
            if (boundNow)
                DisposeWhenDispatcherStops();
        }

        // Once the QML engine has quit, no event loop applies the stored changes, and a
        // throttled writer would wait forever. The mirror then stops for good. Registered
        // outside the locks: the callback runs at once if the dispatcher has already stopped.
        private void DisposeWhenDispatcherStops()
        {
            var registration = MainThreadDispatcher.Stopping.Register(() =>
            {
                try {
                    Dispose();
                } catch (Exception e) {
                    // Removing the handler runs code of the collection; Stop() must not fail.
                    Warn(e.ToString());
                }
            });
            lock (sync) {
                if (!disposed) {
                    stopping = registration;
                    return;
                }
            }
            registration.Dispose();
        }

        private bool BindUnderLock(object registered)
        {
            lock (sync) {
                if (bound || disposed)
                    return false;
                IList rows;
                try {
                    rows = Snapshot();
                } catch (InvalidOperationException e) {
                    throw new InvalidOperationException("Another thread changed the collection "
                        + "while QML bound it. " + LockHint, e);
                }
                Assign(rows);
                bindRows = Convert(rows);
                modelThread = Environment.CurrentManagedThreadId;
                lockObject = registered;
                expected = Count;
                pending.Clear();
                tail = null;
                current = null;
                bound = true;
            }
            return true;
        }

        /// <summary> Number of rows in the copy. </summary>
        public abstract int Count { get; }

        /// <summary>
        /// Takes the next stored change. Returns <see cref="Change.None"/> if none is waiting.
        /// </summary>
        public int Next()
        {
            lock (sync) {
                current = pending.Count > 0 ? pending.Dequeue() : null;
                if (pending.Count == Capacity - 1)
                    Monitor.PulseAll(sync);
                return (int)(current?.Change ?? Change.None);
            }
        }

        /// <summary> First row of the change taken by <see cref="Next"/>. </summary>
        public int First => current?.First ?? -1;

        /// <summary> For a move, the first row of the block after the move. </summary>
        public int Target => current?.Target ?? -1;

        /// <summary> Number of rows the change inserts, removes, replaces or moves. </summary>
        public int Length => current?.Length ?? 0;

        /// <summary> Applies the change taken by <see cref="Next"/> to the copy. </summary>
        public void Commit()
        {
            if (current is not { } op)
                return;
            current = null;
            switch (op.Change) {
            case Change.Insert:
                Insert(op.First, op.Items);
                break;
            case Change.Remove:
                Remove(op.First, op.Length);
                break;
            case Change.Replace:
                Replace(op.First, op.Items);
                break;
            case Change.Move:
                Move(op.First, op.Target, op.Length);
                break;
            case Change.Reset:
                Assign(op.Items);
                break;
            }
        }

        /// <summary>
        /// Drops the stored changes and replaces the copy on the next change event. The model
        /// calls this after it failed to apply a change.
        /// </summary>
        public void Invalidate()
        {
            lock (sync) {
                pending.Clear();
                tail = null;
                faulted = true;
                Monitor.PulseAll(sync);
            }
        }

        public void Dispose()
        {
            CancellationTokenRegistration registration;
            lock (sync) {
                if (disposed)
                    return;
                disposed = true;
                bound = false;
                pending.Clear();
                tail = null;
                registration = stopping;
                stopping = default;
                Monitor.PulseAll(sync);
            }
            // Not under sync: this waits for a Dispose() that the dispatcher runs at this moment.
            registration.Dispose();
            if (notifier != null)
                notifier.CollectionChanged -= OnCollectionChanged;
            else if (namedHandler != null)
                namedEvent.RemoveEventHandler(source, namedHandler);
            GC.SuppressFinalize(this);
        }

        private protected abstract IList Convert(IEnumerable items);
        private protected abstract void Assign(IList items);
        private protected abstract void Insert(int first, IList items);
        private protected abstract void Remove(int first, int length);
        private protected abstract void Replace(int first, IList items);
        private protected abstract void Move(int first, int target, int length);
        private protected abstract int SourceCount(object source);

        private void OnNamedEvent(object sender, EventArgs args) =>
            OnCollectionChanged(sender, args as NotifyCollectionChangedEventArgs);

        // Runs in the writer's call that changed the collection, so nothing may throw from here.
        private void OnCollectionChanged(object sender, NotifyCollectionChangedEventArgs args)
        {
            lock (sync) {
                if (disposed)
                    return;
                if (bound)
                    TryStore(args);
            }
            try {
                Changed?.Invoke(this, EventArgs.Empty);
            } catch (Exception e) {
                Warn(e.ToString());
            }
            ThrottleWriter();
        }

        private void TryStore(NotifyCollectionChangedEventArgs args)
        {
            try {
                Store(args);
                return;
            } catch (Exception e) {
                Warn(e.ToString());
            }
            try {
                EnqueueReset();
                faulted = false;
            } catch (Exception e) {
                faulted = true;
                Warn(e.ToString());
            }
            bindRows = null;
        }

        private void Store(NotifyCollectionChangedEventArgs args)
        {
            if (faulted) {
                EnqueueReset();
                faulted = false;
                bindRows = null;
                return;
            }
            var known = TryCapture(args, out var op);
            // The copy must follow the collection even if an event does not describe the
            // change, or if events were missed.
            var count = SourceCount(source);
            if (!known || (count >= 0 && count != expected) || !Verify(op))
                EnqueueReset();
            else if (op != null)
                Enqueue(op);
            bindRows = null;
        }

        // Throttles a writer on another thread while the model is behind. A writer on the thread
        // of the model is not throttled, as only its own return lets the model catch up; nor is
        // a writer that holds the lock of the collection, as Bind() of another model of the same
        // collection may wait for that lock on the thread of the model.
        private void ThrottleWriter()
        {
            if (Environment.CurrentManagedThreadId == modelThread)
                return;

            if (lockObject != null && Monitor.IsEntered(lockObject))
                return;

            lock (sync) {
                while (!disposed && bound && pending.Count >= Capacity)
                    Monitor.Wait(sync);
            }
        }

        private void Enqueue(Op op)
        {
            // A change that is still waiting can absorb the next one; the model then applies
            // one change that leads to the same rows.
            if (pending.Count > 0 && Merge(tail, op))
                return;
            pending.Enqueue(op);
            tail = op;
        }

        private void EnqueueReset()
        {
            var items = Snapshot();
            pending.Clear();
            expected = items.Count;
            var op = new Op
            {
                Change = Change.Reset, First = 0, Length = items.Count, Items = items
            };
            pending.Enqueue(op);
            tail = op;
        }

        private static bool Merge(Op tail, Op op)
        {
            switch (tail.Change, op.Change) {
            case (Change.Reset, _):
                Apply(tail.Items, op);
                tail.Length = tail.Items.Count;
                return true;
            case (Change.Insert, Change.Insert)
                when op.First >= tail.First && op.First <= tail.First + tail.Length:
                for (var i = 0; i < op.Length; ++i)
                    tail.Items.Insert(op.First - tail.First + i, op.Items[i]);
                tail.Length += op.Length;
                return true;
            case (Change.Remove, Change.Remove)
                when op.First <= tail.First && tail.First <= op.First + op.Length:
                tail.First = op.First;
                tail.Length += op.Length;
                return true;
            case (Change.Replace, Change.Replace) when op.First == tail.First + tail.Length:
                foreach (var item in op.Items)
                    tail.Items.Add(item);
                tail.Length += op.Length;
                return true;
            case (Change.Replace, Change.Replace) when op.First + op.Length == tail.First:
                for (var i = 0; i < op.Length; ++i)
                    tail.Items.Insert(i, op.Items[i]);
                tail.First = op.First;
                tail.Length += op.Length;
                return true;
            default:
                return false;
            }
        }

        // Returns false if the event does not map to a change of known position. Returns true
        // with a null change for an event that changes nothing.
        private bool TryCapture(NotifyCollectionChangedEventArgs args, out Op op)
        {
            op = null;
            if (args == null)
                return false;
            switch (args.Action) {
            case NotifyCollectionChangedAction.Add: {
                var first = args.NewStartingIndex;
                var length = args.NewItems?.Count ?? 0;
                if (length == 0)
                    return true;
                if (first < 0 || first > expected)
                    return false;
                op = new Op
                {
                    Change = Change.Insert, First = first, Length = length,
                    Items = Convert(args.NewItems)
                };
                expected += length;
                return true;
            }
            case NotifyCollectionChangedAction.Remove: {
                var first = args.OldStartingIndex;
                var length = args.OldItems?.Count ?? 0;
                if (length == 0)
                    return true;
                if (first < 0 || first > expected - length)
                    return false;
                op = new Op { Change = Change.Remove, First = first, Length = length };
                expected -= length;
                return true;
            }
            case NotifyCollectionChangedAction.Replace: {
                var first = args.NewStartingIndex;
                var length = args.NewItems?.Count ?? 0;
                if (length != (args.OldItems?.Count ?? 0))
                    return false;
                if (length == 0)
                    return true;
                if (first < 0 || first > expected - length)
                    return false;
                op = new Op
                {
                    Change = Change.Replace, First = first, Length = length,
                    Items = Convert(args.NewItems)
                };
                return true;
            }
            case NotifyCollectionChangedAction.Move: {
                var first = args.OldStartingIndex;
                var target = args.NewStartingIndex;
                var length = args.NewItems?.Count ?? 0;
                if (length == 0 || (first == target && first >= 0))
                    return true;
                if (first < 0 || target < 0 || first > expected - length
                    || target > expected - length) {
                    return false;
                }
                op = new Op
                {
                    Change = Change.Move, First = first, Target = target, Length = length
                };
                return true;
            }
            default:
                return false;
            }
        }

        // Checks the first event after Bind() against the contract. A writer on another thread
        // that changed the collection before Bind() copied it, and raised the event only after,
        // would have the change applied twice. A change that keeps the count, such as a move,
        // passes the count check, so compare the rows. An event on the thread of Bind() cannot
        // overlap it, as a writer raises its event right after the change.
        private bool Verify(Op op)
        {
            if (bindRows == null || op == null
                || Environment.CurrentManagedThreadId == modelThread) {
                return true;
            }
            Apply(bindRows, op);
            if (SameRows(bindRows, Snapshot()))
                return true;
            Warn("Another thread changed an observable collection while QML bound it. "
                + LockHint + " The view is reset to the current items.");
            return false;
        }

        private const string LockHint = "Register a lock with "
            + "BindingOperations.EnableCollectionSynchronization() and hold it around changes "
            + "from other threads, or start changing the collection after QML has bound it.";

        private void Warn(string message)
        {
            if (warned)
                return;
            warned = true;
            Console.Error.WriteLine($"Qt Bridge: {message}");
        }

        private static void Apply(IList rows, Op op)
        {
            switch (op.Change) {
            case Change.Insert:
                for (var i = 0; i < op.Length; ++i)
                    rows.Insert(op.First + i, op.Items[i]);
                break;
            case Change.Remove:
                for (var i = 0; i < op.Length; ++i)
                    rows.RemoveAt(op.First);
                break;
            case Change.Replace:
                for (var i = 0; i < op.Length; ++i)
                    rows[op.First + i] = op.Items[i];
                break;
            case Change.Move:
                var block = new object[op.Length];
                for (var i = 0; i < op.Length; ++i)
                    block[i] = rows[op.First + i];
                for (var i = 0; i < op.Length; ++i)
                    rows.RemoveAt(op.First);
                for (var i = 0; i < op.Length; ++i)
                    rows.Insert(op.Target + i, block[i]);
                break;
            }
        }

        // Compares items by reference, as a row keeps the identity of its item.
        private static bool SameRows(IList left, IList right)
        {
            if (left.Count != right.Count)
                return false;
            for (var i = 0; i < left.Count; ++i) {
                var a = left[i];
                var b = right[i];
                if (a is ValueType ? !Equals(a, b) : !ReferenceEquals(a, b))
                    return false;
            }
            return true;
        }

        private IList Snapshot() => Convert((IEnumerable)source);
    }

    /// <summary>
    /// Mirror with typed rows, so that native code reads an item as it reads it from the
    /// collection.
    /// </summary>
    public sealed class CollectionMirror<T> : CollectionMirror
    {
        private List<T> items = [];

        private CollectionMirror(object collection) : base(collection)
        { }

        public override int Count => items.Count;

        public T this[int index] => items[index];

        private protected override IList Convert(IEnumerable source)
        {
            var result = source is ICollection collection ? new List<T>(collection.Count) : [];
            foreach (var item in source)
                result.Add((T)item);
            return result;
        }

        private protected override void Assign(IList source) => items = (List<T>)source;

        private protected override void Insert(int first, IList source) =>
            items.InsertRange(first, (List<T>)source);

        private protected override void Remove(int first, int length) =>
            items.RemoveRange(first, length);

        private protected override void Replace(int first, IList source)
        {
            var replacement = (List<T>)source;
            for (var i = 0; i < replacement.Count; ++i)
                items[first + i] = replacement[i];
        }

        private protected override void Move(int first, int target, int length)
        {
            var block = items.GetRange(first, length);
            items.RemoveRange(first, length);
            items.InsertRange(target, block);
        }

        private protected override int SourceCount(object source) => source switch
        {
            ICollection collection => collection.Count,
            ICollection<T> collection => collection.Count,
            IReadOnlyCollection<T> collection => collection.Count,
            _ => -1
        };
    }
}
