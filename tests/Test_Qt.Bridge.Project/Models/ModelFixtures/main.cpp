// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR GPL-3.0-only

#include <QAbstractItemModel>
#include <QFileInfo>
#include <QQmlContext>
#include <QStandardPaths>
#include <QtQuickTest>

#include "QtQuickTestSetup.h"
#include "metadata_loader.h"
#include "qml_register_types.h"

namespace
{
    const bool testPathsEnabled = []()
    {
        QStandardPaths::setTestModeEnabled(true);
        return true;
    }();
}

// Deletes a model from a slot of one of its reset signals; QML cannot delete a model that C++
// owns. See tst_failedlinklifetime.qml.
class ModelDeleter : public QObject
{
    Q_OBJECT
public:
    Q_INVOKABLE void deleteOnAboutToBeReset(QObject *object)
    {
        auto *model = qobject_cast<QAbstractItemModel *>(object);
        connect(model, &QAbstractItemModel::modelAboutToBeReset, this, [model] { delete model; });
    }

    Q_INVOKABLE void deleteOnReset(QObject *object)
    {
        auto *model = qobject_cast<QAbstractItemModel *>(object);
        connect(model, &QAbstractItemModel::modelReset, this, [model] { delete model; });
    }
};

class Setup : public QtQuickTestSetup
{
    Q_OBJECT

protected:
    void afterQmlEngineAvailable(QQmlEngine *engine) override
    {
        engine->rootContext()->setContextProperty("modelDeleter", &deleter);
    }

private:
    ModelDeleter deleter;
};

int main(int argc, char **argv)
{
    QDotNetConvert::setDispatch(QtDotNet::objectDispatch);
    QtDotNet::loadTypeMetadata(QFileInfo(argv[0]).absoluteDir().path(), qml_register_types);
    QTEST_SET_MAIN_SOURCE_PATH
    Setup setup;
    return quick_test_main_with_setup(argc, argv, "Test_ModelFixtures",
                                      QUICK_TEST_SOURCE_DIR_DOTNET, &setup);
}

#include "main.moc"
