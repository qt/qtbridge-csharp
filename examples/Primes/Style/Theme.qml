// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR BSD-3-Clause

pragma Singleton

import QtQuick

QtObject {
    readonly property bool darkMode: Application.styleHints.colorScheme === Qt.ColorScheme.Dark

    readonly property var colors: QtObject {

        readonly property var accent: {
            "100": "#dbfdec",
            "200": "#b9f8d9",
            "300": "#82f2ba",
            "400": "#2cde86",
            "500": "#27bf74",
            "600": "#1f9b5d",
            "700": "#12834b",
            "800": "#15673f",
            "900": "#13432b"
        }
        readonly property var neutral: {
            "100": "#FCFCFC",
            "150": "#F2F2F2",
            "200": "#E3E3E3",
            "250": "#CDCDCD",
            "300": "#BEBEBE",
            "350": "#AEAEAE",
            "400": "#9D9D9D",
            "450": "#909090",
            "500": "#737373",
            "550": "#595959",
            "600": "#4A4A4A",
            "650": "#3F3F3F",
            "700": "#353535",
            "750": "#2D2D2D",
            "800": "#262626",
            "850": "#1F1F1F",
            "900": "#181818",
            "950": "#121212"
        }

        readonly property color background:         darkMode ? neutral["700"] : neutral["200"]
        readonly property color text:               darkMode ? neutral["250"] : neutral["700"]

        readonly property color menuBackground:     darkMode ? neutral["800"] : neutral["250"]

        readonly property color button:             darkMode ?  accent["800"] :  accent["500"]
        readonly property color buttonBorder:       darkMode ?  accent["900"] :  accent["500"]
        readonly property color buttonHover:        darkMode ?  accent["700"] :  accent["400"]
        readonly property color buttonDown:         darkMode ?  accent["900"] :  accent["600"]
        readonly property color buttonText:         darkMode ?  accent["200"] :  accent["900"]

        readonly property color primesViewBorder:   menuBackground
        readonly property color primeCell:          darkMode ?  accent["800"] :  accent["500"]
        readonly property color primeCellBorder:    background
        readonly property color primeCellIndexText: darkMode ? neutral["400"] : neutral["500"]
        readonly property color primeCellValueText: darkMode ?  accent["400"] :  accent["900"]

        readonly property color footer:             darkMode ?  accent["700"] :  accent["400"]
        readonly property color footerText:         darkMode ?  accent["200"] :  accent["900"]
        readonly property color footerIndicator:    darkMode ?  accent["500"] :  accent["500"]
    }
}
