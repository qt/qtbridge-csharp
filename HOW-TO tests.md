# Test settings

> Copyright (C) 2026 The Qt Company Ltd.
> SPDX-License-Identifier: LicenseRef-Qt-Commercial OR GFDL-1.3-no-invariants-only

The integration tests in `tests/Test_Qt.Bridge.Project` build and run small apps against the bridge.
A few settings change what they build and how they run the apps. The other test projects have no
settings.

## Settings

| Property | Default | Effect |
|---|---|---|
| `TestBinaryLog` | `true` | Writes an MSBuild binary log for each build of a test app. Tests that read the log write it in any case. |
| `TestBuildExamples` | `true` | Builds the examples in `Test_Examples`. If `false`, these tests are inconclusive. |
| `TestRunInboundMemoryLeak` | `true` | Runs the slow memory leak test of QTBRIDGES-330. If `false`, it is inconclusive. |
| `TestSoftwareRenderer` | `false` | Runs the test apps with `QSG_RHI_PREFER_SOFTWARE_RENDERER=1`, which selects a software rasterizer (WARP on Windows). For machines whose GPU renders no frames while the session is locked and the display is off; QML tests then time out. |

The settings are MSBuild properties. The build of the test project stores them in the test assembly,
so they apply from the next build on; `dotnet test --no-build` keeps the values of the last build.

### TestSettings.props

For settings that stay on a machine, create `TestSettings.props` in the root of the repository. Git
ignores the file. Example with every setting changed from its default:

```xml
<!-- Local test settings, read by Test_Qt.Bridge.Project. Not checked in. -->
<Project>
  <PropertyGroup>
    <!-- Write an MSBuild binary log for the test project builds (default: true). -->
    <TestBinaryLog>false</TestBinaryLog>

    <!-- Build the examples as part of the tests (default: true). -->
    <TestBuildExamples>false</TestBuildExamples>

    <!-- Run the slow inbound memory leak test of QTBRIDGES-330 (default: true). -->
    <TestRunInboundMemoryLeak>false</TestRunInboundMemoryLeak>

    <!-- Run the test apps with QSG_RHI_PREFER_SOFTWARE_RENDERER=1, e.g. for a GPU that
         renders no frames while Windows is locked (default: false). -->
    <TestSoftwareRenderer>true</TestSoftwareRenderer>
  </PropertyGroup>
</Project>
```

### Command line

For a single build, pass a setting with `-p`. It overrides `TestSettings.props`:

```
dotnet test tests/Test_Qt.Bridge.Project/Test_Qt.Bridge.Project.csproj -p:Platform=AnyCPU -p:TestBuildExamples=false
```

## Environment variables

| Variable | Effect |
|---|---|
| `QtDir` | The Qt installation the test apps build against. On Windows, a `QtDir` of the user or the machine replaces the value of the process when the tests start. |
| `QTBRIDGE_TEST_ROOT` | The directory for the temporary test projects; the tests create `qtbridge-csharp-tests` in it. Default: the system temp directory. The path must not contain spaces. A short path avoids errors from paths longer than 260 characters on Windows. |

PowerShell:

```powershell
$env:QtDir = 'C:\Qt\6.12.0\msvc2022_arm64'
$env:QTBRIDGE_TEST_ROOT = 'C:\testroot'
```

cmd:

```bat
set QtDir=C:\Qt\6.12.0\msvc2022_arm64
set QTBRIDGE_TEST_ROOT=C:\testroot
```

bash:

```bash
export QtDir=$HOME/Qt/6.12.0/gcc_64
export QTBRIDGE_TEST_ROOT=/tmp
```
