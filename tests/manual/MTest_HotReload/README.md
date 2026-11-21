<!--
// Copyright (C) 2026 The Qt Company Ltd.
// SPDX-License-Identifier: LicenseRef-Qt-Commercial OR GFDL-1.3-no-invariants-only
-->

# MTest_HotReload

Tests C# Hot Reload and the adapter's method lookup cache in a running Qt Bridge app.

## Visual Studio

1. Open `qtbridge-csharp.sln` and select **Debug / Any CPU**.
2. Set `MTest_HotReload` as the startup project and build it explicitly. It is excluded
   from the solution build.
3. Enable .NET Hot Reload in the debugger options and start with **F5**.
4. Check the initial values: Message `version 1`, both handler counts `0`, overload
   `Select(Object)`, cache `unchanged`.
5. Click **Change method text**, then press **Hot Reload** in Visual Studio.
   Expected: Message `version 2`, both handler counts `1`, cache `replaced`.
6. Click **Add string overload**, then press **Hot Reload** in Visual Studio.
   Expected: overload `Select(String)`, both handler counts `2`.
7. Close the app. The generated test source resets automatically. After stopping the
   debugger, rebuild the app before the next run.

The process id must stay the same throughout the test. If the expected values do not
appear, the test fails.

## Command line

From the repository root, with `QtDir` set to your Qt installation, run:

PowerShell / bash:

```sh
dotnet watch --project tests/manual/MTest_HotReload/MTest_HotReload.csproj --property:Platform=AnyCPU --property:Configuration=Debug --property:SolutionName=qtbridge-csharp --property:SolutionDir="$PWD/"
```

cmd:

```bat
dotnet watch --project tests/manual/MTest_HotReload/MTest_HotReload.csproj --property:Platform=AnyCPU --property:Configuration=Debug --property:SolutionName=qtbridge-csharp --property:SolutionDir="%CD%/"
```

This builds against the projects in the solution.

1. Check the initial values: Message `version 1`, both handler counts `0`, overload
   `Select(Object)`, cache `unchanged`.
2. Open the generated `tests/manual/MTest_HotReload/HotReloadSubject.cs`.
3. Change `"version 1"` to `"version 2"` and save. `dotnet watch` applies the edit.
   Expected: Message `version 2`, both handler counts `1`, cache `replaced`.
4. Add the following overload inside `Choice` and save:

   ```csharp
   public static int Select(string value) => 2;
   ```

   Expected: overload `Select(String)`, both handler counts `2`.
5. Close the app and stop `dotnet watch`. The generated test source resets automatically.
   After a crash or forced stop, the next build resets it.

The process id must stay the same throughout the test. If the expected values do not
appear, the test fails.
