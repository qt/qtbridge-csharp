// Copyright (C) 2025 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR LGPL-3.0-only

using System.Reflection;

namespace Qt.Bridge.CodeGeneration.Rules.SourceCode.Models
{
    using Extensions;
    using static Placeholders;
    using static Traits;

    /// <summary>
    /// Exports observable lists (ObservableCollection&lt;T&gt;,
    /// ReadOnlyObservableCollection&lt;T&gt; and other lists that implement
    /// INotifyCollectionChanged) as a QAbstractListModel through QDotNetCollectionSync.
    /// </summary>
    public sealed class GenerateObservableAsModel : GenerateListAsModel
    {
        public override int Priority => base.Priority + 2;

        public override bool Matches(MemberInfo src)
            => src is Type t && t.IsObservableList(out _)
            && t.ExportAsSourceCode();

        public override Result Execute(MemberInfo src)
        {
            if (!StatusFile.CheckIn(src, nameof(GenerateObservableAsModel)))
                return Ok;

            if (src is not Type type || !type.IsObservableList(out _))
                return Error();

            // force includes, base class, rowCount/data/roleNames
            var baseResult = base.Execute(src);
            if (!baseResult.Succeeded)
                return baseResult;

            if (type.GetPlaceholder(PrivateIncludes) is not { } privateIncludes)
                return Error();
            privateIncludes += "#include <qdotnetcollectionsync.h>";
            privateIncludes += "#include <QMetaMethod>";
            privateIncludes += "#include <QPointer>";
            privateIncludes += "#include <QThread>";

            // The type of the rows, as the generated item getter of the collection returns it.
            type.IsList(out var itemType);
            (itemType, _) = ResolveListLike(type, itemType);
            var itemResult = !itemType.IsObject() ? "result"
                : itemType.Is<object>() ? "QDotNetConvert::toVariant(result, q)"
                : "QDotNetConvert::moveToHeap(result, q)";

            if (type.GetPlaceholder(PrivateMemberDeclarations) is not { } privateMembers)
                return Error();
            privateMembers += $@"
std::unique_ptr<QDotNetCollectionSync> sync;
bool syncFailed = false;
mutable QDotNetSafeMethod<{itemType.MFn(Ns | Name)}, qint32> fnMirrorItem = nullptr;
QDotNetCollectionSync *collectionSync();
int mirrorCount();
{itemType.MFn(Ns | Name | Arg)} mirrorItem(qint32 row);";

            // Until rows are read, only the count has readers. It follows the events of the
            // collection; afterwards QDotNetCollectionSync reports it with the rows.
            if (type.GetPlaceholder(Initializer) is not { } initializer)
                return Error();
            initializer += $@"
QObject::connect(q, &{type.MFn(Ns | Name)}::collectionChanged, q, [q, d] {{
    if (d->sync)
        return;
    // A link that failed is tried again on a change, not on every read; the reset makes views
    // read the rows of the new link. The flag is cleared first, so that a change of the
    // collection in a slot of modelAboutToBeReset does not start a second reset. A slot of the
    // reset signals may delete the model.
    if (d->syncFailed) {{
        const QPointer<QObject> alive = q;
        d->syncFailed = false;
        q->beginResetModel();
        if (!alive)
            return;
        d->collectionSync();
        q->endResetModel();
        if (!alive)
            return;
    }}
    Q_EMIT q->countChanged();
}});
";

            if (type.GetPlaceholder(EventSubscribers) is not { } subscribers)
                return Error();
            // Qt calls connectNotify() on the thread that connects, which need not be the thread
            // of the model.
            subscribers += @"
if (signal.enclosingMetaObject() == &QAbstractItemModel::staticMetaObject) {
    if (QThread::currentThread() == thread())
        d->collectionSync();
    else
        QMetaObject::invokeMethod(this, [this] { d->collectionSync(); }, Qt::QueuedConnection);
}";

            if (type.GetPlaceholder(MethodsImplementation) is not { } methodsImplementation)
                return Error();
            methodsImplementation += $@"
// The link to the collection, created on the thread of the model when rows or row signals
// are first used. Null if it cannot be created.
QDotNetCollectionSync *{type.MFn(Ns | Name | Private)}::collectionSync()
{{
    if (!sync && !syncFailed && q->isValid() && QThread::currentThread() == q->thread()) {{
        try {{
            sync = std::make_unique<QDotNetCollectionSync>(q, *q,
                [](QAbstractItemModel *model) {{
                    Q_EMIT static_cast<{type.MFn(Ns | Name)} *>(model)->countChanged();
                }});
        }} catch (const QDotNetException &e) {{
            qWarning() << e.toString();
            syncFailed = true;
        }}
    }}
    return sync.get();
}}

int {type.MFn(Ns | Name | Private)}::mirrorCount()
{{
    auto *link = collectionSync();
    return link ? link->count() : 0;
}}

{itemType.MFn(Ns | Name | Arg)} {type.MFn(Ns | Name | Private)}::mirrorItem(qint32 row)
{{ try {{
    auto *link = collectionSync();
    if (!link)
        return {{}};
    const QDotNetObject &mirror = link->mirror();
    auto result = mirror.method(QStringLiteral(""get_Item""), fnMirrorItem).invoke(mirror, row);
    return {itemResult};
}} catch (const QDotNetException &e) {{
    qWarning() << e.toString();
    return {{}};
}} }}
{Blank}";
            return Ok;
        }
    }
}
