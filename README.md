# PanelCladding

**PanelCladdingEditor** is a Rhino 8 plug-in for designing curtain-wall panel cladding.
It numbers facade panels, lays out each panel's frame grid and cladding cells, and bakes the result into managed cladding surfaces and extrusion curves that stay in sync with the panel's attributes.

Windows x64 and Rhino 8 (.NET 8) only.
No MCP server, .NET SDK or administrator access is needed.

## Features

| Command | What it does |
| --- | --- |
| `PCpid` | Numbers the selected facade panels: writes PID, CID, elevation and level from a north and a first-floor reference panel, and adds the standard setup keys. Run it first. |
| `PCtemplatePNL` | Records the project's PNL code format and lays out the PNL sheet of the naming-convention workbook. |
| `PCcreate` | Builds each selected panel's frame grid (horizontal and vertical intermediates) from guide curves and writes its width, height and dimension. |
| `PCeditor` | Opens the editor window: grid dimensions and offsets, cladding cells and materials (merge, split, assign), and the extrusion layout (merge, explode, hide, add, delete). Includes Material and Extrusion setup. |
| `PCcrvTemplate` | Applies a full-run horizontal or vertical merge pattern to panels that have none yet. |
| `PCmatchSrf` | Copies the grid, cladding cells and materials from a configured source panel to target panels. |
| `PCmatchCrv` | Copies the frame configuration (`UD_FRAME_CONFIG`: deleted, merged and hidden segments) from a source panel to target panels with the same grid. |
| `PCclear` | Opens a dialog to clear the selected panels' cladding, frame configuration and assignments (`UD_` values) and deprecated keys, and optionally their H and V offsets. `-_PCclear` takes `UD` and `HV` options instead. |
| `PCbake` | Bakes the panels' saved settings into managed geometry. `Scope`: `Surfaces` (default), `Curves` or `All`. Surfaces and curves are overwritten from the panel's current values, created or removed to match. A panel with a problem is skipped and marked with a dot; the others still bake. |
| `PCsyncSrf` | Reads edited cladding surfaces and material layers back into the panel. |
| `PCsyncCrv` | Reads edited extrusion curves back into the panel's grid. |
| `PCreport` | Checks the model's layers, panel attributes and managed geometry without changing anything. Click an issue to zoom to it; export to Excel. |
| `PCweb` | Opens the saved model in [Wireframe Web](https://github.com/Island-Exterior-Fabricators/wireframe-web/releases), the team's read-only web viewer, if it is installed. |
| `PCauto` | Opens a dialog that switches single auto attributes (width, height, dimension, area, weight) off or on for the active model; every switch except `UD_PLANE` is off until switched on, and `UD_PLANE` always stays on. Two output switches, also off by default, let the plug-in write the naming convention sheet with `CW_1.08_FRAME_CONFIG` and the `CW_4.xx_CLADDING` keys, after a warning. |

The plug-in also works in the background:

- **Panel auto attributes** - the panel frame (`UD_PLANE`) stays current on every panel as panels are added, edited or moved; width, height, dimension, area and weight are off by default, and `PCauto` switches single values on or off for a model.
- **Naming-convention sync** - with the `PCauto` switch on, saving the project's main model, `<CODE> - Wireframe.3dm`, updates the code tables in `<CODE> - Naming Convention.xlsx` next to it; no model reads the sheet.

## How to use

The full command behaviour, attribute keys and code formats are in the [package README](Packaging/PanelCladdingEditor/README.md).
This is the short version.

### Before you start

- Save the model as `<CODE> - Wireframe.3dm`.
  `<CODE>` is the project code: `ABC - Wireframe.3dm` is project `ABC`.
  Every command needs a saved model.
- Draw each panel as a vertical, planar, four-corner surface facing outward, and put it on a panel type layer:

  | Objects | Layer |
  | --- | --- |
  | Source panels (you draw) | `<CODE>-IEF-Wireframe::Surfaces - PNL::Surfaces - <type>` |
  | Extrusion curves (baked) | `Reference::Curves - STEP::Curves - <type>` |
  | Cladding surfaces (baked) | `Reference::Surfaces - STEP::Surfaces - <prefix>::<material>` |

  Baked layers are created for you.
  The plug-in no longer writes to `<CODE>-IEF-Wireframe::Curves - PNL`; curves baked there by 1.4.7 or older stay as they are and are no longer updated, and `PCreport` lists them.
  Layers named `Not in Scope` or `By Others` are skipped.
- With naming convention sync on in `PCauto`, keep `<CODE> - Naming Convention.xlsx` next to the model, and close it in Excel while you work.

### 1. Set up the project

Run `PCtemplatePNL` once per project.
Answer the four code-format prompts (Wall-Type, Frame-Config, Frame-Type, Cladding); it lays out the workbook's PNL sheet.

### 2. Number the panels

Run `PCpid`.
Enter the project code, select the panels, then pick a north-facing panel and a first-floor panel.
Each panel gets its PID, CID, elevation, level, name and blank setup keys.
Number panels before baking: a panel with baked surfaces or curves cannot be renumbered until they are deleted.

### 3. Set each panel's grid

Run `PCcreate`, select the panels, then select the guide curves that cross them.
Each guide becomes a horizontal or vertical intermediate track in the panel's grid.

### 4. Configure cladding and frames

Run `PCeditor` and select one panel.
The editor has two views:

- **Cladding view** - drag a material from the sidebar onto a cell, or select a cell and use **Parent cell** to make it share another cell's material.
  Use **Setup** to choose the project workbook and manage its material catalogue.
- **Extrusion view** - select frame or intermediate curves and use **Merge**, **Explode**, **Hide**, **Add H**, **Add V** or **Delete**; type offsets to move dividers.

While the editor is open, the viewport outlines the edited panel in red and the other panels with the same configuration in thinner cyan: the same cladding in Cladding view, the same `UD_FRAME_CONFIG` configuration in Extrusion view.
The canvas shows how many there are.

Save with **Save Cladding**, **Save Extrusions** or **Save Both** (needed when the grid size changed).
Turn on **Apply to same type** on the canvas to also apply the saved cladding or frame configuration to the panels outlined in cyan: each save then asks for confirmation, the other panels keep their own dimensions and offsets, and one Undo reverts everything.
The switch is off each time the editor opens; panels it cannot write get a `check!` dot, and the written panels stay selected for `PCbake`.
To repeat a configuration on other panels by hand, run `PCmatchSrf` (cladding) or `PCmatchCrv` (frames): select the target panels first, then the source panel.
`PCcrvTemplate` applies a quick full-run merge to panels that have no frame configuration yet.

### 5. Bake the geometry

Run `PCbake`, select the panels and choose `Scope`: `Surfaces` (default), `Curves` or `All`.
Panels need a `CW_1.05_LOT` value before their surfaces can be baked.
Rerun `PCbake` after any change: surfaces and curves are overwritten in place from the panel's current values, missing ones are added and obsolete ones removed.
Hand edits on baked geometry are replaced, so sync them first (step 6) if you want to keep them.
A panel that cannot be baked (no PID, a duplicate CID, a layout that cannot be generated, ...) is skipped and left unchanged: a `check!` dot on layer `Reference::Dots - PanelCladding` says why, the command line lists it and it stays selected.
`PCcreate`, `PCclear`, `PCcrvTemplate`, `PCmatchSrf`, `PCmatchCrv`, `PCsyncSrf` and `PCsyncCrv` skip and mark problem panels the same way.
Fix it and bake it again; its dot is removed.

### 6. Edit geometry by hand (optional)

You can split, merge or re-layer baked cladding surfaces, or edit baked curves, directly in Rhino.
Then select the panels and run `PCsyncSrf` (surfaces) or `PCsyncCrv` (curves) to read the changes back into the panel, so the next `PCeditor` or `PCbake` starts from them.

### 7. Check and share

Run `PCreport` to list layer and attribute problems; click a row to zoom to the object, **Rescan** after fixing, **Export** for an Excel copy.
Run `PCweb` to open the saved model in Wireframe Web; install Wireframe Web first (per user) from its [releases page](https://github.com/Island-Exterior-Fabricators/wireframe-web/releases).

Every command that changes the model is a single Rhino Undo step.

## Install

### Requirements

- Windows x64.
- Rhino 8 running .NET 8.
  Rhino 8.20 or newer uses .NET 8 by default; if yours runs .NET Framework, run `SetDotNetRuntime`, choose .NET Core and restart Rhino.
- macOS is not supported.

### From the release zip (recommended)

1. Download **PanelCladdingEditor-&lt;version&gt;-win-x64.zip** from the [latest release](https://github.com/Island-Exterior-Fabricators/PanelCladding/releases/latest) (not the source-code zip).
2. Extract all files to a folder you can write to.
3. Close every Rhino window.
4. Double-click **Install.cmd**.
   Do not use Run as administrator.
5. When installation and validation pass, start Rhino and run `PCeditor`.

The plug-in installs to `%LOCALAPPDATA%\PanelCladdingEditor\plugin\<version>` and registers only under `HKEY_CURRENT_USER`.
If your organization blocks unsigned PowerShell scripts, ask IT.

**Upgrade:** repeat the same steps with the new zip.
It replaces the previous version and keeps it in a rollback folder.
Read the release notes before upgrading across command changes.

**Uninstall:** close Rhino and double-click **Uninstall.cmd** in the extracted folder.

**Repair, validate or check the download:** see **QUICKSTART.txt** in the zip.

### From Rhino Package Manager (alternative)

If your team publishes the plug-in to an internal Package Manager source:

1. Close Rhino.
   If the zip version is installed, run its **Uninstall.cmd** first.
2. In Rhino, open `Options > Package Manager` and add the team's source folder to `Sources`.
3. Run `_PackageManager`, search `PanelCladdingEditor`, install it and restart Rhino.

Never install both the zip and the Package Manager versions; Rhino reports `ID already in use`.

## Build from source

Requires Rhino 8 at `C:\Program Files\Rhino 8` (the RhinoCommon `HintPath` in the projects).
The .NET SDK version is pinned in `global.json`; `tools/check.ps1` downloads and verifies it when it is missing.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tools/check.ps1
.\Packaging\PanelCladdingEditor\Build-PanelCladdingEditorPackage.ps1
```

Packages are written to `Packaging/PanelCladdingEditor/artifacts/` (not tracked).
Contributors should read [CONTRIBUTING.md](CONTRIBUTING.md) and the [design document](docs/design.md) first.

## Repository

- `src/PanelCladdingEditor/` - plug-in source: application logic, Rhino adapters and WPF UI.
- `Packaging/PanelCladdingEditor/` - package and installer scripts, release notes.
- `tests/` - regression smokes and package checks ([test runner](tests/README.md)).
- `docs/` - [design](docs/design.md), [operations](docs/operations.md) and [decisions](docs/decisions.md).
- `tools/` - the check command `tools/check.ps1` and its helpers.
- [CONTRIBUTING.md](CONTRIBUTING.md) - how to make and check a change.
