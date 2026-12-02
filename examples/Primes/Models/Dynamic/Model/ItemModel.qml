// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR BSD-3-Clause

import QtQuick
import Application
import Style

Item {
    id: view
    required property int primesCount

    Primes {
        id: primes
        count: primesCount
    }

    PrimesGrid {
        id: primesGrid

        model: primes

        delegate: PrimeCell {
            grid: primesGrid
            required property int n
            required property int value

            valueText: value
            indexText: n
        }
    }
}
