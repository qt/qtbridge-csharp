// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR GPL-3.0-only

import QtQuick
import QtTest
import Application

Item {
    id: root

    ThreadedNames { id: metadataNames }
    SourceThreadedNames { id: sourceNames }

    Instantiator {
        id: metadataView
        model: metadataNames
        delegate: QtObject { property string name: model.display }
    }

    Instantiator {
        id: sourceView
        model: sourceNames
        delegate: QtObject { property string name: model.display }
    }

    TestCase {
        name: "tst_modelthread"
        when: true

        function init_data() {
            return [
                { tag: "metadata", model: metadataNames, view: metadataView },
                { tag: "source", model: sourceNames, view: sourceView }
            ]
        }

        function names(view) {
            let result = []
            for (let i = 0; i < view.count; ++i)
                result.push(view.objectAt(i).name)
            return result.join(",")
        }

        // QML reads a model on the GUI thread at any time, so a change on another thread must
        // be refused before it touches the data.
        function test_change_on_worker_is_refused(data) {
            data.model.clear()
            compare(data.model.addOnWorker(), "InvalidOperationException")
            wait(20)
            compare(data.view.count, 0)
            compare(data.model.rowCount(), 0)
        }

        function test_worker_changes_through_invoke(data) {
            data.model.clear()
            data.model.addThroughInvoke()
            tryCompare(data.view, "count", 2)
            compare(names(data.view), "invoked,queued")
        }

        // The GUI thread has a synchronization context, so the method continues on it.
        function test_change_after_await(data) {
            data.model.clear()
            data.model.addAfterAwait()
            tryCompare(data.view, "count", 1)
            compare(names(data.view), "awaited")
        }

        // No view can read a model that QML has not seen yet.
        function test_unused_model_is_filled_on_worker(data) {
            const model = data.model.filledOnWorker()
            compare(model.rowCount(), 1)
        }
    }
}
