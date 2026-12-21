# Seamstress project overview

This note describes the code currently in this repository. For user-facing
instructions, see the [User Guide](USER_GUIDE.md); for code entry points and
data contracts, see the [API overview](API.md).

## What the program is

Seamstress is a desktop garment-authoring and cloth-draping application. Users
create 2D pattern pieces, edit topology and curves, sew boundaries, arrange
pieces in 3D, simulate cloth and export static meshes or game-engine bundles.
The app is C#/.NET 8 with a Qt Quick interface through Qt Bridge for C#.

The solution is divided into two projects:

- `Seamstress.Core` owns the editable document, editing operations, geometry,
  meshing, simulation, serialization, localization, settings and exporters.
- `Seamstress.App` owns the Qt Bridge host, QML-facing `AppController`, viewport
  synchronization and application startup.

Tests live in `tests/Seamstress.Tests`. `build.ps1` and `build.sh` are the
supported local build interfaces. Linux CI and the dedicated Windows workflow
call those scripts rather than maintaining separate build logic.

## Runtime shape

The document model is the editable source of truth. `Workspace` coordinates
selection, edit history and derived garment meshes. `PatternEditor` and the
geometry helpers implement transactional drafting operations. The simulation
layer builds simulation meshes from pattern geometry, then runs the cloth
solver against the avatar and enabled collision forms. Qt/QML renders and
collects input; it is not the owner of the document's geometry rules.

Project files are readable JSON (`.garment.json`, format `seamstress-garment`,
version 5). Pattern coordinates are centimetres with Y up; world positions are
metres with Y up; angles are degrees. Texture and reference-image paths may be
relative to the project folder. Exporters operate on an `ExportScene`, not on
UI widgets. Engine exports include Unity and Godot, O3DE, and experimental
Unreal support. Exports are static geometry; they do not carry a rig or
animation.

## Build and verification

Use the platform script from the repository root:

```powershell
.\build.ps1 test
.\build.ps1 package
```

```sh
./build.sh test
./build.sh package
```

The 3D viewport uses Qt Quick 3D, which is not included in the Qt runtime
bundled with the bridge. Windows packaging therefore needs a full Qt matching
the bridge package's Qt version. `build.ps1 -InstallQt` resolves that version,
downloads the required Qt modules when necessary, and validates the resulting
prefix before packaging.

The CI Windows builds are in
[`windows-build.yml`](../.github/workflows/windows-build.yml); Linux builds are
in [`build.yml`](../.github/workflows/build.yml). Windows ARM64 is
cross-compiled on an x64 runner; it is a packaging job, not a native ARM test.

## Current limits and where AI could help

This is a productive authoring and simulation prototype, not a manufacturing
system. Exported meshes are static, material behavior is not a calibrated
physical measurement, and simulation quality depends on mesh, settings and
scene. The project JSON and source-level C# APIs are not a promise of a stable
third-party SDK.

Promising AI-assisted additions, ordered by product fit:

1. **Drafting assistant with preview and undo.** Translate a constrained text
   request into existing pattern/editor operations. Show dimensions, units,
   affected pieces and topology changes before committing; keep every action
   editable and reversible.
2. **Project-aware workflow help.** Use the document model, command bindings
   and localized labels to explain how to perform an operation or why a seam,
   cut or export is invalid. Ground answers in current document state and link
   to the relevant control rather than inventing unsupported features.
3. **Simulation diagnostics.** Summarize measured solver outcomes, collision
   state and mesh cost, then propose bounded setting changes for explicit
   user approval. Do not have a model silently alter the solver or claim a
   garment is physically calibrated.
4. **Interchange triage.** Help classify unsupported import/export content and
   suggest explicit conversion choices, while retaining the existing
   validation and loss-reporting gates.
5. **Test and fixture generation.** Generate small original pattern fixtures
   and regression cases from a reported workflow; require deterministic
   assertions and human review before they enter the test suite.

AI should be optional, keep project assets local unless the user explicitly
chooses otherwise, and never upload reference images or garment files by
default. Model-generated geometry must pass the same parser, topology,
serialization and simulation checks as hand-authored input.
