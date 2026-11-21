// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR GPL-3.0-only

using System.Text.RegularExpressions;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Test_Qt.Bridge.CSharp.Generator
{
    using Support;

    [TestClass]
    public class Test_ListAsModel
    {
        public TestContext TestContext { get; set; }

        public const string Source = """
            using System;
            using System.Collections;
            using System.Collections.Generic;
            namespace Test {
                public class Foo
                {
                    public ArrayList X { get; set; }
                    public List<string> Y { get; set; }
                    public ArraySegment<int> Z { get; set; }
                    public Foo[] W { get; set; }
                }
            }
            """;

        [TestMethod]
        public async Task DelegateProperties_AreExcludedFromReadableItemRoles()
        {
            const string source = """
                using System;
                using System.Collections.Generic;
                namespace Test
                {
                    public class Item
                    {
                        public string Name { get; set; }
                        public Action Callback { get; set; }
                    }
                    public class Items : List<Item> { }
                }
                """;
            using var result = await TestCodeGenerator.GenerateAsync([source],
                defaultExportOptions: Qt.ExportAs.SourceCode,
                ct: TestContext.CancellationTokenSource.Token);
            var implementation = result.Sink.Files["source/cpp/test/items.cpp"];
            Assert.Contains("it->name()", implementation);
            Assert.DoesNotContain("it->callback()", implementation);
            Assert.DoesNotContain("\"callback\"", implementation);
        }

        [TestMethod]
        public async Task ListAsModel()
        {
            using var result = await TestCodeGenerator.GenerateAsync([Source],
                ct: TestContext.CancellationTokenSource.Token);
            Assert.IsTrue(result.Sink.Files.TryGetValue(
                "source/hpp/system/collections/arraylist.h", out var x) && Regex.IsMatch(x,
                @"class System::Collections::ArrayList\s+:\s+public\s+QAbstractListModel,"));
            Assert.IsTrue(result.Sink.Files.TryGetValue(
                "source/hpp/system/collections/generic/list_1.h", out var y) && Regex.IsMatch(y,
                @"class System::Collections::Generic::List_1__String\s+:\s+public\s+QAbstractListModel,"));
            Assert.IsTrue(result.Sink.Files.TryGetValue(
                "source/hpp/system/arraysegment_1.h", out var z) && Regex.IsMatch(z,
                @"class System::ArraySegment_1__Int32\s+:\s+public\s+QAbstractListModel,"));
            Assert.IsTrue(result.Sink.Files.TryGetValue(
                "source/hpp/test/array_foo.h", out var w) && Regex.IsMatch(w,
                @"class Test::Array_Foo\s+:\s+public\s+QAbstractListModel,"));
        }

        [TestMethod]
        public async Task Metadata_Exports_Collections_As_ListModels_With_ItemRoles()
        {
            const string source = """
                using System.Collections.Generic;
                using Qt;
                [assembly: Export(Options = ExportAs.Metadata)]
                namespace Test {
                    public class Person { public string Name { get; set; } }
                    public class People : List<Person> { }
                }
                """;

            using var result = await TestCodeGenerator.GenerateAsync([source], sourceRefs:
                [typeof(Qt.ExportAttribute).Assembly,
                 typeof(Qt.Bridge.CodeGeneration.Rules.Metadata.GenerateType).Assembly],
                ct: TestContext.CancellationTokenSource.Token);
            var types = JsonNode.Parse(result.Sink.Files[TestCodeGenerator.MetadataFileName])!["types"]!
                .AsArray();
            var model = types.Single(type => type!["dotNet"]!["name"]!.GetValue<string>()
                == "Test.People")!["qt"]!["model"]!;

            Assert.AreEqual("listModel", model!["baseClass"]!.GetValue<string>());
            var collection = model["collection"]!;
            Assert.AreEqual("get_Count", collection["countMethod"]!.GetValue<string>());
            Assert.AreEqual("get_Item", collection["itemMethod"]!.GetValue<string>());
            CollectionAssert.AreEqual(new[] { "item", "name" }, collection["roles"]!.AsArray()
                .Select(role => role!["qt"]!["name"]!.GetValue<string>()).ToArray());
        }

        [TestMethod]
        public async Task Metadata_Marks_Observable_Collections_For_Model_Updates()
        {
            const string source = """
                using System.Collections.ObjectModel;
                using Qt;
                [assembly: Export(Options = ExportAs.Metadata)]
                namespace Test { public class People : ObservableCollection<string> { } }
                """;

            using var result = await TestCodeGenerator.GenerateAsync([source], sourceRefs:
                [typeof(Qt.ExportAttribute).Assembly,
                 typeof(System.Collections.ObjectModel.ObservableCollection<>).Assembly,
                 typeof(Qt.Bridge.CodeGeneration.Rules.Metadata.GenerateType).Assembly],
                ct: TestContext.CancellationTokenSource.Token);
            var types = JsonNode.Parse(result.Sink.Files[TestCodeGenerator.MetadataFileName])!["types"]!
                .AsArray();
            var collection = types.Single(type => type!["dotNet"]!["name"]!.GetValue<string>()
                == "Test.People")!["qt"]!["model"]!["collection"]!;
            Assert.IsTrue(collection!["isObservable"]!.GetValue<bool>());

            var people = types.Single(type => type!["dotNet"]!["name"]!.GetValue<string>()
                == "Test.People")!;
            CollectionAssert.Contains(people["events"]!.AsArray()
                .Select(@event => @event!["dotNet"]!["name"]!.GetValue<string>()).ToArray(),
                "CollectionChanged");
        }

        private const string SourceWithArray = """
            using System;
            namespace Test
            {
                public class PersonName
                {
                    public string FirstName { get; set; }
                    public string LastName  { get; set; }
                    public PersonName(string f, string l) { FirstName=f; LastName=l; }
                }
                public class Foo { public PersonName[] Names { get; set; } = new PersonName[0]; }
            }
            """;

        [TestMethod]
        public async Task ArrayOfComplexItems_DeclaresItemAndPropertyRoles_AndProvidesDataBranches()
        {
            using var result = await TestCodeGenerator.GenerateAsync([SourceWithArray],
                ct: TestContext.CancellationTokenSource.Token);

            const string sourceFile = "source/cpp/test/array_personname.cpp";
            Assert.IsTrue(result.Sink.Files.TryGetValue(sourceFile, out var cpp),
                $"Expected generated cpp ({sourceFile}), not found in generated output.");

            Assert.Contains("\"item\"", cpp);
            Assert.Contains("\"firstName\"", cpp);
            Assert.Contains("\"lastName\"", cpp);

            Assert.Contains("Array_PersonName::data", cpp);
            Assert.Contains("firstName(", cpp);
            Assert.Contains("lastName(", cpp);
        }

        private const string SourceWithList = """
            using System;
            using System.Collections.Generic;

            namespace Test
            {
                public class PersonName
                {
                    public string FirstName { get; set; }
                    public string LastName  { get; set; }

                    public PersonName(string first, string last)
                    {
                        FirstName = first;
                        LastName  = last;
                    }
                }

                public class NameList : List<PersonName>
                {
                    public NameList()
                    {
                        Add(new PersonName("Willa",  "Cather"));
                        Add(new PersonName("Isak",   "Dinesen"));
                        Add(new PersonName("Victor", "Hugo"));
                        Add(new PersonName("Jules",  "Verne"));
                    }
                }
            }
            """;

        private const string File = "source/cpp/test/namelist.cpp";

        [TestMethod]
        public async Task ListOfComplexItems_DeclaresItemAndPropertyRoles_AndProvidesDataBranches()
        {
            using var result = await TestCodeGenerator.GenerateAsync([SourceWithList],
                ct: TestContext.CancellationTokenSource.Token);

            Assert.IsTrue(result.Sink.Files.TryGetValue(File, out var cpp),
                $"Expected generated cpp for Test::NameList not found ({File}).");

            // roleNames(): contains "item", "firstName", "lastName"
            Assert.Contains("\"item\"", cpp);
            Assert.Contains("\"firstName\"", cpp);
            Assert.Contains("\"lastName\"", cpp);

            // roleNames(): explicit mapping of role IDs
            Assert.MatchesRegex(@"\{[^}]*Qt::UserRole\s*,\s*""item""", cpp,
                "roleNames(): missing mapping for 'item' -> Qt::UserRole.");

            Assert.MatchesRegex(@"\{[^}]*Qt::UserRole\s*\+\s*1\s*,\s*""firstName""", cpp,
                "roleNames(): missing mapping for 'firstName' -> Qt::UserRole + 1.");

            Assert.MatchesRegex(@"\{[^}]*Qt::UserRole\s*\+\s*2\s*,\s*""lastName""", cpp,
                "roleNames(): missing mapping for 'lastName' -> Qt::UserRole + 2.");

            // data(): correct branches + getter calls for the correct role IDs
            Assert.MatchesRegex(new Regex(@"NameList::data\s*\([^)]*\)\s*const[\s\S]*if\s*\(\s*role\s*"
                + @"==\s*Qt::UserRole\s*\+\s*1\s*\)[\s\S]*firstName\s*\(", RegexOptions.Singleline),
                cpp, "data(): missing or wrong branch for Qt::UserRole + 1 (firstName).");

            Assert.MatchesRegex(new Regex(@"NameList::data\s*\([^)]*\)\s*const[\s\S]*if\s*\(\s*role\s*"
                + @"==\s*Qt::UserRole\s*\+\s*2\s*\)[\s\S]*lastName\s*\(", RegexOptions.Singleline),
                cpp, "data(): missing or wrong branch for Qt::UserRole + 2 (lastName).");
        }

        [TestMethod]
        public async Task ItemRole_ReturnsQObjectPointer_And_PersonName_DeclaresProperties()
        {
            using var result = await TestCodeGenerator.GenerateAsync([SourceWithList],
                ct: TestContext.CancellationTokenSource.Token);

            Assert.IsTrue(result.Sink.Files.TryGetValue(File, out var cpp),
                $"Expected generated cpp for Test::NameList not found ({File}).");

            // roleNames() method signature
            Assert.MatchesRegex(@"QHash<int,\s*QByteArray>\s+Test::NameList::roleNames\s*\(\s*\)\s"
                + "*const", cpp, "roleNames() method signature not found on Test::NameList.");

            // "item" role present
            Assert.Contains("\"item\"", "roleNames() does not declare the \"item\" role.", cpp);

            // data(): item role returns QObject*
            Assert.MatchesRegex(new Regex(@"QVariant\s+Test::NameList::data\s*\([^)]*\)\s*const[\s\"
                + @"S]*role\s*==\s*Qt::UserRole[\s\S]*QVariant::fromValue\s*\(\s*item"
                + @"\s*\(\s*index\.row\(\)\s*\)\s*\)", RegexOptions.Singleline), cpp,
                "data() returns no QVariant::fromValue<QObject*>(item(index.row())) for item role.");

            const string header = "source/hpp/test/personname.h";
            Assert.IsTrue(
                result.Sink.Files.TryGetValue(header, out var hpp),
                $"Expected generated header for Test::PersonName not found ({header}).");

            // PersonName has the expected Q_PROPERTY declarations
            Assert.Contains("Q_PROPERTY(QString firstName READ firstName WRITE setFirstName)", hpp,
                "Q_PROPERTY for firstName not found on Test::PersonName.");

            Assert.Contains("Q_PROPERTY(QString lastName READ lastName WRITE setLastName)", hpp,
                "Q_PROPERTY for lastName not found on Test::PersonName.");
        }

        private const string SourceWithIgnoredItemProperty = """
            using System.Collections.Generic;
            using Qt;

            namespace Test
            {
                public class PersonName
                {
                    [Qt.Ignore]
                    public string InternalCode { get; set; }
                    public string DisplayName { get; set; }
                }

                public class NameList : List<PersonName>
                {}
            }
            """;

        [TestMethod]
        public async Task Ignored_ItemProperty_DoesNotBecome_ListModelRole()
        {
            using var result = await TestCodeGenerator.GenerateAsync([SourceWithIgnoredItemProperty],
                sourceRefs: [typeof(Qt.IgnoreAttribute).Assembly],
                ct: TestContext.CancellationTokenSource.Token);

            Assert.IsTrue(result.Sink.Files.TryGetValue(File, out var cpp),
                $"Expected generated cpp for Test::NameList not found ({File}).");

            Assert.Contains("\"displayName\"", cpp);
            Assert.DoesNotContain("\"internalCode\"", cpp);
            Assert.DoesNotContain("internalCode(", cpp);
        }

        private const string SourceWithIgnoredOverrideItemProperty = """
            using System.Collections.Generic;
            using Qt;

            namespace Test
            {
                public class BasePerson
                {
                    public virtual string DisplayName { get; set; }
                    public virtual string SecretName { get; set; }
                }

                public class PersonName : BasePerson
                {
                    public override string DisplayName { get; set; }

                    [Qt.Ignore]
                    public override string SecretName { get; set; }
                }

                public class NameList : List<PersonName>
                {}
            }
            """;

        [TestMethod]
        public async Task Ignored_OverrideItemProperty_DoesNotBecome_ListModelRole()
        {
            using var result = await TestCodeGenerator.GenerateAsync(
                [SourceWithIgnoredOverrideItemProperty],
                sourceRefs: [typeof(Qt.IgnoreAttribute).Assembly],
                ct: TestContext.CancellationTokenSource.Token);

            Assert.IsTrue(result.Sink.Files.TryGetValue(File, out var cpp),
                $"Expected generated cpp for Test::NameList not found ({File}).");

            Assert.Contains("\"displayName\"", cpp);
            Assert.DoesNotContain("\"secretName\"", cpp);
            Assert.DoesNotContain("secretName(", cpp);
        }

        private const string SourceWithIgnoredBaseItemProperty = """
            using System.Collections.Generic;
            using Qt;

            namespace Test
            {
                public class BasePerson
                {
                    [Qt.Ignore]
                    public virtual string SecretName { get; set; }
                    public virtual string DisplayName { get; set; }
                }

                public class PersonName : BasePerson
                {
                    public override string SecretName { get; set; }
                    public override string DisplayName { get; set; }
                }

                public class NameList : List<PersonName>
                {}
            }
            """;

        [TestMethod]
        public async Task Ignored_BaseItemProperty_Override_BecomesListModelRole()
        {
            using var result = await TestCodeGenerator.GenerateAsync(
                [SourceWithIgnoredBaseItemProperty],
                sourceRefs: [typeof(Qt.IgnoreAttribute).Assembly],
                ct: TestContext.CancellationTokenSource.Token);

            Assert.IsTrue(result.Sink.Files.TryGetValue(File, out var cpp),
                $"Expected generated cpp for Test::NameList not found ({File}).");

            Assert.Contains("\"secretName\"", cpp, "Override of ignored base property must appear "
                + "as a role: [Ignore] is not inherited.");
            Assert.Contains("\"displayName\"", cpp);
        }

        [TestMethod]
        public async Task ArrayOfExcludedElementType_IsNotExportedAsModel()
        {
            // System.Type is excluded from export, so Type[] has no Get(int) to read rows with.
            const string source = """
                using System;
                namespace Test
                {
                    public class Foo
                    {
                        public Type[] Types() => [];
                        public Foo[] Foos() => [];
                    }
                }
                """;
            using var result = await TestCodeGenerator.GenerateAsync([source],
                defaultExportOptions: Qt.ExportAs.SourceCode,
                ct: TestContext.CancellationTokenSource.Token);

            Assert.IsTrue(result.Sink.Files.TryGetValue("source/hpp/system/array_type.h",
                out var types), "Type[] must still be exported as a class.");
            Assert.DoesNotContain("QAbstractListModel", types);
            Assert.Contains("QAbstractListModel", result.Sink.Files["source/hpp/test/array_foo.h"]);
        }

        [TestMethod]
        public async Task ItemRoles_UseGetterNamesOfExportedProperties()
        {
            const string source = """
                using System;
                using System.Collections.Generic;
                namespace Test
                {
                    public class Item
                    {
                        public string Default { get; set; }
                        public string Name { get; set; }
                        public Type Kind { get; set; }
                    }
                    public class Items : List<Item> { }
                }
                """;
            using var result = await TestCodeGenerator.GenerateAsync([source],
                defaultExportOptions: Qt.ExportAs.SourceCode,
                ct: TestContext.CancellationTokenSource.Token);
            var implementation = result.Sink.Files["source/cpp/test/items.cpp"];

            // A C++ keyword keeps its name as role and reads through the renamed getter.
            Assert.Contains("\"default\"", implementation);
            Assert.Contains("it->default_()", implementation);
            Assert.Contains("it->name()", implementation);
            // Kind has no getter, as System.Type is excluded from export.
            Assert.DoesNotContain("\"kind\"", implementation);
            Assert.DoesNotContain("it->kind()", implementation);
        }
    }
}
