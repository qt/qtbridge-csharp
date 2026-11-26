# C# and QML

A Qt Bridge for C# application has two halves with different jobs: C# holds your application
logic, and QML describes the user interface. Understanding how they connect makes the rest of the
bridge predictable.

## Two languages, two jobs

A Qt Bridge for C# application has two halves that each do a different job:

* **C#** holds your application logic: state, data, rules, and the kind of code you already write in
  any .NET application.
* **QML** describes the user interface: what is on screen, how it is laid out, and how it responds
  to input and animation. **Qt Quick** is the engine that renders that interface.

You keep writing application logic the way you already do in C#. QML takes over the part that is
usually the most tedious to hand-code: describing and animating a UI. The bridge is the connective
layer that lets values, objects, and collections in your C# code show up and update inside the QML
side.

## How your C# becomes visible to QML

Qt Bridge for C# exposes selected C# types, objects, properties, methods, and models to QML. By
default, your project's public types are visible; attributes such as
[`[Qt.Ignore]`](api/Qt.IgnoreAttribute.yml) and [`[Qt.Include]`](api/Qt.IncludeAttribute.yml) let you
fine-tune exactly what QML can see. The first build produces the bridge information and native
support needed by the QML side, so this surface is ready by the time your app runs &mdash; you do
not write any of that glue yourself.

By default, the bridge generates C++ wrappers for exported types. See
[Metadata-based Exports (Experimental)](metadata-based-exports.md) to learn how to select the
export mode for a project or individual types and when you can build without C++ compilation.

Once a C# type is exposed, you can use it directly in QML: write its name with curly braces to
create an instance, then read or set its properties and call its methods &mdash; the same way you
would use one of QML's own built-in items, such as
[`Text`](https://doc.qt.io/qt-6/qml-qtquick-text.html) or
[`Button`](https://doc.qt.io/qt-6/qml-qtquick-controls-button.html), in the example below.

```csharp
public class Counter
{
    public int Value { get; set; }

    public void Increment() => Value++;
}
```

```qml
Counter {
    id: counter
}

Text {
    text: "Value: " + counter.value
}

Button {
    text: "Increment"
    onClicked: counter.increment()
}
```

Notice that QML uses `camelCase` for the members that C# exposes as `PascalCase`. This follows QML's
own naming convention, so the type feels native on the QML side.

## Identify the runtime .NET type from QML

Use `getType()` on a bridged .NET object to read its runtime type name as a string. The helper is
available with both source-code and metadata-based exports:

```qml
console.log(viewModel.getType()) // For example: "MyApp.CustomerViewModel"
```

A typical use is choosing a view for a view model. C# creates the view models and passes a root
view model to QML through [`IQmlLoadArgs`](api/Qt.Quick.IQmlLoadArgs.yml) and
[`Qml.Load(...)`](api/Qt.Quick.Qml.yml). These arguments initialize the QML component once.
Subsequent view-model changes reach QML through
[property-change notifications](#keeping-the-ui-in-sync-properties-and-notifications).

When a property exposes different view models during navigation, QML can use their runtime type
names to select a view:

```qml
function viewSource(viewModel) {
    if (!viewModel)
        return ""

    switch (viewModel.getType()) {
    case "MyApp.CustomerViewModel":
        return "CustomerView.qml"
    case "MyApp.OrderViewModel":
        return "OrderView.qml"
    default:
        return ""
    }
}
```

A `Loader` or view factory can use this URL. The application controls the mapping, loads the view
and passes the view model to it. Keep the mapping in sync when C# type names or namespaces change.

## Keeping the UI in sync: properties and notifications

A plain property like `Value` above is read once. If your C# code changes it later and you want the
UI to update automatically, implement
[`INotifyPropertyChanged`](https://learn.microsoft.com/en-us/dotnet/api/system.componentmodel.inotifypropertychanged).
QML treats a notifying property as a binding source: whenever your code raises the change
notification, every binding that depends on that property re-evaluates.

This is the familiar MVVM binding pattern &mdash; the difference is that the binding target is now
a QML item.

## Exposing collections and data as models

QML views such as [`ListView`](https://doc.qt.io/qt-6/qml-qtquick-listview.html) and
[`TableView`](https://doc.qt.io/qt-6/qml-qtquick-tableview.html), as well as simpler model-driven
items like [`Repeater`](https://doc.qt.io/qt-6/qml-qtquick-repeater.html), all expect a model to
iterate over. You have two ways to provide one:

* **Use an existing .NET collection.** Static collections and observable collections such as
  [`ObservableCollection<T>`](https://learn.microsoft.com/en-us/dotnet/api/system.collections.objectmodel.observablecollection-1)
  can be exposed directly as models. This is often enough when your data is a straightforward list
  that QML mostly needs to display.
* **Derive from a model base type.** When you need full control over how items are counted,
  fetched, edited, or grouped &mdash; for example paging, lazy loading, or hierarchical data &mdash;
  derive from [`ListModel<T>`](api/Qt.Bridge.Models.ListModel-1.yml),
  [`TableModel<T>`](api/Qt.Bridge.Models.TableModel-1.yml), or
  [`Model`](api/Qt.Bridge.Models.Model.yml) and implement the item-count and item-lookup members
  yourself.

A small list model looks like the C# you already write, with a couple of bridge-aware notification
calls around the parts that change:

```csharp
public class NameList : ListModel<string>
{
    private List<string> Names { get; } = new();

    public void Add(string name)
    {
        BeginInsertItems(Names.Count, Names.Count);
        Names.Add(name);
        EndInsertItems();
    }

    protected override string Data(int index) => Names[index];
    protected override int ItemCount() => Names.Count;
}
```

```qml
NameList {
    id: names
}

ListView {
    model: names
    delegate: Text {
        required property string item
        text: item
    }
}
```

[`BeginInsertItems`](api/Qt.Bridge.Models.ListModel-1.yml)/[`EndInsertItems`](api/Qt.Bridge.Models.ListModel-1.yml)
and the other `Begin`/`End` pairs on the model base types bracket a structural change &mdash; an
insert, removal, move, or reset. Calling them tells QML's views exactly which items are about to
appear, disappear, or move, so the view can update just those items instead of redrawing everything.

## Choosing between built-in support and a custom model

Start with a plain collection or an
[`ObservableCollection<T>`](https://learn.microsoft.com/en-us/dotnet/api/system.collections.objectmodel.observablecollection-1).
Reach for a custom model only once you
need behavior the built-in support does not offer, such as paging, custom sorting, or item editing.
Moving from one to the other later is a localized change: the QML side keeps binding to a model the
same way.

## Threads: change UI data on the UI thread

QML reads properties, collections and models on the *UI thread*, the thread that runs the Qt event
loop. Nothing stops it from reading while another thread changes the same data. Change what QML
shows on the UI thread, and use [`Dispatcher.UIThread`](api/Qt.Threading.Dispatcher.yml), in
`Qt.Threading`, to get there from any other thread. The exception is an `ObservableCollection<T>`,
which [any thread can change](#change-an-observablecollection-from-any-thread).

`Main` is **not** the UI thread. The bridge runs the Qt event loop on a thread of its own, and
`Main` continues on another thread, typically blocked in `Qml.WaitForExit()`. This differs from
the familiar .NET desktop frameworks, where `Main` becomes the UI thread, and from a Qt C++
application, where `main()` creates `QGuiApplication` and runs its event loop. Background tasks,
thread-pool timers and `Task.Run` run on other threads too. Methods and property setters that QML
calls run on the UI thread.

### Coming from other .NET UI frameworks or from Qt

If you have used a dispatcher in another .NET UI framework, you will find the same operation names.
If you come from Qt, the last column lists the closest Qt mechanisms:

| `Dispatcher.UIThread` | Other .NET UI frameworks (WPF, Avalonia) | Qt C++ |
| --- | --- | --- |
| `CheckAccess()` | `CheckAccess()` | `QThread::currentThread() == qApp->thread()` |
| `VerifyAccess()` | `VerifyAccess()` | the same test, throwing when it fails |
| `Post(action)` | `BeginInvoke` or `Post` | `QMetaObject::invokeMethod(obj, fn, Qt::QueuedConnection)` |
| `Invoke(action)` | `Invoke` | `QMetaObject::invokeMethod(obj, fn, Qt::BlockingQueuedConnection)` |
| `InvokeAsync(action)` | `InvokeAsync` | a queued call whose completion arrives as a `Task` |

[`BindingOperations.EnableCollectionSynchronization`](#change-an-observablecollection-from-any-thread)
has the same name as in other .NET UI frameworks; Qt has no counterpart.

Model notifications follow the rules of
[`QAbstractItemModel`](https://doc.qt.io/qt-6/qabstractitemmodel.html): `BeginInsertItems` and
`EndInsertItems` correspond to `beginInsertRows()` and `endInsertRows()`, and the data and its
notifications change together on the thread of the model.

### Load on a worker, apply on the UI thread

Do slow work, such as reading files or calling a service, on a worker, and hand the result to the UI
thread. A property that QML binds raises `PropertyChanged` there:

```csharp
using Qt.Threading;

public class LibraryStatus : INotifyPropertyChanged
{
    public int BookCount { get => bookCount; set { bookCount = value; OnPropertyChanged(); } }

    // Called from a timer or a background service, not from QML
    public async Task RefreshAsync()
    {
        var count = await Task.Run(CountBooksOnDisk);
        await Dispatcher.UIThread.InvokeAsync(() => BookCount = count);
    }

    // bookCount, PropertyChanged and OnPropertyChanged() as usual
}
```

The bridge does not check the thread of a plain property. A change from another thread does not
throw, but QML can read a half-written value or miss the notification.

`Main` follows the same pattern when it polls between short waits:

```csharp
Qml.LoadFromRootModule("Main");
while (!Qml.WaitForExit(100)) {
    var reading = sensor.Read();    // on the thread of Main
    Dispatcher.UIThread.Post(() => state.Temperature = reading);
}
```

### Change an ObservableCollection from any thread

An `ObservableCollection<T>` that QML shows can be changed from any thread, for example from `Main`
or from a background task, without the dispatcher. The bridge records each change on the thread
that makes it and replays the changes on the UI thread, in order. The view reads its rows from a
copy that these changes update, never from the collection itself, so it can lag behind the
collection for a moment. Consecutive changes to one block of rows can reach the view as one change.
A `Reset` of the collection, as `Clear()` raises it, resets the view.

For Qt developers: a `QAbstractItemModel` must be changed on its own thread. The bridge does that
for the collection: it turns each `CollectionChanged` event into `beginInsertRows()` and
`endInsertRows()` and their counterparts on the UI thread.

The bridge copies the collection when QML starts to show it. A thread that changes the collection
at that moment must hold a lock that is registered for the collection, with the same call as in
.NET desktop frameworks:

```csharp
using Qt.Bridge.Models;

public class Feed
{
    private readonly object itemsLock = new();
    public ObservableCollection<string> Items { get; } = new();

    public Feed()
    {
        BindingOperations.EnableCollectionSynchronization(Items, itemsLock);
        Task.Run(() =>
        {
            foreach (var line in ReadLines()) {
                lock (itemsLock)
                    Items.Add(line);
            }
        });
    }
}
```

For the copy, the lock is not needed on the UI thread, nor in a thread that starts only after QML
shows the collection. In addition:

* Only one thread changes the collection at a time. Synchronize several writers yourself, as for
  any `ObservableCollection<T>`. If the UI thread and a worker both change it, the UI thread takes
  the same lock.
* If the view falls far behind, the writing thread waits in its change until the view catches up.
  Do not let the UI thread wait for that thread at the same time, for example in `Task.Wait()`.
  Once the QML engine has quit, the view no longer follows the collection and no writer waits.
* QML reads the properties of the items on the UI thread. A property of an item that another thread
  writes needs the dispatcher, as above.

A plain array or `List<T>` raises no change events. Change it only on the UI thread once QML shows
it, or assign a new list to the property.

### Change a custom model

A model derived from [`ListModel<T>`](api/Qt.Bridge.Models.ListModel-1.yml),
[`TableModel<T>`](api/Qt.Bridge.Models.TableModel-1.yml),
[`TreeModel<T>`](api/Qt.Bridge.Models.TreeModel-1.yml) or
[`Model`](api/Qt.Bridge.Models.Model.yml) throws `InvalidOperationException` when another thread
changes it while QML uses it. The built-in setters and the `Begin` methods check before they change
anything. In your own methods, call the protected `VerifyAccess()` first, before the backing data
changes:

```csharp
public class BookList : ListModel<Book>
{
    private readonly List<Book> books = new();

    public void Replace(IEnumerable<Book> replacement)
    {
        VerifyAccess();
        var items = replacement.ToList();   // enumerate before the reset begins
        BeginResetModel();
        try {
            books.Clear();
            books.AddRange(items);
        } finally {
            EndResetModel();
        }
    }

    // ItemCount() and Data(int) as usual
}
```

```csharp
var loaded = await Task.Run(ReadBooksFromDisk);
await Dispatcher.UIThread.InvokeAsync(() => bookList.Replace(loaded));
```

Do not `await` between a `Begin` call and its `End` call. A model that QML does not use yet can be
filled on any thread.

### Async code and the synchronization context

A method that QML calls starts on the UI thread, and code after an `await` continues there, as in
other .NET UI frameworks. The bridge does not export methods declared `async` to QML, so QML calls
a plain method that starts the async work. The model can be changed directly after the `await`:

```csharp
public void Refresh() => _ = RefreshAsync();          // QML calls this

private async Task RefreshAsync()
{
    var loaded = await Task.Run(ReadBooksFromDisk);   // the read runs on a worker
    bookList.Replace(loaded);                         // back on the UI thread
}
```

This works because the bridge sets
[`SynchronizationContext.Current`](https://learn.microsoft.com/en-us/dotnet/api/system.threading.synchronizationcontext)
on the UI thread to a context that posts to `Dispatcher.UIThread`, as .NET desktop frameworks do.
Everything in .NET that captures the current synchronization context therefore comes back to the UI
thread: `await`,
[`Progress<T>`](https://learn.microsoft.com/en-us/dotnet/api/system.progress-1) and
`TaskScheduler.FromCurrentSynchronizationContext()`.

`Progress<T>`, created on the UI thread, reports from a worker without any dispatcher call:

```csharp
public void Import(string folder) => _ = ImportAsync(folder);

private async Task ImportAsync(string folder)
{
    var progress = new Progress<int>(percent => ImportPercent = percent);
    await Task.Run(() => ImportFiles(folder, progress));   // calls progress.Report() on a worker
}
```

Code inside `Task.Run` runs on a worker, and code after `ConfigureAwait(false)` can continue on
one; use the dispatcher there.

Do not block the UI thread with `.Wait()` or `.Result` on a task whose work has to continue on the
UI thread: the UI thread waits for the task, and the task waits for the UI thread. An exception of
`async void` code started on the UI thread, such as an async lambda passed as an `Action`, is
written to the error output through the dispatcher; it does not end the application.

### Choose an operation

| Operation | Use it to |
| --- | --- |
| `InvokeAsync(action)` | Queue work and await its completion or exception. |
| `InvokeAsync(async () => ...)` | Run an async function on the UI thread and await all of it. |
| `Invoke(action)` | Run work and block until it is done. On the UI thread, it runs at once. |
| `Post(action)` | Queue work without waiting. An exception goes to the error output. |
| `CheckAccess()`, `VerifyAccess()` | Test, or require, that the caller is on the UI thread. |

Pass an async lambda to `InvokeAsync`, not to `Post`: `Post` takes an `Action` and cannot wait for
the task.

Code that runs on either thread can test with `CheckAccess()` and change the data directly when it
is already on the UI thread:

```csharp
public void ReportReady()
{
    if (Dispatcher.UIThread.CheckAccess())
        Status = "Ready";                                   // already on the UI thread
    else
        Dispatcher.UIThread.Post(() => Status = "Ready");   // on a worker: hand it over
}
```

`Invoke` makes the same test itself, but blocks a worker until the UI thread has run the action.

A dispatcher call from `Main` that comes before the Qt host has set up the UI thread waits for it,
as `Qml.Load()` does. In a process without a UI thread, such as a unit test, dispatcher calls run at
once on the calling thread, and `CheckAccess()` returns `true`.

### Shutdown

When the QML engine quits, work already queued still runs, and `Qml.WaitForExit()` returns only
after it. Resources that this work uses can be released once `WaitForExit()` returns. Work queued
later is dropped: `Post` does nothing, `InvokeAsync` returns a canceled task, and `Invoke` from
another thread throws `OperationCanceledException`. An async function started through
`InvokeAsync` that has not finished by then is canceled as well; this cancels the task, not the I/O
that the function started. Continuations of an `await` on the UI thread no longer run.

## Where to go from here

Now that you have the mental model, choose the next page based on what you want to do:

* See [Project Templates](templates-and-examples.md) for a hands-on starting point you can run
  and modify.
* See [Adding QML to Existing C# Projects](existing-csharp-projects.md) if you want to apply these
  ideas to a codebase you already have.
* See the [API Reference](api-reference.md) for the exact attributes, model base types, and helpers
  mentioned above.
