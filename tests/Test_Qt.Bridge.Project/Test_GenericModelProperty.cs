// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR GPL-3.0-only

namespace Test_Qt.Bridge.Project
{
    // A property can expose a closed generic model type without a derived class of its own.
    [TestClass]
    public sealed class Test_GenericModelProperty
    {
        private const string ProgramCs = """
            using Qt.Bridge.Models;
            using Qt.Quick;

            public sealed class Folder : TreeNode<Folder>
            {
                public Folder(string name) => Name = name;
                public string Name { get; set; }
            }

            [QmlElement]
            public sealed class Fixture
            {
                public TreeModel<Folder> Folders { get; } = new([new Folder("Projects")]);
            }

            internal static class Program
            {
                private static void Main()
                {
                    Qml.LoadFromRootModule("Main");
                    Qml.WaitForExit();
                }
            }
            """;

        private const string MainQml = """
            import QtQuick
            import Application

            Item {
                id: root
                property string seen

                Fixture { id: fixture }
                Repeater {
                    model: fixture.folders
                    Item { Component.onCompleted: root.seen = model.name }
                }

                Timer {
                    interval: 500
                    running: true
                    onTriggered: {
                        if (root.seen === "Projects") {
                            console.log("GENERIC_MODEL_OK")
                            Qt.quit()
                        } else {
                            console.error("Unexpected role: " + root.seen)
                            Qt.exit(1)
                        }
                    }
                }
            }
            """;

        [TestMethod]
        [DataRow("metadata")]
        [DataRow("source")]
        public async Task ClosedGenericModelPropertyWorksInQml(string exportAs)
        {
            using var temp = new TempProject();
            temp.Create(new() { PackageReferences = [Packages.QtBridge] });
            temp.AddFile("Program.cs", ProgramCs);
            temp.AddFile("Main.qml", MainQml);

            var build = await temp.BuildAsync(new() { Properties = [("QtExportAs", exportAs)] });
            temp.SaveLog(exportAs);
            Assert.IsTrue(build.Ok, build.Output);

            var (exitCode, stdOut, _) = await temp.RunAsync(new() {
                EnvVars = [("QT_FORCE_STDERR_LOGGING", "1")],
                StdErr = Redirect.StdOut,
                Timeout = 60000
            });
            Assert.AreEqual(0, exitCode, stdOut);
            Assert.Contains("GENERIC_MODEL_OK", stdOut);
        }
    }
}
