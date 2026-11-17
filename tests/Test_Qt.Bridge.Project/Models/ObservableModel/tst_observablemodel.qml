// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR GPL-3.0-only

import QtQuick
import QtTest
import Application

Item {
    id: root

    property int metadataDelegatesCreated: 0
    property int metadataPeopleCount: metadataItems.people.count

    MetadataObservable {
        id: metadataItems
    }

    SourceObservable {
        id: sourceItems
    }

    Instantiator {
        id: metadataView
        model: metadataItems.items
        delegate: QtObject {}
    }

    property int sourceScriptedCount: sourceItems.scripted.count
    property int metadataScriptedCount: metadataItems.scripted.count

    Instantiator {
        id: sourceScriptedView
        model: sourceItems.scripted
        delegate: QtObject {
            property string name: model.name
        }
    }

    Instantiator {
        id: metadataScriptedView
        model: metadataItems.scripted
        delegate: QtObject {
            property string name: model.name
        }
    }

    Instantiator {
        id: peopleView
        model: metadataItems.people
        delegate: QtObject {
            Component.onCompleted: root.metadataDelegatesCreated++
        }
    }

    // Collections that a worker thread changes, see test_worker_changes().
    SourceObservable { id: workerSource }
    MetadataObservable { id: workerMetadata }

    Instantiator {
        id: sourceWorkerView
        model: workerSource.scripted
        delegate: QtObject { property string name: model.name }
    }

    Instantiator {
        id: metadataWorkerView
        model: workerMetadata.scripted
        delegate: QtObject { property string name: model.name }
    }

    // Collections whose rows cannot be copied until fix() is called, see
    // test_failed_link_is_retried_on_the_next_change().
    Instantiator {
        id: sourceFailingView
        model: sourceItems.failingCopy
        delegate: QtObject {}
    }

    Instantiator {
        id: metadataFailingView
        model: metadataItems.failingCopy
        delegate: QtObject {}
    }

    SignalSpy { id: workerResets; signalName: "modelReset" }
    SignalSpy { id: workerInserts; signalName: "rowsInserted" }
    SignalSpy { id: workerRemovals; signalName: "rowsRemoved" }
    SignalSpy { id: workerMoves; signalName: "rowsMoved" }
    SignalSpy { id: workerDataChanges; signalName: "dataChanged" }

    TestCase {
        name: "tst_observablemodel"
        when: true

        // Any change to a collection must reach the view as a delta. Resetting
        // the model recreates the delegates for all elements each time.
        function test_metadata_collection_changes_keep_existing_delegates() {
            for (let i = 0; i < 10; ++i)
                metadataItems.addPerson("person" + i)
            compare(peopleView.count, 10)
            compare(root.metadataDelegatesCreated, 10)

            metadataItems.removeFirstPerson()
            compare(peopleView.count, 9)
            compare(root.metadataDelegatesCreated, 10)
        }

        // Bindings to the count of a collection must follow its changes, as they do in source
        // builds.
        function test_metadata_collection_count_notifies() {
            const count = metadataItems.people.count
            compare(root.metadataPeopleCount, count)

            metadataItems.addPerson("added")
            compare(root.metadataPeopleCount, count + 1)

            metadataItems.removeFirstPerson()
            compare(root.metadataPeopleCount, count)

            metadataItems.clearPeople()
            compare(root.metadataPeopleCount, 0)
        }

        // Reads do not retry a link that failed; the next change of the collection does, and the
        // view then shows the rows. Each wrapper of the collection tries once, so the attempts
        // are counted after the first read through this wrapper.
        function checkFailedLink(people, view) {
            compare(people.count, 0)
            const attempts = people.copyAttempts()
            for (let i = 0; i < 5; ++i)
                compare(people.count, 0)
            compare(view.count, 0)
            compare(people.copyAttempts(), attempts)

            people.fix()
            people.addPerson("a")
            tryCompare(view, "count", 1)
            compare(people.count, 1)
        }

        function test_failed_link_is_retried_on_the_next_change() {
            checkFailedLink(sourceItems.failingCopy, sourceFailingView)
            checkFailedLink(metadataItems.failingCopy, metadataFailingView)
        }

        function names(view) {
            let result = []
            for (let i = 0; i < view.count; ++i)
                result.push(view.objectAt(i).name)
            return result.join(",")
        }

        // Changes that cannot be mapped to a delta must still reach the view and the count, as a
        // reset; changes that can be mapped still apply as deltas.
        function checkScriptedChanges(people, view, count) {
            people.addUnpositioned("a")
            compare(names(view), "a")
            compare(count(), 1)

            people.addOutOfRange("b")
            compare(names(view), "a,b")
            compare(count(), 2)

            people.addWithCustomArgs("c")
            compare(names(view), "a,b,c")
            compare(count(), 3)

            people.replaceFirstUnpositioned("d")
            compare(names(view), "d,b,c")

            people.removeFirstUnpositioned()
            compare(names(view), "b,c")
            compare(count(), 2)

            people.moveFirstToLast()
            compare(names(view), "c,b")
            compare(count(), 2)
        }

        function test_worker_changes_data() {
            return [
                { tag: "source", view: sourceWorkerView },
                { tag: "metadata", view: metadataWorkerView }
            ]
        }

        // Changes made on another thread reach the model later, when the collection has
        // changed further. They must still arrive as deltas, in order. Consecutive inserts
        // into one block arrive as one insert.
        function test_worker_changes(data) {
            const model = data.view.model
            const spies = [workerResets, workerInserts, workerRemovals, workerMoves,
                           workerDataChanges]
            for (const spy of spies) {
                spy.target = model
                verify(spy.valid)
                spy.clear()
            }
            compare(data.view.count, 0)
            // Each signal sees the count that the model announced last, not that of the
            // collection: the old one in the about-to signals, the new one after them.
            const counts = []
            const handlers = {
                rowsAboutToBeInserted: () => counts.push("aboutToInsert:" + model.rowCount()),
                rowsInserted: () => counts.push("inserted:" + model.rowCount()),
                rowsAboutToBeRemoved: () => counts.push("aboutToRemove:" + model.rowCount()),
                rowsRemoved: () => counts.push("removed:" + model.rowCount()),
                modelAboutToBeReset: () => counts.push("aboutToReset:" + model.rowCount()),
                modelReset: () => counts.push("reset:" + model.rowCount())
            }
            for (const name in handlers)
                model[name].connect(handlers[name])

            model.changeOnWorker()
            // The collection has its final items; the model and its count still report the
            // rows from before.
            compare(model.count, 0)
            compare(model.rowCount(), 0)

            tryCompare(workerMoves, "count", 1)
            compare(workerInserts.count, 1)
            compare(workerRemovals.count, 1)
            compare(workerDataChanges.count, 1)
            compare(workerResets.count, 0)
            compare(names(data.view), "b,d")
            compare(model.rowCount(), 2)
            compare(model.count, 2)

            // A reset replaces the changes waiting before it and absorbs those after it.
            model.resetOnWorker()
            tryCompare(workerResets, "count", 1)
            compare(workerInserts.count, 1)
            compare(names(data.view), "final")
            compare(model.count, 1)
            for (const name in handlers)
                model[name].disconnect(handlers[name])
            compare(counts.join(","), "aboutToInsert:0,inserted:3,aboutToRemove:3,removed:2,"
                    + "aboutToReset:2,reset:1")
            for (const spy of spies)
                spy.target = null
        }

        function test_worker_fills_while_model_applies_data() {
            return test_worker_changes_data()
        }

        // The worker keeps adding while the model applies earlier changes. Whatever mix of
        // deltas and resets results, the rows must end up as the collection has them.
        function test_worker_fills_while_model_applies(data) {
            const model = data.view.model
            model.clearRows()
            tryCompare(data.view, "count", 0)

            const count = 3000
            model.fillOnWorker(count)
            tryCompare(data.view, "count", count, 30000)
            compare(model.rowCount(), count)
            for (let i = 0; i < count; ++i) {
                if (data.view.objectAt(i).name !== "w" + i)
                    fail("row " + i + " shows " + data.view.objectAt(i).name)
            }
            model.clearRows()
            tryCompare(data.view, "count", 0)
        }

        function test_source_collection_scripted_changes() {
            checkScriptedChanges(sourceItems.scripted, sourceScriptedView,
                                 () => root.sourceScriptedCount)
        }

        function test_metadata_collection_scripted_changes() {
            checkScriptedChanges(metadataItems.scripted, metadataScriptedView,
                                 () => root.metadataScriptedCount)
        }

        // The collection reaches QML through a member of a metadata type.
        function test_metadata_changes_reach_the_view() {
            for (let i = 0; i < 3; ++i)
                metadataItems.add("item" + i)
            compare(metadataView.count, 3)

            metadataItems.removeFirst()
            compare(metadataView.count, 2)
        }
    }
}
