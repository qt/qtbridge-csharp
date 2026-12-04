# MVVM in C#: What Changes When You Switch UI Frameworks?

<p style="text-align: right">
  <a class="btn btn-primary" href="https://github.com/qt/qtbridge-csharp/tree/dev/docs/samples/PeopleDirectory">Browse the source</a>
  <a class="btn btn-outline-secondary" href="../downloads/PeopleDirectory.zip" download>Download the example (.zip)</a>
</p>

Summary of the [blog post](https://www.qt.io/blog/mvvm-csharp-when-you-switch-ui-frameworks) by
Miguel Costa, published on 2026-11-26.

The post takes an MVVM application with a WPF frontend and adds a Qt Quick frontend next to it.
Models, view models, services and dependency injection stay in one library, `Core`, which both
frontends share without changes. Only the view layer and the application startup differ.

The example is frozen at the state of the post. It contains the WPF frontend and therefore builds
on Windows only. The maintained version without WPF is in
[examples/PeopleDirectory](https://github.com/qt/qtbridge-csharp/tree/dev/examples/PeopleDirectory).

## Project layout

| Project | Content |
|---------|---------|
| `Core` | Models, data access, view models, navigation, dependency injection, `IHost` |
| `App.Wpf` | WPF windows, views, styles and converters |
| `App.Qml` | Qt Quick views and the `Main` method that loads them |

## Startup and shutdown

The WPF frontend starts the host in the `Startup` event of the `Application` and stops it in
`Exit`. The Qt Quick frontend does the same in `Main`: it starts the host, passes the root view
model to QML with `Qml.Load`, and blocks in `Qml.WaitForExit` until the window closes.

```csharp
public sealed class MainWindowArgs : IQmlLoadArgs
{
    public static string Module => "Views";
    public static string Name => "MainWindow";
    public MainViewModel ViewModel { get; set; }
}

internal static async Task Main(string[] args)
{
    applicationHost = ApplicationHost.Create(args);
    await applicationHost.StartAsync();

    var mainViewModel = applicationHost.Services.GetRequiredService<MainViewModel>();
    Qml.Load(new MainWindowArgs() { ViewModel = mainViewModel });
    await mainViewModel.InitializeAsync();

    Qml.WaitForExit();
    // Stop and dispose the host
}
```

## Selecting the view for a view model

`MainViewModel.Current` holds the view model of the page to show. In WPF, a `ContentControl` picks
the view through `DataTemplate`s in a resource dictionary. In QML, a `StackLayout` holds the views,
and its `currentIndex` is bound to the type of the current view model. The singleton
`ViewModelTypes` exposes the type names to QML, so the mapping stays in the main window:

```qml
currentIndex: switch (viewModel.current.getType()) {
    case ViewModelTypes.loadingViewModel: return loadingView.StackLayout.index
    case ViewModelTypes.usersViewModel: return usersView.StackLayout.index
    case ViewModelTypes.userDetailsViewModel: return userDetailsView.StackLayout.index
    default: return -1
}
```

## Collections and items

An `ObservableCollection` from a view model binds directly to the `model` of a `ListView`. The
`delegate` takes the place of the `DataTemplate`, and each item arrives as a required property.
Other differences shown in the example:

- A condition such as "show no items while loading" is a binding expression in QML instead of a
  value converter.
- A button calls a view model method, for example `viewModel.openDetails(item)`, instead of binding
  an `ICommand`.
- A styled control is a QML component that derives from the base control, such as `CardButton`,
  instead of a style with setters in a resource dictionary.

## Build and run

The example targets .NET 8 and restores Qt Bridge for C# from NuGet. Open `PeopleDirectory.slnx`
in Visual Studio, or run a frontend with the .NET CLI:

```bash
dotnet run --project App.Qml/App.Qml.csproj
dotnet run --project App.Wpf/App.Wpf.csproj
```
