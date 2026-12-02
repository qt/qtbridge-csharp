// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR BSD-3-Clause

import QtQuick
import QtQuick.Controls.Basic
import QtQuick.Controls

Item {
    id: cell
    required property var grid
    required property string indexText
    required property string valueText

    width: grid.cellWidth
    height: grid.cellHeight

    Rectangle {
        anchors.fill: parent
        color: Theme.colors.primeCell
        border.color: Theme.colors.primeCellBorder
        border.width: 1

        Text {
            anchors.top: parent.top
            anchors.left: parent.left
            anchors.margins: 2
            font.pixelSize: 11
            color: Theme.colors.primeCellIndexText
            text: "#" + indexText
        }

        Text {
            anchors.centerIn: parent
            font.pixelSize: 16
            color: Theme.colors.primeCellValueText
            text: valueText
        }
    }

    // Pulse overlay for visual feedback
    Rectangle {
        id: ink
        anchors.fill: parent
        color: "#ffd60a"
        opacity: 0

        // Animation for the pulse effect
        SequentialAnimation on opacity {
            id: pulse
            NumberAnimation { to: 0.7; duration: 80 }
            PauseAnimation { duration: 60 }
            NumberAnimation { to: 0.0; duration: 220 }
        }
    }

    // Function to trigger the pulse animation
    function pulseHighlight() { pulse.restart() }
}
