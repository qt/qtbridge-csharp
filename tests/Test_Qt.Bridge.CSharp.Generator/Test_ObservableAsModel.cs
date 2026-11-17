// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR GPL-3.0-only

using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Test_Qt.Bridge.CSharp.Generator
{
    using Support;

    [TestClass]
    public class Test_ObservableAsModel
    {
        public TestContext TestContext { get; set; }

        private const string Source = """
            using System;
            using System.Collections.ObjectModel;

            namespace Test
            {
                public class Foo
                {
                    public ObservableCollection<string> A { get; set; }
                    public ReadOnlyObservableCollection<int> B { get; set; }
                }

                public class PersonName
                {
                    public string FirstName { get; set; }
                    public string LastName  { get; set; }
                    public PersonName(string first, string last)
                    {
                        FirstName = first; LastName = last;
                    }
                }

                public class NameList : ObservableCollection<PersonName>
                {
                    public NameList()
                    {
                        Add(new PersonName("Willa", "Cather"));
                        Add(new PersonName("Isak", "Dinesen"));
                        Add(new PersonName("Victor", "Hugo"));
                        Add(new PersonName("Jules", "Verne"));
                    }
                }
            }
            """;
        private const string PathPrefix = "source/hpp/system/collections/objectmodel";

        [TestMethod]
        public async Task ObservableCollections_AreExposedAsQAbstractListModel()
        {
            using var result = await TestCodeGenerator.GenerateAsync([Source],
                sourceRefs: [typeof(ObservableCollection<>).Assembly],
                ct: TestContext.CancellationTokenSource.Token);

            Assert.IsTrue(result.Sink.Files
                .TryGetValue($"{PathPrefix}/observablecollection_1.h", out var oc),
                "Missing 'observablecollection_1.h' in generated outputs.");

            Assert.MatchesRegex(@"class\s+System::Collections::ObjectModel::ObservableCollection_1__"
                + @"String\s*:\s*public\s+QAbstractListModel,",
                oc, "ObservableCollection<T> should be generated as a QAbstractListModel");

            Assert.IsTrue(result.Sink.Files
                    .TryGetValue($"{PathPrefix}/readonlyobservablecollection_1.h", out var roc),
                "Missing 'readonlyobservablecollection_1.h' in generated outputs.");

            Assert.MatchesRegex(@"class\s+System::Collections::ObjectModel::"
                + @"ReadOnlyObservableCollection_1__Int32\s*:\s*public\s+QAbstractListModel,",
                roc, "ReadOnlyObservableCollection<T> should be generated as a QAbstractListModel");

            Assert.IsTrue(result.Sink.Files.TryGetValue("source/hpp/test/namelist.h", out var n),
                "Missing 'namelist.h' in generated outputs.");

            Assert.MatchesRegex(@"class\s+Test::NameList\s*:\s*public\s+QAbstractListModel,",
                n, "Derived ObservableCollection should surface as a QAbstractListModel");
        }

        [TestMethod]
        public async Task ObservableCollection_ModelSurface_And_Wrappers_Present()
        {
            using var result = await TestCodeGenerator.GenerateAsync([Source],
                sourceRefs: [typeof(ObservableCollection<>).Assembly],
                ct: TestContext.CancellationTokenSource.Token);

            Assert.IsTrue(result.Sink.Files
                .TryGetValue($"{PathPrefix}/observablecollection_1.h", out var hpp),
                "Missing 'observablecollection_1.h' in generated outputs.");

            Assert.Contains("class System::Collections::ObjectModel::ObservableCollection_1__", hpp,
                "Generic ObservableCollection<T> class name was not found.");

            Assert.MatchesRegex(@"class\s+System::Collections::ObjectModel::ObservableCollection"
                + @"(?:_\d+__\w+)?\s*:\s*public\s+QAbstractListModel,",
                hpp, "ObservableCollection<T> should derive from QAbstractListModel.");

            Assert.MatchesRegex(new Regex(@"Q_SIGNAL\s+void\s+collectionChanged\s*\(", RegexOptions
                .Singleline), hpp, "collectionChanged signal missing.");

            Assert.MatchesRegex(new Regex(@"void\s+connectNotify\s*\(\s*const\s+QMetaMethod\s*&\s*"
                + @"signal\s*\)\s*override", RegexOptions.Singleline),
                hpp, "connectNotify override missing.");
        }

        [TestMethod]
        public async Task Observable_Rows_Are_Read_Through_The_Collection_Sync()
        {
            using var result = await TestCodeGenerator.GenerateAsync([Source],
                sourceRefs: [typeof(ObservableCollection<>).Assembly],
                ct: TestContext.CancellationTokenSource.Token);

            Assert.IsTrue(result.Sink.Files.TryGetValue(
                "source/cpp/system/collections/objectmodel/observablecollection_1.cpp", out var cpp),
                "Missing 'observablecollection_1.cpp' in generated outputs.");

            Assert.Contains("#include <system/collections/objectmodel/observablecollection_1.h>", cpp,
                "Missing '#include <observablecollection_1.h>' in generated sources.");

            Assert.Contains("#include <QMetaMethod>", cpp,
                "Missing '#include <QMetaMethod>' in generated sources for ObservableCollection.");

            Assert.Contains("#include <QThread>", cpp,
                "Missing '#include <QThread>' in generated sources for ObservableCollection.");

            AssertReadsThroughCollectionSync(cpp);
        }

        // The model must take its rows from the mirror of the collection and leave the mapping
        // of collection changes to QDotNetCollectionSync.
        private static void AssertReadsThroughCollectionSync(string cpp)
        {
            Assert.Contains("#include <qdotnetcollectionsync.h>", cpp);
            Assert.Contains("std::make_unique<QDotNetCollectionSync>(q, *q,", cpp);
            Assert.Contains("return d->mirrorCount();", cpp);
            Assert.Contains("index.row() >= d->mirrorCount()", cpp);
            Assert.Contains("d->mirrorItem(", cpp);
            Assert.MatchesRegex(@"::count\(\) const\s*\{\s*return d->mirrorCount\(\);", cpp);
            Assert.Contains(
                "if (signal.enclosingMetaObject() == &QAbstractItemModel::staticMetaObject)", cpp);
            Assert.Contains("QMetaObject::invokeMethod(this, [this] { d->collectionSync(); }, "
                + "Qt::QueuedConnection);", cpp);
            Assert.DoesNotContain("NotifyCollectionChangedAction::", cpp);
            Assert.DoesNotContain("beginInsertRows", cpp);
            Assert.DoesNotContain("rowCountOverride", cpp);
        }

        private const string ObservableListSource = """
            using System;
            using System.Collections;
            using System.Collections.Generic;
            using System.Collections.Specialized;

            namespace Test
            {
                public class PersonName
                {
                    public string FirstName { get; set; }
                    public string LastName  { get; set; }
                }

                public class ObservableList<T> : IList<T>, INotifyCollectionChanged
                {
                    private readonly List<T> _items = [];
                    public event NotifyCollectionChangedEventHandler CollectionChanged;

                    public void Add(T item)
                    {
                        _items.Add(item);
                        CollectionChanged?.Invoke(this,
                            new NotifyCollectionChangedEventArgs(
                                NotifyCollectionChangedAction.Add, item, _items.Count - 1));
                    }

                    public T this[int index]
                    {
                        get => throw new NotImplementedException();
                        set => throw new NotImplementedException();
                    }
                    public int Count => throw new NotImplementedException();
                    public bool IsReadOnly => throw new NotImplementedException();
                    public void Clear() => throw new NotImplementedException();
                    public bool Contains(T item) => throw new NotImplementedException();
                    public void CopyTo(T[] array, int arrayIndex) => throw new NotImplementedException();
                    public IEnumerator<T> GetEnumerator() => throw new NotImplementedException();
                    public int IndexOf(T item) => throw new NotImplementedException();
                    public void Insert(int index, T item) => throw new NotImplementedException();
                    public bool Remove(T item) => throw new NotImplementedException();
                    public void RemoveAt(int index) => throw new NotImplementedException();
                    IEnumerator IEnumerable.GetEnumerator() => throw new NotImplementedException();
                }

                public class ViewModel
                {
                    public ObservableList<PersonName> People { get; } = new();
                }
            }
            """;

        [TestMethod]
        public async Task ObservableList_ExplicitCount_HasModelAccessorAndSignal()
        {
            var source = ObservableListSource.Replace("public int Count =>",
                "int ICollection<T>.Count =>");
            using var result = await TestCodeGenerator.GenerateAsync([source],
                sourceRefs: [typeof(ObservableCollection<>).Assembly],
                ct: TestContext.CancellationTokenSource.Token);

            var header = result.Sink.Files["source/hpp/test/observablelist_1.h"];
            var implementation = result.Sink.Files["source/cpp/test/observablelist_1.cpp"];
            Assert.Contains("Q_PROPERTY(qint32 count READ count NOTIFY countChanged)", header);
            Assert.Contains("qint32 count(bool cached = false) const;", header);
            Assert.Contains("Q_SIGNAL void countChanged();", header);
            // The count of an observable list comes from its mirror, like the rows.
            Assert.MatchesRegex(@"::count\(bool cached\) const\s*\{\s*Q_UNUSED\(cached\);"
                + @"\s*return d->mirrorCount\(\);", implementation);
            Assert.DoesNotContain("fnModelCount", implementation);
        }

        [TestMethod]
        public async Task ObservableList_IsExposed_As_QAbstractListModel()
        {
            using var result = await TestCodeGenerator.GenerateAsync([ObservableListSource],
                sourceRefs: [typeof(ObservableCollection<>).Assembly],
                ct: TestContext.CancellationTokenSource.Token);

            Assert.IsTrue(result.Sink.Files
                    .TryGetValue("source/hpp/test/observablelist_1.h", out var hpp),
                "Missing 'observablelist_1.h' in generated outputs.");

            Assert.IsTrue(result.Sink.Files.TryGetValue(
                    "source/cpp/test/observablelist_1.cpp", out var cpp),
                "Missing 'observablelist_1.cpp' in generated outputs.");

            Assert.Contains("public QAbstractListModel", hpp,
                "ObservableList<T> should surface as QAbstractListModel.");

            AssertReadsThroughCollectionSync(cpp);
        }
    }
}
