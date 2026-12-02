// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR BSD-3-Clause

import QtQuick
import QtQuick.Controls.Basic
import QtQuick.Controls
import QtQuick.Layouts

RowLayout {
    id: items
    property int value: 100

    ButtonGroup {
        id: buttonGroup
    }

    spacing: 8
    Text {
        Layout.leftMargin: 4
        Layout.bottomMargin: 2
        color: Theme.colors.text
        font.bold: true
        text: "Items"
    }

    Repeater {
        model: [ 10, 100, 1000, 10000 ]
        PrimesButton {
            id: option
            ButtonGroup.group: buttonGroup

            required property int modelData
            readonly property alias value: option.modelData

            checkable: true
            checked: items.value === modelData
            enabled: !checked
            onPressed: items.value = option.value
            text: value
        }
    }
}
