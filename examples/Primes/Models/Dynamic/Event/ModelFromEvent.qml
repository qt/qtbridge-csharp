// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR BSD-3-Clause

import QtQuick
import Application
import Style

Item {
    id: view
    required property int primesCount

    onPrimesCountChanged: primeFactory.createNPrimes(primesCount)

    PrimeFactory {
        id: primeFactory
        onPrimesCreated: args => primesGrid.model = args.primes
    }

    PrimesGrid {
        id: primesGrid

        model: []

        delegate: PrimeCell {
            grid: primesGrid
            required property QtObject item
            required property int n

            valueText: item.value
            indexText: n
        }
    }
}
