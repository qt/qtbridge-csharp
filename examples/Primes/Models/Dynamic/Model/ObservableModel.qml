// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR BSD-3-Clause

import QtQuick
import QtQuick.Controls
import QtQuick.Layouts
import Application
import Style

Item {
    id: view
    required property int primesCount

    // ViewModel for the ObservableCollection
    ObservablePrimes {
        id: vm
        count: primesCount
    }

    onPrimesCountChanged: vm.stopProducing()
    Component.onDestruction: vm.stopProducing()

    // Button bar for triggering actions on the ViewModel
    Component {
        id: buttonGroups

        GridLayout {
            columns: 6
            rowSpacing: 12
            columnSpacing: 2

            Rectangle {
                Layout.row: 0
                Layout.column: 0
                Layout.columnSpan: parent.columns
                Layout.fillWidth: true
                height: 8
                color: "transparent"
            }

        // INotifyPropertyChanged

            Text {
                Layout.row: 1
                Layout.column: 0
                Layout.leftMargin: 8
                Layout.rightMargin: 4
                text: "INotifyPropertyChanged:"
                font.bold: true
                verticalAlignment: Text.AlignVCenter
                width: 140
                color: Theme.colors.text
            }
            PrimesButton {
                Layout.columnSpan: 2
                Layout.fillWidth: true
                text: "Increment first"; onClicked: vm.incrementFirstN()
            }
            PrimesButton {
                Layout.columnSpan: 2
                text: "Randomize"; onClicked: vm.randomizeSomeNs()
            }

        // ObservableCollection

            Text {
                Layout.row: 2
                Layout.column: 0
                Layout.leftMargin: 8
                Layout.rightMargin: 4
                text: "ObservableCollection:"
                font.bold: true
                verticalAlignment: Text.AlignVCenter
                width: 140
                color: Theme.colors.text
            }
            PrimesButton {
                Layout.fillWidth: true
                text: "Add"; onClicked: vm.addNext()
            }
            PrimesButton {
                Layout.fillWidth: true
                text: "Remove"; onClicked: vm.removeLast()
            }
            PrimesButton {
                text: "Replace"; onClicked: vm.replaceFirst()
            }
            PrimesButton {
                text: "Move"; onClicked: vm.moveFirstToEnd()
            }
            PrimesButton {
                text: "Reset"; onClicked: vm.reset()
            }

        // ObservableCollection changed from a background thread

            Text {
                Layout.row: 3
                Layout.column: 0
                Layout.leftMargin: 8
                Layout.rightMargin: 4
                text: "Background thread:"
                font.bold: true
                verticalAlignment: Text.AlignVCenter
                width: 140
                color: Theme.colors.text
            }
            PrimesButton {
                Layout.fillWidth: true
                text: "Start"; onClicked: vm.startProducing()
            }
            PrimesButton {
                text: "Stop"; onClicked: vm.stopProducing()
            }

            Rectangle {
                Layout.row: 4
                Layout.column: 0
                Layout.columnSpan: parent.columns
                Layout.fillWidth: true
                height: 8
                color: "transparent"
            }
        }
    }

    // GridView to display the items
    PrimesGrid {
        id: primesGrid
        header: buttonGroups

        model: vm.items

        // Delegate for each item in the GridView
        delegate: PrimeCell {
            id: cell
            grid: primesGrid
            required property QtObject item  // Role "item" from the model

            // Highlight on item replacement (new QObject at index)
            onItemChanged: pulseHighlight()

            // Highlight on INPC (property change) notifications
            onIndexTextChanged: pulseHighlight()
            onValueTextChanged: pulseHighlight()

            // Bind text to item properties
            valueText: item.value
            indexText: item.n
        }
    }
}
