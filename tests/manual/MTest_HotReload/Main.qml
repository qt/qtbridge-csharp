// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR GPL-3.0-only

import QtQuick
import QtQuick.Controls
import QtQuick.Layouts

ApplicationWindow {
    width: 640; height: 440; visible: true
    title: "Hot reload test"

    Probe { id: probe }

    GridLayout {
        anchors.fill: parent; anchors.margins: 16
        columns: 2; columnSpacing: 16

        Label { text: "Message" }
        Label { text: probe.message; font.bold: true }
        Label { text: "Handlers" }
        Label { text: probe.handlers }
        Label { text: "Overload for a string" }
        Label { text: probe.overload }
        Label { text: "Adapter lookup cache" }
        Label { text: probe.lookup }
        Label { text: "Process" }
        Label { text: probe.process }
        Label { text: "Startup hooks" }
        Label {
            text: probe.hooks; wrapMode: Text.WrapAnywhere
            Layout.fillWidth: true
        }

        RowLayout {
            Layout.columnSpan: 2
            Layout.fillWidth: true
            spacing: 16

            TestButton {
                text: "Change method text"
                onClicked: probe.changeMessage()
            }
            TestButton {
                text: "Add string overload"
                onClicked: probe.addOverload()
            }
        }
        Label {
            text: probe.editStatus
            Layout.columnSpan: 2
            Layout.fillWidth: true
            wrapMode: Text.Wrap
        }
    }

    component TestButton: Button {
        id: control

        Layout.fillWidth: true
        Layout.preferredWidth: 1
        Layout.preferredHeight: 30
        font.pixelSize: 11
        hoverEnabled: false
        focusPolicy: Qt.NoFocus

        readonly property color brandGreen: "#41cd52"

        background: Rectangle {
            radius: 3
            border.width: 0
            color: control.down
                ? Qt.darker(control.brandGreen, 1.2)
                : control.brandGreen
        }

        contentItem: Text {
            text: control.text
            color: "white"
            font: control.font
            horizontalAlignment: Text.AlignHCenter
            verticalAlignment: Text.AlignVCenter
            elide: Text.ElideRight
        }
    }
}
