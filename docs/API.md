# Seamstress API overview

This is a source-level map of the current code, not a supported network API or
versioned SDK. The desktop application is the primary integration surface.
Most editing and simulation types are in `Seamstress.Core`; `Seamstress.App`
adapts them to Qt Quick.

## Entry points

| Area | Main source | Responsibility |
|---|---|---|
| Application | `src/Seamstress.App/Program.cs`, `AppController*.cs` | Start Qt Bridge and expose app actions/state to QML |
| Document | `src/Seamstress.Core/Model/Document.cs` | Garments, pieces, seams, materials, simulation and avatar settings |
| Editing | `src/Seamstress.Core/Editing/Workspace.cs`, `PatternEditor.cs`, `History.cs` | User operations, selection, transactions, undo/redo |
| Geometry | `src/Seamstress.Core/Geometry/` | Outline operations, cuts, insets, triangulation, garment meshes and UV layout |
| Simulation | `src/Seamstress.Core/Simulation/` | Cloth solver, collision forms, avatar collision, runner/controller |
| Serialization | `src/Seamstress.Core/IO/GarmentFile.cs` | Native `.garment.json` read/write |
| Export | `src/Seamstress.Core/IO/` and `IO/Engines/` | OBJ, glTF, FBX, MakeHuman and engine-specific bundles |
| Tests | `tests/Seamstress.Tests/` | Core geometry, editing, serialization, simulation and export checks |

## Native project file

`GarmentFile` is the canonical file boundary:

```csharp
Document GarmentFile.Load(string path);
void GarmentFile.Save(Document document, string path);
string GarmentFile.Serialize(Document document, string? baseFolder = null);
Document GarmentFile.Deserialize(string json, string? baseFolder = null);
```

The JSON header contains `format: "seamstress-garment"` and `version: 5`.
Lengths use explicit spaces: pattern coordinates are centimetres, world
coordinates are metres, and angles are degrees. `Document` is the root model;
`Garment`, `PatternPiece`, `Seam`, `FabricMaterial` and related model types are
the editable entities. Texture and reference-image paths can be relative to a
base folder. Read/write compatibility is implemented by `GarmentFile`; callers
should not assume arbitrary JSON edits are valid.

## Core integration surfaces

- **Authoring:** `Workspace` combines a `Document` with derived meshes,
  selection, history and editing services. Use its operations for supported
  edits rather than mutating derived mesh arrays. `PatternEditor` provides
  tool/state behavior; `Geometry` routines contain reusable topology
  operations.
- **Simulation:** `SimulationController` and `SimulationRunner` coordinate
  simulation lifecycle. The `ClothSolver` family owns state evolution and
  collision handling. `Avatar`, `TriMesh` and `SdfGrid` provide collision
  geometry. These types are coupled to runtime data and are not an independent
  solver plugin contract.
- **Export:** construct or obtain an `ExportScene`, then use `ObjExporter`,
  `GltfExporter`, `FbxExporter`, or `EngineExport`. Engine targets and options
  are represented by `EngineTarget` and `EngineExportOptions`. Check the
  `EngineExportResult` and package contents for target-specific limitations.
- **App/UI:** `AppController` exposes application state and commands to QML.
  It is an app adapter, not a general-purpose headless API.

## Formats and compatibility

The native project format is JSON v5 and includes editable pattern data. OBJ,
glTF/GLB and FBX exports are static draped geometry; supported game-engine
bundles add target-specific material/import helpers. See the [User Guide's
export section](USER_GUIDE.md#exporting) for exact coverage and known losses.

There is no REST endpoint, public plugin ABI, or external automation protocol
in this repository. Public C# visibility does not imply semantic-versioning
or compatibility guarantees. Prefer the CLI/build scripts and serialized
formats documented by the project; keep integrations behind adapters so they
can follow model changes.

## Potential AI integration boundary

An AI feature should call a narrow, local command facade over `Workspace`,
return a proposed set of existing operations, and wait for explicit preview
and commit confirmation. Bind each proposal to the document revision it read;
reject stale proposals and preserve undo. Never expose arbitrary filesystem,
network, or solver-internal access to a model. Keep inference optional and
test requests against deterministic fixtures.
