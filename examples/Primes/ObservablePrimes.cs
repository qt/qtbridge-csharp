// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR BSD-3-Clause

using System.Collections.ObjectModel;
using System.ComponentModel;
using Qt.Bridge.Models;

namespace PrimesApp
{
    public class ObservablePrimes : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        public ObservableCollection<Prime> Items { get; set; } = [];

        // The buttons change Items on the UI thread and the producer on a thread of its own.
        // Every change holds this lock, and the bridge holds it while it copies Items for QML.
        private readonly object itemsLock = new();
        private CancellationTokenSource producer;

        public int Count
        {
            get => Items.Count;
            set
            {
                lock (itemsLock) {
                    if (value == Items.Count)
                        return;
                    BindingOperations.DisableCollectionSynchronization(Items);
                    var items = new ObservableCollection<Prime>(Enumerable.Range(0, value)
                        .Select(i => new Prime() { N = i + 1 }));
                    BindingOperations.EnableCollectionSynchronization(items, itemsLock);
                    Items = items;
                }
                PropertyChanged?.Invoke(this, new(nameof(Count)));
                PropertyChanged?.Invoke(this, new(nameof(Items)));
            }
        }

        public ObservablePrimes()
        {
            BindingOperations.EnableCollectionSynchronization(Items, itemsLock);
        }

        // Appends the next prime four times per second, computed and added on a background
        // thread. The view receives the insertions on the UI thread.
        public void StartProducing()
        {
            if (producer != null)
                return;
            producer = new CancellationTokenSource();
            var stop = producer.Token;
            Task.Run(() =>
            {
                while (!stop.WaitHandle.WaitOne(250)) {
                    int n;
                    lock (itemsLock)
                        n = Items.Count + 1;
                    var prime = new Prime { N = n };
                    lock (itemsLock) {
                        // A stopped producer may still be computing after a new one started;
                        // only the current one changes Items.
                        if (stop.IsCancellationRequested)
                            return;
                        // The buttons may have changed Items while the prime was computed.
                        if (Items.Count + 1 == n)
                            Items.Add(prime);
                    }
                }
            });
        }

        public void StopProducing()
        {
            // Under the lock, so that no producer adds an item after this returns.
            lock (itemsLock)
                producer?.Cancel();
            producer = null;
        }

        public void AddNext()
        {
            lock (itemsLock) {
                var n = Items.Count + 1;
                Items.Add(new Prime { N = n });
            }
        }

        public void RemoveLast()
        {
            lock (itemsLock) {
                if (Items.Count > 0)
                    Items.RemoveAt(Items.Count - 1);
            }
        }

        public void ReplaceFirst()
        {
            lock (itemsLock) {
                if (Items.Count > 0)
                    Items[0] = new Prime { N = Items[0].N + 10000 };
            }
        }

        public void MoveFirstToEnd()
        {
            lock (itemsLock) {
                if (Items.Count > 1)
                    Items.Move(0, Items.Count - 1);
            }
        }

        public void Reset()
        {
            lock (itemsLock)
                Items.Clear();
        }

        public void IncrementFirstN()
        {
            lock (itemsLock) {
                if (Items.Count > 0)
                    Items[0].N += 1;
            }
        }

        public void RandomizeSomeNs()
        {
            lock (itemsLock) {
                if (Items.Count == 0)
                    return;
                var rnd = new Random();
                for (var k = 0; k < Math.Min(3, Items.Count); ++k) {
                    var i = rnd.Next(Items.Count);
                    var delta = rnd.Next(-2, 3);
                    Items[i].N = Math.Max(1, Items[i].N + delta);
                }
            }
        }
    }
}
