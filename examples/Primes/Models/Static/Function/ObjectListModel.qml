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

        model: primeFactory.getNPrimes(view.primesCount)

        delegate: PrimeCell {
            grid: primesGrid
            required property QtObject item
            required property int value

            valueText: value
            indexText: item.n
        }
    }
}
