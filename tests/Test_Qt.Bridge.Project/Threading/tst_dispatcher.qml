// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR GPL-3.0-only

import QtQuick
import QtTest
import Application

Item {
    DispatcherProbe { id: probe }

    TestCase {
        name: "tst_dispatcher"
        when: true

        // Each entry is added on the GUI thread, in the order the worker queued it.
        function test_worker_reaches_the_gui_thread() {
            probe.runFromWorker()
            const expected = "post,invokeAsync,rethrown,invoke:True,value:42,worker:False,verify"
            tryVerify(() => probe.entries() === expected, 5000, probe.entries())
        }

        function test_nested_event_loop_keeps_the_order() {
            probe.runNestedLoop()
            tryVerify(() => probe.entries() === "A-start,B,C,A-end", 5000, probe.entries())
        }

        function test_nested_event_loop_runs_work_queued_before_it() {
            probe.runNestedLoopUntilQueuedWorkRan()
            tryVerify(() => probe.entries().split(",").length === 3, 5000, probe.entries())
            compare(probe.entries(), "A-start,B,A-end")
        }

        function test_gui_thread_runs_invoke_at_once_and_queues_invoke_async() {
            probe.queueOnGuiThread()
            compare(probe.entries(), "inline,now")
            tryVerify(() => probe.entries() === "inline,now,queued", 5000, probe.entries())
        }
    }
}
