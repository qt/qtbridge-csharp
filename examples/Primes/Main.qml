// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR BSD-3-Clause

pragma ComponentBehavior: Bound

import QtQuick
import QtQuick.Controls.Basic
import QtQuick.Controls
import QtQuick.Layouts
import Style

ApplicationWindow {
    id: mainWindow

    property string label: ""
    property int count: primesCount.value

    width: 1100
    height: 720
    minimumWidth: 760
    minimumHeight: 520
    visible: true
    title: "Primes!" + (label ? " - " + label + " (" + count + " items)" : "")
    color: Theme.colors.background

    Component.onCompleted: {
        x = (Screen.width - width) / 2
        y = (Screen.height - height) / 2
    }

    RowLayout {
        anchors.fill: parent
        spacing: 0

        Rectangle {
            Layout.preferredWidth: 250
            Layout.fillHeight: true
            color: Theme.colors.menuBackground

            ColumnLayout {
                anchors.top: parent.top
                anchors.horizontalCenter: parent.horizontalCenter
                anchors.margins: 8
                spacing: 0
                PrimesMenu {
                    Layout.fillWidth: true
                    Layout.minimumHeight: implicitHeight
                    focus: true
                    model: MainMenuOptions
                    onOptionSelected: (label, uri, type) => {
                        primesView.setSource("../" + uri.replace(/\./g, "/") + "/" + type + ".qml",
                        {
                            "primesCount": primesCount.value
                        })
                        mainWindow.label = label
                    }
                }
                PrimesItems {
                    id: primesCount
                    Layout.topMargin: 24
                    Layout.fillWidth: true
                    onValueChanged: if (primesView.item) primesView.item.primesCount = value
                }
            }
        }

        Rectangle {
            Layout.fillWidth: true
            Layout.fillHeight: true
            color: "transparent"
            border.width: 2
            border.color: Theme.colors.primesViewBorder
            Loader {
                id: primesView
                anchors.fill: parent
                anchors.margins: 4
                asynchronous: true
                visible: status == Loader.Ready
            }
        }
    }

    property real t0: 0
    property list<real> lagData: [0, 0, 0, 0, 0, 0]
    property real avgLag: 0

    footer: Rectangle {
        height: 30
        color: Theme.colors.footer
        RowLayout {
            anchors.left: parent.left
            anchors.verticalCenter: parent.verticalCenter
            spacing: 4
            Rectangle {
                id: indicator
                Layout.margins: 2
                width: 20
                height: 20
                radius: 10
                gradient: Gradient {
                    GradientStop { position: 0.0; color: Theme.colors.footer }
                    GradientStop { position: 0.5; color: Theme.colors.footerIndicator }
                    GradientStop { position: 1.0; color: Theme.colors.footer }
                }
                SequentialAnimation on rotation {
                    loops: Animation.Infinite
                    ScriptAction {
                        script: {
                            t0 = Date.now()
                        }
                    }
                    RotationAnimation {
                        from: 0
                        to: 360
                        duration: 500
                    }
                    ScriptAction {
                        script: {
                            lagData.push(Math.min(Math.max(0, ((Date.now() - t0) / 500) - 1), 10))
                            lagData.shift()
                            const sum = lagData.reduce((s, n) => s + n);
                            avgLag = sum / lagData.length
                            lagData.push(avgLag)
                            lagData.shift()
                        }
                    }
                }
            }

            Text {
                Layout.fillHeight: true
                Layout.leftMargin: 6
                Layout.bottomMargin: 2
                horizontalAlignment: Text.AlignHCenter
                verticalAlignment: Text.AlignVCenter
                color: Theme.colors.footerText
                text: "Lag"
            }

            Rectangle {
                width: 100
                Layout.alignment: Qt.AlignLeft
                Layout.fillHeight: true
                Layout.margins: 2
                radius: 5
                gradient: Gradient {
                    orientation: Gradient.Horizontal
                    GradientStop { position: 0.0; color: "green" }
                    GradientStop { position: 0.45; color: "yellow" }
                    GradientStop { position: 0.55; color: "yellow" }
                    GradientStop { position: 0.75; color: "orange" }
                    GradientStop { position: 1.0; color: "red" }
                }
                Rectangle {
                    anchors.fill: parent
                    color: Theme.colors.footer
                    anchors.leftMargin: parent.width * Math.min(avgLag / 1.5, 1.0)
                }
                Rectangle {
                    anchors.fill: parent
                    anchors.margins: -1
                    color: "transparent"
                    border.width: 1
                    border.color: Theme.colors.footerIndicator
                    radius: parent.radius
                }
                Text {
                    anchors.fill: parent
                    horizontalAlignment: Text.AlignHCenter
                    verticalAlignment: Text.AlignVCenter
                    color: Theme.darkMode && avgLag >= 0.6 ? Qt.darker(Theme.colors.footerText, 5)
                         : Theme.colors.footerText
                    text: (avgLag * 100).toFixed(1) + "%"
                }
            }
        }
    }
}
