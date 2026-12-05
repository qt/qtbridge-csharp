// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR GPL-3.0-only

using System.IO;
using System.Linq;
using System.Security;
using System.Text.Json;

namespace Test_Qt.Bridge.Project
{
    [TestClass]
    public class Test_AssemblyReference
    {
        [TestMethod]
        [DataRow("metadata")]
        [DataRow("source")]
        public async Task ExportsTypesFromCopyLocalDll(string exportAs)
        {
            using var library = new TempProject();
            library.Create(new() { OutputType = OutputType.Empty });
            library.AddFile("Reading.cs", """
                namespace External;
                public sealed class Reading
                {
                    public int Value { get; } = 42;
                }
                """);

            var libraryOptions = new BuildOptions {
                TargetExePath = null,
                Properties = [("Platform", "AnyCPU")]
            };
            var libraryBuild = await library.BuildAsync(libraryOptions);
            Assert.IsTrue(libraryBuild.Ok, libraryBuild.Output);
            var dll = await library.GetPropertyAsync("TargetPath", libraryOptions);

            using var app = new TempProject();
            app.Create(new() {
                PackageReferences = [Packages.QtBridge],
                AfterSdkTargets = $"""
                    <ItemGroup>
                      <Reference Include="{Path.GetFileNameWithoutExtension(dll)}"
                        HintPath="{SecurityElement.Escape(dll)}" Private="true" />
                    </ItemGroup>
                    """
            });
            app.AddFile("Program.cs", """
                using Qt.Quick;

                [QmlElement]
                public sealed class Fixture
                {
                    public External.Reading Reading { get; } = new();
                }

                internal static class Program
                {
                    private static void Main() { }
                }
                """);

            var appOptions = new BuildOptions {
                TargetExePath = null,
                Properties = [("Platform", "AnyCPU"), ("QtExportAs", exportAs)]
            };
            var appBuild = await app.BuildAsync(appOptions);
            app.SaveLog(exportAs);
            Assert.IsTrue(appBuild.Ok, appBuild.Output);

            if (exportAs == "source") {
                var header = Directory.EnumerateFiles(app.ProjectDir, "reading.h",
                    SearchOption.AllDirectories).Single();
                Assert.Contains("Q_PROPERTY(qint32 value ", await File.ReadAllTextAsync(header));
                return;
            }

            var outputDir =
                Path.GetDirectoryName(await app.GetPropertyAsync("TargetPath", appOptions));
            Assert.IsNotNull(outputDir);

            using var metadata = JsonDocument.Parse(
                await File.ReadAllTextAsync(Path.Combine(outputDir, "qt_bridge_metadata.json")));
            var reading = metadata.RootElement.GetProperty("types").EnumerateArray().Single(type =>
                type.GetProperty("dotNet").GetProperty("name").GetString() == "External.Reading");
            Assert.IsTrue(reading.GetProperty("properties").EnumerateArray().Any(property =>
                property.GetProperty("dotNet").GetProperty("name").GetString() == "Value"));
        }
    }
}
