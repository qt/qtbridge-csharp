// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR BSD-3-Clause

using Microsoft.Extensions.DependencyInjection;
using PeopleDirectory.Core.Hosting;
using PeopleDirectory.Core.ViewModels;
using Qt.Quick;
using Qt.Threading;

// Not used in QML; keeps these types and their dependencies out of the generated code.
[assembly: Qt.IgnoreType(typeof(Guid), typeof(Task<>), typeof(CancellationToken))]

namespace PeopleDirectory;

public sealed class MainWindowArgs : IQmlLoadArgs
{
    public static string Module => "Views";
    public static string Name => "MainWindow";
    public MainViewModel ViewModel { get; set; }
}

[QmlElement(Singleton = true)]
public sealed class ViewModelTypes
{
    public string LoadingViewModel => typeof(LoadingViewModel).ToString();
    public string UsersViewModel => typeof(UsersViewModel).ToString();
    public string UserDetailsViewModel => typeof(UserDetailsViewModel).ToString();
}

internal static class Program
{
    internal static async Task Main(string[] args)
    {
        await using var applicationHost = ApplicationHost.Create(args);
        await applicationHost.StartAsync();

        var mainViewModel = applicationHost.Services.GetRequiredService<MainViewModel>();

        Qml.Load(new MainWindowArgs()
        {
            ViewModel = mainViewModel
        });

        try {
            // Main does not run on the UI thread. Started there, InitializeAsync also
            // continues there after each await.
            await Dispatcher.UIThread.InvokeAsync(() => mainViewModel.InitializeAsync());
        } catch (OperationCanceledException) {
            // The window was closed before loading finished.
        }

        Qml.WaitForExit();

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await applicationHost.StopAsync(timeout.Token);
    }
}
