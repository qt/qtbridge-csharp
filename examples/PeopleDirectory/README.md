# People Directory

A people directory that loads users from a REST service and shows a list and a details view. The
view models and services live in `Core`, the Qt Quick UI in `App.Qml`.

## `Core`

Library without UI dependencies: models, data access, view models, navigation, dependency
injection, and the `IHost` that owns them.

## `App.Qml`

Qt Quick frontend. C# passes the root view model to QML using `IQmlLoadArgs` and `Qml.Load`. The
window uses `getType()` to select the view for the current view model.

## Build and run

`App.Qml` references `Core`, so building it builds both:

```bash
dotnet run --project App.Qml/App.Qml.csproj -c Release
```
