// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR GPL-3.0-only

using Qt.Quick;

namespace MTest_HotReload
{
    public class Program
    {
        static void Main(string[] args)
        {
            TestSource.Reset();
            if (HotReloadSubject.MessageText() != "version 1"
                || typeof(Choice).GetMethod(nameof(Choice.Select), [typeof(string)])
                    ?.GetParameters()[0].ParameterType == typeof(string)) {
                Console.Error.WriteLine("Test source reset. Rebuild the app and start again.");
                return;
            }
            try {
                Qml.LoadFromRootModule("Main");
                Qml.WaitForExit();
            } finally {
                TestSource.Reset();
            }
        }
    }
}
