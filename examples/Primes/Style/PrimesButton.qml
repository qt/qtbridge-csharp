// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR BSD-3-Clause

import QtQuick
import QtQuick.Controls.Basic
import QtQuick.Controls

Button {
    id: button

    contentItem: Text {
        text: button.text
        font.pixelSize: 12
        color: Theme.colors.buttonText
        horizontalAlignment: Text.AlignHCenter
        verticalAlignment: Text.AlignVCenter
    }

    background: Rectangle {
        width: button.width
        height: button.height
        color: button.down || button.checked ? Theme.colors.buttonDown
                : button.hovered && button.enabled ? Theme.colors.buttonHover
                : Theme.colors.button
        border.color: Theme.colors.buttonBorder
        border.width: 1
        radius: 5
    }
}
