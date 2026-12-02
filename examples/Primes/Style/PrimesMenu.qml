// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR BSD-3-Clause

import QtQuick
import QtQuick.Controls.Basic
import QtQuick.Controls

ListView {
    id: menu

    property int optionHeight: 40
    signal optionSelected(string label, string uri, string type)

    ButtonGroup {
        id: group
        buttons: []
    }

    spacing: 5
    implicitHeight: model.rowCount() * (optionHeight + spacing) - spacing
    clip: true
    delegate: PrimesButton {
        id: menuOption

        required property string label
        required property string uri
        required property string type

        width: menu.width
        height: menu.optionHeight
        checkable: true
        enabled: !checked
        text: menuOption.label
        onPressed: menu.optionSelected(menuOption.label, menuOption.uri, menuOption.type)
        Component.onCompleted: group.buttons.push(menuOption)
    }
}
