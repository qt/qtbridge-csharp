// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR BSD-3-Clause

pragma Singleton

import QtQuick

ListModel {
    ListElement {
        label: "Delegate calls C# function"
        uri: "Models.Static.Range"
        type: "DelegateCall"
    }
    ListElement {
        label: "Delegate creates C# object"
        uri: "Models.Static.Range"
        type: "DelegateElement"
    }
    ListElement {
        label: "Model from C# list of values"
        uri: "Models.Static.Function"
        type: "ValueListModel"
    }
    ListElement {
        label: "Model from C# list of objects"
        uri: "Models.Static.Function"
        type: "ObjectListModel"
    }
    ListElement {
        label: "Model from C# event"
        uri: "Models.Dynamic.Event"
        type: "ModelFromEvent"
    }
    ListElement {
        label: "Model from QAIM-based C# class"
        uri: "Models.Dynamic.Model"
        type: "ItemModel"
    }
    ListElement {
        label: "ObservableCollection<T> live model"
        uri: "Models.Dynamic.Model"
        type: "ObservableModel"
    }
}
