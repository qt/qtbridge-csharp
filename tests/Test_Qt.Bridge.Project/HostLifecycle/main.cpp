// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR GPL-3.0-only

#include <QMap>
#include <QElapsedTimer>
#include <QThread>
#include <QTest>
#include <QQmlEngine>

#include <qdotnetstatic.h>

#include "QtTestSetupBase.h"

class Test_HostLifecycle : public QObject, protected QtTestSetupBase
{
    Q_OBJECT
    QQmlEngine qmlEngine;
    static inline QQmlEngine *engineToQuit = nullptr;

    static void quitEngine() { engineToQuit->quit(); }

private:
    [[nodiscard]] QString programTypeName() const
    {
        return QString("%1, %2").arg("HostLifecycle.Program", assemblyName);
    }

private slots:
    void initTestCase()
    {
        initHost();
        QVERIFY2(locateAssembly(), "Managed test assembly not found");
    }

    void loadHost()
    {
        QVERIFY(!dotNetHost->isLoaded());
        QVERIFY2(dotNetHost->load(), "Failed to load .NET runtime");
        QVERIFY(dotNetHost->isLoaded());
    }

    void runtimeProperties()
    {
        QVERIFY(dotNetHost->isLoaded());

        const QMap<QString, QString> properties = dotNetHost->runtimeProperties();
        QVERIFY2(!properties.isEmpty(), "Expected non-empty runtime properties");
    }

    void unloadHost()
    {
        QVERIFY(dotNetHost->isLoaded());

        QtTestSetupBase::unloadHost();

        QVERIFY(!dotNetHost->isLoaded());
    }

    void appStartup()
    {
        // The old suite covered host-load and app-host lifecycle in separate native variants.
        // Recreate the host here so the app path starts from a fresh hostfxr context.
        dotNetHost.reset(new QDotNetHost());
        dotnetThread = nullptr;
        dotNetExited = false;
        dotNetResult = -1;

        QVERIFY(!dotNetHost->isLoaded());

        runAppAsynchronous();

        const auto readyResult = waitForReady();
        QCOMPARE(readyResult, ReadyResult::Ok);
        QVERIFY(dotNetHost->isReady());

        // Before the adapter exists, a thread of Main asks for the UI thread. It must wait for
        // the adapter instead of answering.
        QDotNetFunction<quint32, void *, qint32> earlyAccessAsking, earlyAccessState;
        QVERIFY(dotNetHost->resolveFunction(earlyAccessAsking, assemblyPath, programTypeName(),
            "EarlyAccessAsking"));
        QVERIFY(dotNetHost->resolveFunction(earlyAccessState, assemblyPath, programTypeName(),
            "EarlyAccessState"));
        QTRY_COMPARE(qint32(earlyAccessAsking(nullptr, 0)), 1);
        QThread::msleep(200);
        QCOMPARE(qint32(earlyAccessState(nullptr, 0)), -1);

        QVERIFY2(QtTestSetupBase::initAdapter(&qmlEngine),
            "Failed to initialize Qt/.NET Adapter");
        QVERIFY(QDotNetAdapter::instance().isValid());

        auto uiThreadState = QDotNetType::staticMethod<int>(programTypeName(), "UiThreadState");
        QTRY_VERIFY(uiThreadState.invoke(nullptr) != -1);
        QCOMPARE(uiThreadState.invoke(nullptr), 1);

        QTRY_COMPARE(qint32(earlyAccessState(nullptr, 0)), 1);
    }

    void appShutdown()
    {
        QVERIFY(dotNetHost->isLoaded());
        QVERIFY(dotNetHost->isReady());

        engineToQuit = &qmlEngine;
        QtDotNet::call<void, void *>(programTypeName(), "PrepareExitWaiter",
            reinterpret_cast<void *>(&quitEngine));
        // Do not pump events before quit: the callbacks must still be queued when Stop drains them.
        auto waiterReady = QDotNetType::staticMethod<bool>(programTypeName(), "WaiterReady");
        QElapsedTimer readyTimer;
        readyTimer.start();
        while (!waiterReady.invoke(nullptr) && readyTimer.elapsed() < 3000)
            QThread::msleep(1);
        QVERIFY(waiterReady.invoke(nullptr));
        qmlEngine.quit();
        QTRY_VERIFY(QtDotNet::call<bool>(programTypeName(), "ExitObserved"));
        QVERIFY(QtDotNet::call<bool>(programTypeName(), "ShutdownOrdered"));

        QtDotNet::call<void, bool>(programTypeName(), "set_KeepRunning", false);

        const auto finalizeResult = finalizeThreaded(3000);
        QCOMPARE(finalizeResult, FinalizeResult::Ok);
        QVERIFY(dotNetExited);
        QVERIFY(!dotNetHost->isLoaded());
    }

    void cleanupTestCase()
    {
        if (dotNetHost && dotNetHost->isLoaded()) {
            if (dotnetThread && !dotNetExited)
                std::ignore = finalizeThreaded(3000);
            else
                QtTestSetupBase::unloadHost();
        }
    }
};

QTEST_MAIN_WITH_DOTNET_SETUP(Test_HostLifecycle)
#include "main.moc"
