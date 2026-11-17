// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR GPL-3.0-only

import QtQuick
import QtTest
import Application

// A model whose link to the collection failed tries it again with the next change, inside a
// model reset. Slots of the reset signals may delete the model or change the collection.
TestCase {
    id: testCase
    name: "tst_failedlinklifetime"
    when: true

    Component {
        id: sourceOwner
        SourceObservable {}
    }

    Component {
        id: metadataOwner
        MetadataObservable {}
    }

    Component {
        id: resetCounter
        QtObject {
            property var people
            property int resets: 0
            readonly property Connections connections: Connections {
                target: people
                function onModelAboutToBeReset() {
                    ++resets
                    people.addPerson("nested")
                }
            }
        }
    }

    function owners() {
        return [
            { tag: "source", owner: sourceOwner },
            { tag: "metadata", owner: metadataOwner }
        ]
    }

    // A fresh owner per test, so that a deleted model leaves the other tests alone.
    function failedLink(data) {
        const people = createTemporaryObject(data.owner, testCase).failingCopy
        compare(people.count, 0)
        people.fix()
        return people
    }

    function test_delete_in_model_about_to_be_reset_data() { return owners() }
    function test_delete_in_model_about_to_be_reset(data) {
        const people = failedLink(data)
        modelDeleter.deleteOnAboutToBeReset(people)
        people.addPerson("first")
        wait(0)
    }

    function test_delete_in_model_reset_data() { return owners() }
    function test_delete_in_model_reset(data) {
        const people = failedLink(data)
        modelDeleter.deleteOnReset(people)
        people.addPerson("first")
        wait(0)
    }

    function test_change_in_model_about_to_be_reset_data() { return owners() }
    function test_change_in_model_about_to_be_reset(data) {
        const people = failedLink(data)
        const counter = createTemporaryObject(resetCounter, testCase, { people: people })
        people.addPerson("first")
        tryCompare(people, "count", 2)
        compare(counter.resets, 1)
    }
}
