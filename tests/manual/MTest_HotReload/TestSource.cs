// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR GPL-3.0-only

using System.Runtime.CompilerServices;

namespace MTest_HotReload
{
    internal static class TestSource
    {
        private static string SourcePath([CallerFilePath] string file = "")
            => Path.Combine(Path.GetDirectoryName(file), "HotReloadSubject.cs");

        private static string Baseline()
        {
            using var stream = typeof(TestSource).Assembly.GetManifestResourceStream(
                "MTest_HotReload.HotReloadSubjectTemplate");
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }

        public static void Reset()
        {
            var baseline = Baseline();
            if (!File.Exists(SourcePath()) || File.ReadAllText(SourcePath()) != baseline)
                File.WriteAllText(SourcePath(), baseline);
        }

        public static void ChangeMessage()
        {
            var source = File.ReadAllText(SourcePath());
            File.WriteAllText(SourcePath(), source.Replace("\"version 1\"", "\"version 2\""));
        }

        public static void AddOverload()
        {
            var source = File.ReadAllText(SourcePath());
            File.WriteAllText(SourcePath(), source.Replace("// Additional overload",
                "public static int Select(string value) => 2;"));
        }
    }
}
