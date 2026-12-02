// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR BSD-3-Clause

import QtQuick
import Application
import Style

Item {
    id: view
    required property int primesCount

    PrimesGrid {
        id: primesGrid

        model: view.primesCount

        delegate: PrimeCell {
            grid: primesGrid
            required property int index

            Prime {
                id : prime
                n: index + 1
            }

            valueText: prime.value
            indexText: prime.n
        }
    }
}
