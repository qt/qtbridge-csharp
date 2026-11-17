// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR LGPL-3.0-only

#pragma once

#include "qdotnetexception.h"
#include "qdotnetobject.h"
#include "qdotnetsafemethod.h"
#include "qdotnettype.h"

#include <QAbstractItemModel>
#include <QDebug>
#include <QMetaObject>
#include <QThread>

#include <atomic>
#include <memory>

// Keeps a list model in step with an observable .NET collection. The collection raises its
// change events on the thread that changes it. The managed mirror (Qt.DotNet.CollectionMirror)
// stores each event as a change with its items. apply() replays the stored changes in order on
// the thread of the model. The model reads its rows only from the mirror, never from the
// collection. The contract for the writers of the collection is on the managed class.
class QDotNetCollectionSync
{
public:
    using CountChanged = void (*)(QAbstractItemModel *);

    // Changes applied in one pass of the event loop; the rest follow in the next pass.
    static constexpr int MaxChangesPerPass = 256;

    // Copies the collection into the mirror. Call on the thread of the model. Throws
    // QDotNetException if the mirror cannot be created or bound.
    QDotNetCollectionSync(QAbstractItemModel *model, const QDotNetObject &collection,
        CountChanged countChanged)
        : m_model(model), m_countChanged(countChanged)
    {
        static QDotNetSafeMethod<QDotNetObject, QDotNetObject> create = nullptr;
        m_mirror = QDotNetType::staticMethod(
            QStringLiteral("Qt.DotNet.CollectionMirror, Qt.DotNet.Adapter"),
            QStringLiteral("Create"), create).invoke(nullptr, collection);
        try {
            m_handler = std::make_unique<Handler>(&m_mirror, this);
            m_mirror.method(QStringLiteral("Bind"), m_fnBind).invoke(m_mirror);
            m_count = m_mirror.method(QStringLiteral("get_Count"), m_fnCount).invoke(m_mirror);
        } catch (const QDotNetException &) {
            // The destructor does not run. The mirror subscribes to the collection, which
            // would keep it alive.
            m_handler.reset();
            dispose();
            throw;
        }
    }

    ~QDotNetCollectionSync()
    {
        // Waits for a change event in progress on another thread; none starts after it.
        // Only then the state that such an event reads may change.
        m_handler.reset();
        m_alive.reset();
        dispose();
    }

    QDotNetCollectionSync(const QDotNetCollectionSync &) = delete;
    QDotNetCollectionSync &operator=(const QDotNetCollectionSync &) = delete;

    void setModel(QAbstractItemModel *model)
    {
        m_model.store(model);
        // A call queued for the previous model object is dropped with that object.
        if (m_scheduled.exchange(false))
            schedule();
    }

    // Rows are read from this object with get_Item(int).
    const QDotNetObject &mirror() const { return m_mirror; }

    // The row count of the mirror, without a call into .NET.
    int count() const { return m_count; }

    // Applies up to MaxChangesPerPass stored changes to the mirror and the model, and queues
    // another pass if changes are left.
    void apply()
    {
        m_scheduled.store(false);
        // A change raised while a signal of this loop is delivered waits for the loop.
        if (m_applying)
            return;
        m_applying = true;
        // A slot of a model signal can delete the model, and this object with it.
        const std::weak_ptr<int> alive = m_alive;
        bool more = false;
        try {
            for (int applied = 0;; ++applied) {
                if (applied == MaxChangesPerPass) {
                    more = true;
                    break;
                }
                const Step step = applyNext(alive);
                if (step == Gone)
                    return;
                if (step == Empty)
                    break;
            }
        } catch (const QDotNetException &e) {
            qWarning() << e.toString();
        }
        m_applying = false;
        if (more)
            schedule();
    }

private:
    // Values of Qt.DotNet.CollectionMirror.Change
    enum Change { None = 0, Insert = 1, Remove = 2, Replace = 3, Move = 4, Reset = 5 };
    enum Step { Applied, Empty, Gone };

    // QAbstractItemModel declares these protected.
    struct Access : QAbstractItemModel
    {
        using QAbstractItemModel::beginInsertRows;
        using QAbstractItemModel::endInsertRows;
        using QAbstractItemModel::beginRemoveRows;
        using QAbstractItemModel::endRemoveRows;
        using QAbstractItemModel::beginMoveRows;
        using QAbstractItemModel::endMoveRows;
        using QAbstractItemModel::beginResetModel;
        using QAbstractItemModel::endResetModel;
    };

    struct Handler : QDotNetEventHandlerHelper<QDotNetCollectionSync>
    {
        Handler(QDotNetObject *mirror, QDotNetCollectionSync *sync)
            : QDotNetEventHandlerHelper<QDotNetCollectionSync>(QStringLiteral("Changed"), mirror,
                sync)
        { }

        void handleEvent(const QString &, QDotNetObject &, QDotNetObject &) override
        {
            d->changed();
        }
    };

    void dispose()
    {
        try {
            if (m_mirror.isValid())
                m_mirror.method(QStringLiteral("Dispose"), m_fnDispose).invoke(m_mirror);
        } catch (const QDotNetException &e) {
            qWarning() << e.toString();
        }
    }

    // Runs on the thread that changed the collection.
    void changed()
    {
        if (QThread::currentThread() == m_model.load()->thread())
            apply();
        else
            schedule();
    }

    void schedule()
    {
        if (m_scheduled.exchange(true))
            return;
        QMetaObject::invokeMethod(m_model.load(), [this, alive = std::weak_ptr<int>(m_alive)] {
            if (!alive.expired())
                apply();
        }, Qt::QueuedConnection);
    }

    // Applies the change taken from the mirror between the begin and end calls of the model.
    // Every call that emits a model signal can run application code that deletes this object;
    // the lifetime is checked right after each.
    Step applyNext(const std::weak_ptr<int> &alive)
    {
        const int change = m_mirror.method(QStringLiteral("Next"), m_fnNext).invoke(m_mirror);
        if (change == None)
            return Empty;
        const int first = m_mirror.method(QStringLiteral("get_First"), m_fnFirst)
            .invoke(m_mirror);
        const int length = m_mirror.method(QStringLiteral("get_Length"), m_fnLength)
            .invoke(m_mirror);
        // While the model shows no rows after a failed repair, the rows that a change refers
        // to are unknown. Only a reset brings them back. The mirror sends one with the next
        // change once it is invalidated, so a failed invalidation is retried here.
        if (m_awaitingSnapshot && change != Reset) {
            if (!m_invalidated)
                invalidate();
            return Applied;
        }
        const auto gone = [&alive] { return alive.expired(); };
        bool committed = true;
        const auto commit = [&] { committed = this->commit(change, length); };
        QAbstractItemModel *model = m_model.load();
        const QModelIndex root;
        switch (change) {
        case Insert:
            (model->*(&Access::beginInsertRows))(root, first, first + length - 1);
            if (gone())
                return Gone;
            commit();
            (model->*(&Access::endInsertRows))();
            if (gone())
                return Gone;
            break;
        case Remove:
            (model->*(&Access::beginRemoveRows))(root, first, first + length - 1);
            if (gone())
                return Gone;
            commit();
            (model->*(&Access::endRemoveRows))();
            if (gone())
                return Gone;
            break;
        case Replace:
            commit();
            Q_EMIT model->dataChanged(model->index(first, 0),
                model->index(first + length - 1, 0));
            if (gone())
                return Gone;
            return committed ? Applied : repair(alive);
        case Move: {
            const int target = m_mirror.method(QStringLiteral("get_Target"), m_fnTarget)
                .invoke(m_mirror);
            // Qt expects the destination as it was before the move, so a block that moves
            // down lands behind the items it passes.
            const int destination = target > first ? target + length : target;
            const bool moving = (model->*(&Access::beginMoveRows))(root, first,
                first + length - 1, root, destination);
            if (gone())
                return Gone;
            if (!moving)
                return resetModel(alive, change, length);
            commit();
            (model->*(&Access::endMoveRows))();
            if (gone())
                return Gone;
            return committed ? Applied : repair(alive);
        }
        default:
            return resetModel(alive, change, length);
        }
        if (!committed)
            return repair(alive);
        m_countChanged(model);
        return gone() ? Gone : Applied;
    }

    // Applies the change taken from the mirror to it and to the row count, which changes here
    // only. Once a begin call has run, its end call must follow, so a failed commit does not
    // throw. It returns false, and the caller resets the model to the mirror, see repair().
    bool commit(int change, int length)
    {
        try {
            m_mirror.method(QStringLiteral("Commit"), m_fnCommit).invoke(m_mirror);
        } catch (const QDotNetException &e) {
            qWarning() << e.toString();
            return false;
        }
        switch (change) {
        case Insert:
            m_count += length;
            break;
        case Remove:
            m_count -= length;
            break;
        case Reset:
            // A reset puts exactly the rows of its snapshot into the mirror.
            m_count = length;
            m_awaitingSnapshot = false;
            break;
        default:
            break;
        }
        return true;
    }

    // Takes the row count from the mirror after a failed commit, which is rare. Returns false
    // if the mirror cannot tell it either.
    bool readCount()
    {
        try {
            m_count = m_mirror.method(QStringLiteral("get_Count"), m_fnCount).invoke(m_mirror);
            return true;
        } catch (const QDotNetException &e) {
            qWarning() << e.toString();
            return false;
        }
    }

    // Resets the model to the rows of the mirror. Unless change is None, the change taken from
    // the mirror is applied to it first.
    Step resetModel(const std::weak_ptr<int> &alive, int change, int length)
    {
        QAbstractItemModel *model = m_model.load();
        (model->*(&Access::beginResetModel))();
        if (alive.expired())
            return Gone;
        const bool committed = change == None || commit(change, length);
        // Without a known count the model shows no rows, rather than rows that the mirror may
        // not have, until a committed reset brings a snapshot of the collection and sets the
        // count again; see applyNext(). Reading the count does not end that state.
        if ((change == None || !committed) && (m_awaitingSnapshot || !readCount())) {
            m_count = 0;
            m_awaitingSnapshot = true;
        }
        (model->*(&Access::endResetModel))();
        if (alive.expired())
            return Gone;
        if (!committed)
            invalidate();
        m_countChanged(model);
        return alive.expired() ? Gone : Applied;
    }

    // A change could not be applied to the mirror, so the model announced rows that the mirror
    // does not have. Show the rows of the mirror, and let the next change event replace them
    // with a copy of the collection.
    Step repair(const std::weak_ptr<int> &alive)
    {
        invalidate();
        return resetModel(alive, None, 0);
    }

    // Makes the mirror drop its stored changes and send a reset with the next change event.
    void invalidate()
    {
        try {
            m_mirror.method(QStringLiteral("Invalidate"), m_fnInvalidate).invoke(m_mirror);
            m_invalidated = true;
        } catch (const QDotNetException &e) {
            qWarning() << e.toString();
            m_invalidated = false;
        }
    }

    std::atomic<QAbstractItemModel *> m_model;
    CountChanged m_countChanged;
    QDotNetObject m_mirror = nullptr;
    std::unique_ptr<Handler> m_handler;
    // Expires with this object; queued calls and running loops check it.
    std::shared_ptr<int> m_alive = std::make_shared<int>(0);
    // True while a call of apply() is queued for the thread of the model.
    std::atomic<bool> m_scheduled = false;
    bool m_applying = false;
    // The count that the model announced last, as Qt requires: it changes only where a change
    // is committed to the mirror or the model is reset, on the thread of the model.
    int m_count = 0;
    // Set when the count could not be taken from the mirror, see resetModel(). Only a
    // committed reset clears it.
    bool m_awaitingSnapshot = false;
    // False after the last invalidation of the mirror failed, see applyNext().
    bool m_invalidated = true;
    QDotNetSafeMethod<void> m_fnBind = nullptr;
    QDotNetSafeMethod<void> m_fnDispose = nullptr;
    QDotNetSafeMethod<void> m_fnInvalidate = nullptr;
    QDotNetSafeMethod<qint32> m_fnCount = nullptr;
    QDotNetSafeMethod<qint32> m_fnNext = nullptr;
    QDotNetSafeMethod<qint32> m_fnFirst = nullptr;
    QDotNetSafeMethod<qint32> m_fnTarget = nullptr;
    QDotNetSafeMethod<qint32> m_fnLength = nullptr;
    QDotNetSafeMethod<void> m_fnCommit = nullptr;
};
