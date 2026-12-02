// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR BSD-3-Clause

import QtQuick
import Application
import Style

Item {
    id: view
    required property int primesCount

    PrimeFactory {
        id: primeFactory
    }

    PrimesGrid {
        id: primesGrid

        model: primeFactory.getNPrimeValues(view.primesCount)

        delegate: PrimeCell {
            grid: primesGrid
            required property int index
            required property int item

            valueText: item
            indexText: index + 1
        }
    }
}
