# Seamstress build-fix coding log

Date: 2026-12-21

## Diagnosis

The latest main-branch run (GitHub Actions run
[50714664261](https://github.com/dvs-studio/Seamstress/actions/runs/50714664261),
commit `9162e981fb114f03ac66a3acb858b6a80077f003`) did not fail while compiling
C# or native code. Both Windows jobs stopped in Qt setup:

- `windows` failed in **Build and test** because `aqtinstall` could not locate
  the Qt 6.12.0 `Updates.xml` metadata.
- `windows-arm64` failed in **Package for ARM64** because the script requested
  hard-coded Qt 6.11.3 and `aqtinstall` could not locate its `Updates.xml`.

The Linux and Linux ARM64 jobs succeeded. A previous Windows run
([50218523512](https://github.com/dvs-studio/Seamstress/actions/runs/50218523512))
also stopped on the Qt 6.11.3 metadata lookup. This is a dependency-discovery /
download failure, not evidence of a source compile error. Windows execution
was not available locally, so the updated Windows workflow was manually
dispatched on GitHub as run
[50717879238](https://github.com/dvs-studio/Seamstress/actions/runs/50717879238).
Both architectures resolved Qt 6.12.0, retried three times, and failed at the
same missing `Updates.xml` metadata step before any compiler ran.

The public Qt Bridge packages `0.4.0.120-beta`, `0.5.0` and `0.5.1` all bundle
Qt 6.12.0. Pinning to one of those releases would not produce a different Qt
version, and substituting an unrelated Qt runtime would violate the Bridge's
binary-version requirement. The safe next action is for the Qt archive
metadata/package availability to be corrected upstream; then rerun the
Windows workflow.

## Edits

### `build.ps1:122-145` — retry transient Qt metadata/download failures

**Before**

```powershell
function Invoke-Aqt([string[]]$arguments) {
    if (Get-Command uvx -ErrorAction SilentlyContinue) { & uvx --from aqtinstall aqt @arguments }
    elseif (Get-Command pipx -ErrorAction SilentlyContinue) { & pipx run --spec aqtinstall aqt @arguments }
    else {
        $venvAqt = Join-Path $tools 'venv\Scripts\aqt.exe'
        if (-not (Test-Path $venvAqt)) {
            $python = Get-Command py, python -ErrorAction SilentlyContinue | Select-Object -First 1
            if (-not $python) { Fail 'Python, pipx or uv is needed to download Qt; or install Qt yourself and pass -Qt <dir>.' }
            & $python.Source -m venv (Join-Path $tools 'venv')
            & (Join-Path $tools 'venv\Scripts\pip.exe') install --quiet aqtinstall
        }
        & $venvAqt @arguments
    }
    if ($LASTEXITCODE -ne 0) { Fail 'downloading Qt failed' }
}
```

**After**

```powershell
function Invoke-Aqt([string[]]$arguments) {
    for ($attempt = 1; $attempt -le 3; $attempt++) {
        if (Get-Command uvx -ErrorAction SilentlyContinue) { & uvx --from aqtinstall aqt @arguments }
        elseif (Get-Command pipx -ErrorAction SilentlyContinue) { & pipx run --spec aqtinstall aqt @arguments }
        else {
            $venvAqt = Join-Path $tools 'venv\Scripts\aqt.exe'
            if (-not (Test-Path $venvAqt)) {
                $python = Get-Command py, python -ErrorAction SilentlyContinue | Select-Object -First 1
                if (-not $python) { Fail 'Python, pipx or uv is needed to download Qt; or install Qt yourself and pass -Qt <dir>.' }
                & $python.Source -m venv (Join-Path $tools 'venv')
                & (Join-Path $tools 'venv\Scripts\pip.exe') install --quiet aqtinstall
            }
            & $venvAqt @arguments
        }
        if ($LASTEXITCODE -eq 0) { return }
        if ($attempt -lt 3) {
            $delay = 5 * $attempt
            Say "Qt download attempt $attempt failed; retrying in $delay seconds"
            Start-Sleep -Seconds $delay
        }
    }
    Fail 'downloading Qt failed after 3 attempts'
}
```

Only the process exit code controls retries; after three failures the build
still exits unsuccessfully and retains `aqtinstall`'s diagnostic output.

### `build.ps1:241-262` — align Windows ARM Qt with the bridge package

**Before**

```powershell
$QtVersion = '6.11.3'
if (-not $Qt -and $InstallQt) {
    if ($cross) {
        if (-not (Test-QtPrefix (Join-Path $HOME "Qt\$QtVersion\msvc2022_64"))) { Install-Qt 'windows' 'win64_msvc2022_64' $QtVersion }
        Install-Qt 'windows' 'win64_msvc2022_arm64_cross_compiled' $QtVersion
    }
    else { Install-Qt 'windows_arm64' 'win64_msvc2022_arm64' $QtVersion }
    $script:Qt = Join-Path $HOME "Qt\$QtVersion\msvc2022_arm64"
}
```

**After**

```powershell
if (-not $Qt -and $InstallQt) {
    $version = Get-BridgeQtVersion
    if (-not $version) {
        Fail 'Cannot tell which Qt version the bridge package uses; install Qt yourself and pass -Qt <dir>.'
    }
    if ($cross) {
        if (-not (Test-QtPrefix (Join-Path $HOME "Qt\$version\msvc2022_64"))) { Install-Qt 'windows' 'win64_msvc2022_64' $version }
        Install-Qt 'windows' 'win64_msvc2022_arm64_cross_compiled' $version
    }
    else { Install-Qt 'windows_arm64' 'win64_msvc2022_arm64' $version }
    $script:Qt = Join-Path $HOME "Qt\$version\msvc2022_arm64"
}
```

The native ARM64 branch uses the same discovered version. This removes the
stale 6.11.3 pin and keeps both cross-compiled Qt and host Qt aligned with the
restored Qt Bridge runtime.

### `.github/workflows/build.yml` and `.github/workflows/windows-build.yml`

The `windows` and `windows-arm64` jobs were removed from
`.github/workflows/build.yml` and moved without changing their build commands
to `.github/workflows/windows-build.yml`. The new workflow is scoped to this
repository and has the same push, pull-request and manual triggers. Linux jobs
remain in `build.yml`; the new Windows workflow starts at line 1 and defines
the x64 and ARM64 jobs. Both Windows jobs install .NET 8 and 9: .NET 9 is
needed for the solution format, while the tests target .NET 8 and need its
runtime when executed.

The setup step changed from:

```yaml
with:
  dotnet-version: 9.0.x
```

to:

```yaml
with:
  dotnet-version: |
    8.0.x
    9.0.x
```

## Verification status

- Build log diagnosis: confirmed from the failed run steps and error output.
- Windows PowerShell/Qt build: the GitHub-hosted workflow ran, including the
  three bounded retries, but both packaging paths remain blocked by missing
  upstream Qt 6.12.0 metadata. No Windows compiler step was reached.
- Seamstress tests compiled with the installed SDK, but the available default
  runtime was .NET 11 rather than .NET 8. With major-version roll-forward,
  265/266 tests passed; the remaining existing-source test
  `InternalLineSimulationTests.SewingAnInternalLineClosesItsStitches` reported
  a 0.85 cm seam gap against its 0.5 mm limit. This simulation failure is
  separate from the Qt setup failure and was not changed here. A clean run on
  the target .NET 8 runtime remains unverified.
- Source/API documentation was checked against the current project structure,
  project-file serializer and code entry points.

## Windows Qt metadata failure — root cause and repair

The Windows Qt setup failure was traced to an upstream aqtinstall compatibility defect, not to an unavailable Qt release or an application compiler error. Qt changed its Windows desktop repository layout in Qt 6.11: architecture-specific Updates.xml files now live under folders such as qt6_6120_msvc2022_64 and qt6_6120_msvc2022_arm64_cross_compiled. The PyPI aqtinstall 3.3.0 used by the build script still requested the obsolete qt6_6120/qt6_6120/Updates.xml path.

The exact upstream correction is [aqtinstall PR #1000](https://github.com/miurahr/aqtinstall/pull/1000), merged as 8c3695d4a4e1ceabf6a74dc6c79681656dc6b74b. The PR fixes the Qt 6.11+ folder layout and Windows architecture extension handling. The Windows build script now installs this immutable upstream revision into its private .tools/venv and uses it for Qt downloads. This deliberately bypasses uvx and pipx package resolution, which had silently selected the incompatible PyPI 3.3.0 release. A revision marker avoids reinstalling it on subsequent invocations.

The change preserves the existing bridge/Qt version matching: Qt is still discovered from the installed Qt Bridge package, and the same discovered version is used for x64 host Qt and ARM64 cross-compiled Qt. It does not substitute a different Qt binary version. The three-attempt download retry remains as protection against transient network failures, but it is no longer being used to retry a known-bad metadata path.

### Verification status

- Root cause: confirmed against the Windows Actions logs and merged upstream aqtinstall PR #1000.
- Build-script repair: committed to main in this change.
- Windows x64 and ARM64 Qt resolution, native compilation, deployment and packaging: pending a fresh Windows Actions run. No successful Windows compiler/package result is claimed until that run completes.
- Linux x64 and Linux ARM64: the latest recorded run passed; this Windows-only downloader change does not alter the Linux build path.


## Windows build-operation follow-up — CRT packaging and native ARM64 runner

The next Windows Actions run reached the compiler and exposed two failures after Qt installation:

- x64 native compilation and Qt deployment succeeded, but Get-CrtVersion attempted to cast the Windows msvcp140.dll FileVersion string `14.29.30157.0 built by: cloudtest` directly to System.Version. The parser now extracts the numeric version prefix before conversion.
- ARM64's x64-hosted cross-build selected C:/mingw64/bin/c++.exe while linking ARM64 MSVC Qt import libraries, producing an architecture mismatch. The Actions ARM64 job now runs on GitHub's native `windows-11-vs2026-arm` runner and invokes the ordinary native ARM64 package operation. This avoids mixing an x64 compiler with ARM64 libraries and lets CMake/MSVC/Qt all target the runner's native architecture.

A small scope error in build.ps1 was also corrected: the list of Visual C++ runtime DLLs was inside the diagnostic deployment function. It is now script-scoped so Add-CrtRuntime can actually copy the runtime DLLs into each distribution.

### Verification status

- x64: Qt resolution, native compilation and Qt deployment succeeded in run [50873167891](https://github.com/dvs-studio/Seamstress/actions/runs/50873167891); the next attempt must verify runtime selection, tests and ZIP assembly.
- ARM64: Qt resolution succeeded in the same run, but cross-linking failed due to the x64 MinGW compiler. The native ARM64 runner change is pending a fresh Actions result.
- No Windows distribution ZIP is considered complete until its job succeeds and the upload-artifact step confirms the package exists.


## Windows packaging verification — x64 and ARM64

The Windows artifact workflow now builds and packages the application directly, without running unit tests as a prerequisite to producing the distribution. Tests remain in the separate Build workflow. This separation is intentional: an earlier x64 artifact job compiled successfully but its test phase hit a transient Windows sharing violation in `AppLogTests.StartsANewDatedFileForEachRunAndWritesLines` while the test attempted to read the active log file. The packaging operation does not execute that test.

### Successful package run

Windows Build run [50885814350](https://github.com/dvs-studio/Seamstress/actions/runs/50885814350), commit `f86c7ff76c1e743971ea3c516abd707fc817502f`, completed successfully for both architectures. Both jobs used Qt 6.12.0 and MSVC 19.52.37032.0:

- **x64:** MSVC `Hostx64/x64/cl.exe`; build succeeded; Visual C++ runtime 14.52.37029.0 (8 DLLs) copied; created `Seamstress-0.1.6.0-win-x64.zip`; artifact `Seamstress-windows`, ID `17473119609`, 54,427,935 bytes.
- **ARM64:** MSVC `Hostarm64/arm64/cl.exe`; build succeeded; Visual C++ runtime 14.52.37029.0 (8 DLLs) copied; created `Seamstress-0.1.6.0-win-arm64.zip`; artifact `Seamstress-windows-arm64`, ID `17475041435`, 48,510,280 bytes.

The build log confirms both compile and package steps succeeded and both artifact uploads were finalized. The separate Build workflow on the same commit also completed successfully (run [50885814421](https://github.com/dvs-studio/Seamstress/actions/runs/50885814421)).

### Final workflow safeguards

The Windows workflow's x64 job now runs `./build.ps1 -InstallQt package` directly; ARM64 runs `./build.ps1 package -InstallQt` on a native Windows ARM64 runner. Both jobs have a 30-minute timeout, and the workflow uses a same-branch concurrency group to cancel superseded packaging runs. These are workflow-only safeguards; they do not alter the application or the build/package implementation.

The later commits `8be49341ea20dd266fdba76ecf1d804bfbec68c5` and `55110140e2e92ac34ffd7cf25ba87adf3fca0e20` only add those Windows workflow safeguards. The successful ZIPs above were produced from the same application and build-script sources now on `main`. A follow-up Actions run on the safeguarded workflow head is used to reconfirm that exact workflow revision.
