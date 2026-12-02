// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR BSD-3-Clause

import QtQuick
import QtQuick.Controls.Basic
import QtQuick.Controls

GridView {
    id: grid
    anchors.fill: parent
    cellWidth: (width - scrollBar.width - 2) / Math.trunc((width - scrollBar.width - 2) / 64)
    cellHeight: 52
    clip: true

    // Animation for item insertion
    add: Transition {
        SequentialAnimation {
            // Highlight the item briefly on insertion
            ScriptAction {
                script: {
                    if (ViewTransition.item && ViewTransition.item.pulseHighlight)
                        ViewTransition.item.pulseHighlight()
                }
            }

            // Fade in and scale animation
            NumberAnimation {
                target: ViewTransition.item;
                property: "opacity";
                from: 0;
                to: 1;
                duration: 160
            }
            NumberAnimation {
                target: ViewTransition.item;
                property: "scale";
                from: 0.92;
                to: 1;
                duration: 180;
                easing.type: Easing.OutCubic
            }
        }
    }

    // Animation for item removal
    remove: Transition {
        // Fade out and scale down animation
        ParallelAnimation {
            NumberAnimation {
                target: ViewTransition.item;
                property: "opacity";
                to: 0;
                duration: 140
            }
            NumberAnimation {
                target: ViewTransition.item;
                property: "scale";
                to: 0.92;
                duration: 140
            }
        }
    }

    // Animation for items displaced by other operations
    displaced: Transition {
        NumberAnimation {
            properties: "x,y";
            duration: 200;
            easing.type: Easing.OutCubic
        }
    }

    // Animation for item movement (ignored if GridView only uses 'displaced')
    move: Transition {
        SequentialAnimation {
            // Highlight the item briefly on move
            ScriptAction {
                script: {
                    if (ViewTransition.item && ViewTransition.item.pulseHighlight)
                        ViewTransition.item.pulseHighlight()
                }
            }

            // Smooth movement animation
            NumberAnimation {
                properties: "x,y";
                duration: 220;
                easing.type: Easing.OutCubic
            }
        }
    }

    ScrollBar.vertical: ScrollBar {
        id: scrollBar
        policy: ScrollBar.AlwaysOn
        active: true
    }
}
