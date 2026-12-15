# PanelCladding design

The current internal model of `PanelCladdingEditor`: its layers, the data it keeps in Rhino documents, and the invariants a change must preserve.
User-facing command behaviour and the full attribute reference for users are in the [package README](../Packaging/PanelCladdingEditor/README.md); build, packaging, installation and release are in [Operations](operations.md); the reasons behind deliberate choices are in [Decisions](decisions.md).
The rules the check command enforces are listed under [Enforced rules](#enforced-rules).

Paths are relative to `src/PanelCladdingEditor/`.
`Svc/` stands for `Application/Services/PanelCladding/` and `Live/` for `Infrastructure/Rhino/Live/PanelCladding/`.
Every failure message starts with a stable upper-case code (`PANEL_CLADDING_...`); smokes assert these codes, so keep them when changing a message.

## Repository layout

| Folder | Contents |
| --- | --- |
| `src/PanelCladdingEditor/` | The plug-in (this guide). |
| `tests/` | All rerunnable test code: managed smokes, package checks, static checks, live suites and `Run-Regression.ps1` ([tests/README.md](../tests/README.md)). |
| `Packaging/PanelCladdingEditor/` | Package, install, repair and uninstall scripts, the package README and release notes. |
| `Design/PanelCladdingEditor/` | Design references for the editor UI. |
| `docs/` | This design document, [Operations](operations.md) and [Decisions](decisions.md). |
| `tools/` | The check command `check.ps1`, the pinned .NET SDK installer and the hook installer. |

## Product boundaries

- `src/PanelCladdingEditor` is a standalone .NET 8 (`net8.0-windows`, WPF) Rhino 8 plug-in.
  It does not host MCP and must not reference MCP_Rhino or ModelContextProtocol.
  (The live acceptance suite in `tests/Live` is driven through an external MCP_Rhino script host; that is a test tool, not a dependency.)
  Older history may mention MCP_Rhino as its original execution context.
- RhinoCommon comes from the local Rhino 8 installation (`PanelCladdingEditor.csproj`, `Private=false`, alias `rhinocommon`) and is never shipped in a package.
- Identity: the assembly-level GUID (`AssemblyInfo.cs`), the `[Guid]` on `PanelCladdingEditorPlugin.cs`, the package manifest `pluginId` and the HKCU registration GUID must agree (`7C1A4D3B-5E29-4F68-9A72-1D8C6B0F4E35`).
  Rhino reads the assembly-level attribute.
  Product identity is separate from the repository name.
- Command classes carry fixed `[Guid]`s that survive renames (`UI/*Command.cs`); the 14 command names and the `PC` + camel-case rule are owned by the `panel-cladding-pc-commands` smoke.
- A normal build produces the `.rhp`; `PanelCladdingTestHost=true` produces a `.dll` for smokes.
- There are two mutually exclusive install channels (zip/registry and Yak); a machine uses one, never both.
  See Operations.

## Project structure and dependency direction

| Folder | Contents | May depend on |
| --- | --- | --- |
| `Domain/` | Plain models and enums: `PanelCladdingModels.cs` (layout, cells, topology, plans, snapshots), `PanelCladdingUpdateModels.cs` (bake), `PanelCladdingPidModels.cs`, `PanelCladdingReportModels.cs`, `PanelCladdingNamingConventionModels.cs`, `PanelCladdingSameTypeModels.cs` (same-type groups and batch apply) | nothing |
| `Contracts/` | `OperationResponse` / `OperationResponse<T>` (`Success`, `Message`, `Data`), the only result type | nothing |
| `Application/Interfaces/` | Ports implemented by Infrastructure: `ILivePanelCladdingRepository`, the `ILivePanelCladding*Service` per command, `ILivePanelSameTypeService`, `IPanelCladdingWorkbookRepository`, `IPanelPreviewRenderer`, `IPanelViewportHighlight`, `IPanelReportNavigator` | Domain, Contracts |
| `Application/Services/` | Pure rules and planners: `PanelCladdingKeyService` (+ `.FrameConfiguration.cs`), `PanelCladdingSaveService`, `PanelAxonometricProjectionService`, dormant `PanelCladdingTypeSignatureService`; `Svc/` holds one planner per command plus shared rules (CID, logic, regions, logical cells, topology normalization, coverage, layer predicates, naming formats, compliance) | Domain, Contracts |
| `Infrastructure/Rhino/` | All RhinoCommon access: `LivePanelCladdingRepository`, `LivePanelPlane`, `LivePanelViewportHighlight`, `LivePanelReportNavigator`; `Live/` one adapter per command plus the background services | Application, Domain, Contracts |
| `Infrastructure/File/` | OpenXML workbooks (catalogue, naming convention, PNL template, report export), PDF schedule import, preview renderer | Application, Domain, Contracts |
| `Infrastructure/WireframeWeb/` | `WireframeWebLauncher` (no RhinoCommon) | Application |
| `UI/` | Rhino command adapters (`*Command.cs`), WPF windows/dialogs, canvas, prompts | everything above |
| `PanelCladdingEditorPlugin.cs` | Entry point only: `LoadTime = AtStartup`, registers the two background services | Infrastructure |

Rules that keep this direction:

- Only files that declare `extern alias rhinocommon` can use Rhino types; they live in `Infrastructure/Rhino/`, `UI/` and the plug-in class.
  Application, Domain and Contracts have no Rhino or WPF reference.
  Infrastructure never references `UI`.
- Planners take snapshots (user-text dictionaries, measured geometry descriptors) and return plans; they never see Rhino objects.
  Example: `PanelCladdingPidPanel` carries a normal and boundary points, not a Brep (`Domain/PanelCladdingPidModels.cs`).
- Composition is explicit: each `UI/*Command.cs` `RunCommand` constructs its services with `new`.
  There is no DI container and no global service locator.

## Panel state: where data lives

A panel is a Brep under the panel layer branch.
All of its state is object user text on that Brep (plus its layer and object name).
Keys are matched case-insensitively everywhere; a write deletes every case variant and writes the canonical spelling.
Conflicting case variants of a frame key fail with `PANEL_FRAME_ATTRIBUTE_CONFLICT` (`PanelCladdingKeyService.FrameConfiguration.cs`).
Key numbers were reused across versions, so always match exact key names (for example `CW_1.10_CAD_TYPE` is a setup key while `CW_1.10_CLADDING_TYPE` is retired; `CW_2.05`–`CW_2.07` once held masks and now hold anchor, penetration and area keys).

### Key classes

| Key | Class | Format and rules | Owner file |
| --- | --- | --- | --- |
| `CW_2.03_OFFSET_H<i>`, `CW_2.04_OFFSET_V<i>` | Authority: grid | Cut positions in the panel frame, H from the bottom, V from the left; indices contiguous from 0 (gaps and duplicates fail); ascending inside the extent; rounded to 5 decimals `AwayFromZero`, stored `0.#####`, invariant culture; rewritten canonically on save | `Application/Services/PanelCladdingKeyService.cs` |
| `UD_CLADDING_LOGIC` | Authority: cladding | JSON over every physical cell label: material code (owner cell), owner label (member cell) or `""`, e.g. `{"0A":"AL-01","0B":"0A","1A":""}`; relaxed escaping. Present and nonblank = "configured"; its label set must equal the grid (`PANEL_CLADDING_LOGIC_GRID_MISMATCH`) | `Svc/PanelCladdingLogicService.cs`, `PanelCladdingKeyService.ReadCladdingCellValues` |
| `UD_FRAME_CONFIG` | Authority: topology | Readable text `<h>H <v>V \| delete … \| merge … \| hide …` (see below) | `Svc/PanelFrameConfigFormat.cs` |
| `UD_FRAME_ASSIGNMENTS` | Authority: extrusion assignments | JSON `{"v":2,"f":{FRM-n:[codes]},"s":[{a,t,b,c}],"d":{definitions},"x":{modifiers}}`; v1 still read | `Svc/PanelFrameAssignmentService.cs` |
| `CW_1.01_PID` | Authority: identity | `PID-<CODE>-<elevation>-<level>-<bay>`, e.g. `PID-ABC-N2-05-05` | `Svc/PanelCladdingPidPlanningService.cs` |
| `CW_1.02_CID` | Derived identity | `CID-` + PID body + role suffix; rewritten on every normalized write when the unit type is explicit, otherwise a stored custom CID is kept | `Svc/PanelCladdingCidService.cs` |
| `CW_1.06_UNIT_TYPE`, `CW_5.00_DEFINITION_A` | Hand input | Unit type `C`/`F`/`L`/`Z`; role `parent`/`child`/`child <n>` (stored lowercase; C/F are always `parent`) | `Svc/PanelCladdingCidService.cs`, `Svc/PanelCladdingPidSetupService.cs` |
| `CW_1.05_LOT`, `CW_1.07_WALL_TYPE` | Hand input, inherited | Copied to dependencies; both required to bake surfaces (`PANEL_CLADDING_LOT_NUMBER_REQUIRED`, `..._WALL_TYPE_REQUIRED`) | `Svc/PanelCladdingSpawnPlanningService.cs` |
| `CW_1.09_FRAME_TYPE`, `CW_6.01_PSF` | Hand input | Frame type is read only by the naming sync; PSF feeds the weight | `Live/LivePanelNamingConventionSync.cs`, `Svc/PanelCladdingAutoAttributeService.cs` |
| `CW_1.03_ELEVATION`, `CW_1.04_LEVEL` | PCpid output | Elevation `N1`, `E2`…; level two digits relative to the first-floor row (`01`, `00`, `-01`) | `Domain/PanelCladdingPidModels.cs` |
| `CW_4.<cc>_CLADDING_<c><R>` | Output only, PCauto switch "Cladding cell keys", off by default | One key per logical-cell representative, e.g. `CW_4.01_CLADDING_1A`, its material from `UD_CLADDING_LOGIC`; blank stored as one space. Written by the cladding writers only while the switch is on; otherwise no write adds, changes or deletes one. Never read | `PanelCladdingKeyService.GetCellKey`, `PanelCladdingSaveService.cs`, `Svc/PanelCladdingOutputSettings.cs` |
| `CW_1.08_FRAME_CONFIG` | Output only, PCauto switch "Naming convention sync", off by default | Code for the `UD_FRAME_CONFIG` text in the project's Frame-Config format (default `AA`), written by every normalized write only while the switch is on; otherwise left exactly as it is. Never read to work out a configuration or a grouping | `Live/LivePanelFrameConfigCodes.cs`, `Svc/PanelCladdingOutputSettings.cs` |
| `CW_2.00_UNIT_DIMENSION`, `CW_2.01_UNIT_WIDTH`, `CW_2.02_UNIT_HEIGHT`, `CW_2.07_UNIT_AREA`, `CW_6.02_UNIT_WEIGHT` | Derived (auto) | `<w>x<h>` and `F5` model units, each measured from the trimmed Brep and snapped to the nearest 1/32 inch when within 0.001 inch of it (kept as measured otherwise); area `F3` + ` sqf`; weight = PSF leading number × area, `F3`, or `" "` without PSF | `Svc/PanelCladdingAutoAttributeService.cs`, `Svc/PanelDimensionSnapping.cs` |
| `UD_PLANE` | Derived, read by all | `{ox, oy, oz};{xx,xy,xz};{yx,yy,yz}`, 6 decimals: Z out of the facade, Y world-up in plane, X = Y×Z, origin lower-left. Kept current by the auto attributes; every command reads the stored frame first so all share one frame | `Svc/PanelCladdingPlaneFormat.cs`, `Infrastructure/Rhino/LivePanelPlane.cs` |
| Object name | Derived | `ShortName(CID)`: the CID without `CID-<CODE>-`, e.g. `N2-05-05_C` | `PanelCladdingCidService.ShortName` |

`PCpid` also adds blank placeholders (`" "`) for the 30 setup keys in `PanelCladdingPidSetupService.RequiredKeys` and never overwrites a key that exists in any case, except the identity and unit-dimension keys it owns.

Deprecated keys (`PanelCladdingKeyService.DeprecatedKeys`, the one exact-name list): `CW_9.01_CLADDING_LOGIC`, `CW_9.02_FRAME_CONFIG`, `CW_2.09_FRAME_ASSIGNMENTS`, the binary masks `CW_2.10_MERGE_MASK`, `CW_2.11_HIDE_MASK` and `CW_2.12_DELETE_MASK`, `CW_2.13_CLADDING_LOGIC`, `CW_1.03_CLADDING_CELLS` (the former `Merge_Mark` name), the retired type and signature keys `CW_2.14_CLADDING_TYPE`, `CW_2.13_CLADDING_TYPE`, `CW_1.10_CLADDING_TYPE`, `CW_4.00_CLADDING_TYPE`, `CW_4.00_CLADDING_SIGNATURE`, `Signature` and `CW_1.5D_FRAME TYPOLOGY`, and `Plane`, `Config` and `AUTO_panel`.
They have no effect anywhere: no command reads them as data or fallback, renames them, deletes them during a normal write, or lets them change what it shows or writes, and the editor fingerprint leaves them out.
Only PCclear deletes them and only PCreport rule A11 lists them, both through `IsDeprecatedKey`, which compares the full name case-insensitively and never a key number or pattern.
Legacy content inside current keys is ignored the same way: JSON or readable text in `CW_1.08`, materials in `CW_4` for logic written before 1.2.4, and assignment payloads left in `CW_1.09_FRAME_TYPE` by 1.2.0–1.2.4 (PCreport rule A09, which PCclear cannot fix because `CW_1.09` is hand input).

### Value conventions

- A blank value is stored as one space, `PanelCladdingKeyService.PersistedBlankCellValue`, because Rhino does not reliably keep empty user strings; readers trim it to empty.
- Frame configuration decoding (`PanelCladdingKeyService.ReadTopology`): only the readable text in `UD_FRAME_CONFIG`.
  When it is missing or blank, or does not parse, fit the H/V track counts or pass the topology invariants, the panel is the full lattice of its own H/V tracks (nothing deleted, merged or hidden) and the read carries a warning (`PANEL_FRAME_CONFIG_MISSING`, `PANEL_FRAME_CONFIG_UNREADABLE`) instead of failing; a panel without tracks has no warning, because the full lattice is its only configuration.
  `PanelCladdingKeySet.FrameConfigurationWarning` and `PanelCladdingLayout.FrameConfigurationWarning` carry it to PCeditor (a status notice and toast on load), to `LivePanelFrameConfigNotice` (one command-line warning per panel in PCbake, PCsyncSrf, PCsyncCrv, PCmatchSrf, PCmatchCrv, the same-type apply and PCcrvTemplate, which carry on with the full lattice) and to PCreport rule A14 (`FrameConfigurationWarning`).
  Reading never writes; the next write of the topology stores `UD_FRAME_CONFIG` from the configuration in use.
- Writers (save, PCcreate, PCmatchCrv, PCcrvTemplate, PCsync) write only `UD_FRAME_CONFIG` (`EncodeFrameConfigurationUserText`); the code in `CW_1.08` is derived at write time only with naming convention sync on (below), and deprecated keys are left as they are.
- Retired cladding type and signature generation is suspended: no writer writes those keys; `PanelCladdingTypeSignatureService` and the workbook `_CLADDING_INDEX` sheets are dormant.

### Document-level strings

| Key | Holds | Owner |
| --- | --- | --- |
| `PanelCladdingEditor.WorkbookPath` | Material/extrusion catalogue workbook (`Materials`, `Extrusions` sheets) | `LivePanelCladdingRepository.cs`, `Infrastructure/File/OpenXmlPanelCladdingWorkbookRepository.cs` |
| `PanelCladdingEditor.FrameConfigCodes` | JSON registry of frame-config code ↔ text | `Live/LivePanelFrameConfigCodes.cs` |
| `PanelCladdingEditor.PNLFormat` | Mirror of the project's PNL format | `Live/LivePanelNamingFormat.cs` |
| `PanelCladdingEditor.NamingConventionPath` | Optional override of the naming sheet path | `Live/LivePanelNamingConventionSync.cs` |
| `PanelCladdingEditor.NamingConventionSync` | PCauto output switch: `on` writes `CW_1.08_FRAME_CONFIG` and the naming sheet; anything else or absent is off | `Svc/PanelCladdingOutputSettings.cs`, `Live/LivePanelOutputSettings.cs` |
| `PanelCladdingEditor.CladdingCellKeys` | PCauto output switch: `on` writes the `CW_4.<cc>_CLADDING_<c><R>` keys; anything else or absent is off | `Svc/PanelCladdingOutputSettings.cs`, `Live/LivePanelOutputSettings.cs` |
| `PanelCladdingEditor.AutoAttributesOff` | Auto keys switched off by PCauto, `; `-separated in key order, or `none` for all on; absent means every switchable key is off (`Default`) | `Svc/PanelCladdingAutoAttributeSettings.cs`, `Live/LivePanelAutoAttributes.cs` |

## Grid and topology model

- **Tracks.**
  H tracks are horizontal dividers (`CW_2.03`), V tracks vertical dividers (`CW_2.04`).
  With h H and v V tracks the panel has h+1 rows and v+1 columns.
- **Cells.**
  Label = column number + row letters (`0A`, `1C`); columns count from 0 left to right, rows A, B, …, Z, AA … bottom to top (`PanelCladdingKeyService.GetRowLabel`, all 26 letters).
- **Segments.**
  One track crossing one bay: `(axis, track, bay)` (`PanelCladdingSegmentCoordinate`).
  The four frame edges are not segments and cannot be deleted, merged or hidden.
- **Topology state** (`PanelCladdingTopologyState`): `MissingSegments` (deleted), `MergeRuns` (axis, track, start–end bay) and `HiddenSegments`.
  Invariants enforced on decode and encode in `PanelCladdingKeyService.cs`: a hidden segment cannot be missing; a merge cannot cross a missing segment; a merge run is wholly hidden or wholly visible.
- **Text format** (`Svc/PanelFrameConfigFormat.cs`): H segments are track letter + bay number (`A1`), V segments track number + bay letter (`0B`); merge runs give first and last bay with an en dash (`A0–1`, a hyphen is also read).
  Sections with nothing are omitted.
- **Logical cells.**
  Deleting a segment joins the two cells it separates; connected groups are the logical cells, possibly non-rectangular.
  The representative is the lowest row, then lowest column (`Svc/PanelCladdingLogicalCellService.cs`; the editor's `UI/PanelCladdingCellTopology.cs` mirrors it).
  Merges and hides do not join cells.
  `Collapse` keeps representatives only; `Expand` gives members the representative's label.
- **Regions and parent cells** (`Svc/PanelCladdingRegionService.cs`).
  A cell value is a material, a cell label (reference to a parent) or blank.
  References are followed to a material; cycles, unknown or blank targets, disconnected regions and owners without material fail.
  The canonical owner is the region's lowest row, then lowest column; materials are upper-cased.
- **Blank cells** are allowed in the logic (`""`) and stored as `" "` in `CW_4`.
- **Track collapse.**
  A track whose segments are all missing is removed (offset dropped, cells and parents renumbered, masks rebuilt) until stable (`Svc/PanelCladdingTopologyNormalizationService.cs`), in the editor and again in `PanelCladdingSaveService`.
- **Editor segment ids** are `H|V:<offset>:<bay>` (`UI/PanelCladdingExtrusion.cs`), keyed by offset so selections survive track edits; they are mapped back to track indices on save.

## Managed geometry

Managed objects are generated from panel attributes by PCbake and read back by PCsyncSrf/PCsyncCrv.

| | Cladding surfaces | Extrusion curves |
| --- | --- | --- |
| Geometry | One Brep per cladding region, split from the panel face | Frame `FRM-0` bottom, `FRM-1` top, `FRM-2` left, `FRM-3` right; one curve per present, unmerged, visible segment; one joined curve per merge run; simplified (`SimplifyExtrusionCurve`) |
| Managed root | At or below `Reference::Surfaces - STEP` (any project) | At or below `Reference::Curves - STEP` (any project), excluded layers out |
| Layer | `Reference::Surfaces - STEP::Surfaces - <material prefix letters \| Other>::<MATERIAL>` | `Reference::Curves - STEP` plus the panel type path with `Surfaces - ` → `Curves - ` |
| CID (`CW_1.02_CID`) | `<panel CID>_<owner cell>`, e.g. `CID-ABC-N2-05-05_C_0A` | `<panel CID>_<code>`, e.g. `…_FRM-0`, `…_INT-B0` |
| Other keys | `CW_1.01_PID`, `CW_1.05_LOT`, `CW_1.07_WALL_TYPE`, `Cladding` (= layer leaf), `Merge_Mark` | `CW_1.01_PID`, `CRV` (code), `CW_1.05_LOT` when the panel has one, `Extrusions` + `0D-…`/`1D-…` formula keys |
| Colour | `ColorFromLayer`; layer colour from the workbook `Materials` sheet, else a category palette | `ColorFromObject`: frame 0,0,255; H 128,0,128; V 0,100,0 |
| Name | `ShortName(CID)` | `ShortName(CID)` |
| Planner | `Svc/PanelCladdingSpawnPlanningService.cs` | `Svc/PanelCladdingExtrusionPlanningService.cs` |

- **Curve output tree.**
  Curves are written to `Reference::Curves - STEP`, created with its parents like `Reference::Surfaces - STEP`; nothing under `<root>::Curves - PNL` is managed, so no command creates, replaces, moves or deletes objects there.
  Plug-in curves left in `Curves - PNL` by 1.4.7 and older stay as they are and are not stale, duplicate or owned; PCreport rule L08 lists them per layer.
  Every curve lookup goes through `IsManagedExtrusionLayerPath` (PCbake dependency discovery, PCsyncSrf/PCsyncCrv curve discovery, PCpid CID conflicts, PCreport); PCmatchCrv, PCcrvTemplate, PCclear and the same-type apply select panels and write panel keys only.
- **Curve codes.**
  H intermediates `INT-<track letter><bay>`, V intermediates `INT-<track><bay letter>`; a merge over all bays `INT-<track>`, a partial one `INT-<track><start>–<end>`.
  Missing and hidden segments get no curve.
- **Identity separators** (`Svc/PanelCladdingCidService.cs`): `-` joins tokens of one identifier, `_` joins a CID to its role and component (`IdSeparator`, `ComponentSeparator`, `Component()`).
  Role suffixes `_P`, `_C`, `_C<n>` apply only to unit types L and Z; C and F have none; a missing or unknown unit type leaves the stored CID alone.
  A CID is never written without a PID.
- **Ownership.**
  A dependency belongs to a panel when its PID equals the panel PID and its role component matches the panel CID (`PanelCladdingCidService.IncludesDependency`); unsuffixed legacy dependencies match any role.
  PCsync additionally requires geometric association with exactly one selected panel (`LivePanelCladdingGeometryPartitionService.IsAssociated`; ambiguity is an issue).
- **CID scope.**
  CIDs are re-derived, never edited directly: changing PID, unit type or role and running any normalizing write updates the panel CID and name; PCbake rebuilds surfaces with new CIDs; PCsync reindexes dependency PID, CID, `CRV`, name, lot and colour without moving geometry.
  Selected panels sharing a CID are skipped by PCbake like any other failing panel (`Svc/PanelCladdingUpdateSelectionService.cs`, below); PCsync skips every selected panel of a duplicated PID, since it cannot tell which one is wrong.
- **Lot (release).**
  A dependency's `CW_1.05_LOT` mirrors the panel: case variants removed, absent when the panel has none, drift alone counts as a change.
- **Coverage metadata.**
  `Merge_Mark` = owner cell first, then the other covered cells by column and row, upper case, `;`-separated (`Svc/PanelCladdingSurfaceCoverageService.cs`).
  The former name `CW_1.03_CLADDING_CELLS` is deprecated: sync neither reads nor deletes it.
- **Bake reconciliation** (`Svc/PanelCladdingDependencyReconciliationService.cs`).
  Within the selected `Scope` (`Surfaces` default, `Curves`, `All`): surfaces and curves matching by kind + PID + CID are replaced in place (geometry, layer, colour, user text), missing ones created, stale or duplicate ones deleted.
  Objects outside the scope are untouched.
- **Locked and hidden objects** (`Live/LivePanelCladdingUpdateService.cs`).
  Dependencies are found including locked and hidden ones (reference objects excluded) and changed with `Replace(..., ignoreModes: true)` / `Delete(..., ignoreModes: true)`, keeping the object's `Mode`.
  Locked, hidden or reference source panels are skipped as issues.
- **Per-panel issues in PCbake** (`Svc/PanelCladdingBakeIssueService.cs`).
  PCbake skips a panel with its own problem (not found, no PID, not editable, duplicate CID, point order, surface or curve generation, an uncreatable layer name, two dependents with one CID) and bakes the rest.
  A skipped panel is not changed: only candidates get CID and point-order writes, and a candidate that fails later has both restored.
  Every selected panel with a PID stays an ownership candidate, so a skipped panel's dependents are never matched to another panel.
- **Skipped panels and check dots** (`Svc/PanelCladdingCheckDotService.cs`, `Live/LivePanelCladdingCheckDots.cs`, `UI/PanelCladdingCheckReport.cs`).
  PCcreate, PCclear, PCcrvTemplate, PCmatchSrf, PCmatchCrv, PCsyncSrf, PCsyncCrv, PCbake and the PCeditor Apply to same type skip a panel with its own problem, leave it unchanged and process the rest; a run in which every panel is skipped still succeeds.
  Per-panel problems include: not found; locked, hidden or a worksession reference object (checked before planning, because Rhino refuses those writes); unreadable panel data; a per-panel planning failure; a PCmatch target that does not fit the source (PCmatchCrv: different H/V counts); a PCcrvTemplate panel that already has merge runs; a PCsync panel whose topology, regions or frame assignments cannot be encoded, skipped together with its surfaces and curves.
  Each skipped panel gets one `TextDot` at its bounding-box centre on `Reference::Dots - PanelCladding` (layer red when created, `Reference` created if missing), text `check!`, secondary text `<command> skipped this panel and left it unchanged.` plus the step and a short reason, object name `<command> check`, and user text `PC_Check_Panel` (panel object id), `PC_Check_PID`, `PC_Check_Command`, `PC_Check_Stage`, `PC_Check_Detail` (full reason) and `PC_Check_Date` (`yyyy-MM-dd HH:mm:ss`, local time).
  The dots are written in the run's Undo record, skipped panels are left selected, and the command line lists each one.
  A run first deletes the dots its own command left on the panels it was given, so a fixed panel loses its dot on the next run of that command; dots of other commands stay.
  PCbake also deletes its pre-1.4.6 dots (`PCbake_Panel`, layer `PCbake Issues`) on the panels it bakes.
  A PCmatch source that is also picked as a target is used as the source only.
  Failures that are not about one panel (no document, no selection, a missing PCcreate guide curve, an unreadable PCmatch source, the workbook, Undo, Rhino refusing a write, stale objects between PCsync read and commit) still fail or roll back the whole run.
  PCpid still stops on any problem panel, because its numbering is clustered over every panel in the panel-layer tree.
- **Point order.**
  PCbake and PCpid rebuild straight quad panels to the standard corner order in the same Undo scope (`Svc/PanelCladdingPointOrderService.cs`, `Live/LivePanelCladdingPointOrderService.cs`); unsupported shapes are skipped with a warning.

## Layers and naming

- **Project code** (`Svc/PanelCladdingProjectService.cs`): from the saved file name, the text before the first ` - `, cut at the first non-alphanumeric character, upper case (`ABC - Wireframe.3dm` → `ABC`); empty for an unsaved document.
  PCpid prompts for a three-character code of ASCII letters or digits (`ABC`, `AB3`), defaulting to it.
- **Layer standard** (`Svc/PanelCladdingExtrusionPlanningService.cs`): the root is the top-level `<CODE>-IEF-Wireframe` (any `*-IEF-Wireframe` when there is no code); panels live on `<root>::Surfaces - PNL::Surfaces - <type>…`; managed curves on `Reference::Curves - STEP::Curves - <type>…`, the panel's path below `Surfaces - PNL` with `Surfaces - ` → `Curves - `.
  `<root>::Curves - PNL` holds the user's own curves and is not tracked.
  A panel directly on `Surfaces - PNL` cannot route curves (`PANEL_CLADDING_PANEL_TYPE_LAYER_REQUIRED`), so untyped curves never land on the `Curves - STEP` root.
  Adapters call these predicates (`IsPanelLayerPath`, `IsCurveLayerPath`, `IsPanelBranchPath`, `ResolveCurveLayerPath`, `IsLegacyCurveLayerPath`) instead of parsing paths themselves.
- **Excluded keywords.**
  A path any of whose segments contains `Not in Scope` or `By Others` (letters and digits compared, case ignored) is outside the panel and curve scopes (`ExcludedLayerKeywords`, `IsExcludedLayerPath`); curve routing fails with `PANEL_CLADDING_PANEL_LAYER_EXCLUDED`.
  Only the auto attributes still cover excluded panel layers (`IsPanelBranchPath`).
- **Retired trees** (`01_CW Panels`, `02_CW Extrusions`, `03_Material Surfaces (STEP)`, `04_STEP Surfaces`) are not recognized; only PCreport names them (`Svc/PanelCladdingComplianceService.cs`).
- **PNL format** (`Svc/PanelNamingFormat.cs`): per segment (Wall-Type, Frame-Config, Frame-Type, Cladding, Definition) one token of `AA`, `A`, `A1`, `01`, `001`; letters exclude I and O; Definition is always `01`.
  PCtemplatePNL records it in the workbook custom property `PanelCladdingEditor.PNLFormat` (`Infrastructure/File/OpenXmlPanelNamingTemplate.cs`) and in the document string of the same name; a model reads only the document string (`Live/LivePanelNamingFormat.cs`), and without one the legacy format applies.
- **Frame-config codes** (`Svc/PanelFrameConfigCodeRegistry.cs`, `Live/LivePanelFrameConfigCodes.cs`): per document, built from the model only: the stored registry and panels that already carry a code with its readable `UD_FRAME_CONFIG`.
  Codes are assigned only while naming convention sync is on, never reassigned or reused; `AA`/`A1` codes group by H/V count (first letter).
  A code in another format on a model without a recorded format is left as it is and reported.
- **Naming-convention sync** (`Live/LivePanelNamingConventionSync.cs`): only with the PCauto switch "Naming convention sync" on, on `EndSaveDocument` of a real `.3dm` save (not export-selected or autosave) of the main model `<CODE> - Wireframe.3dm` (whole name, any case; `PanelCladdingProjectService.IsMainModelPath`).
  The sheet is `<CODE> - Naming Convention.xlsx` beside the model unless the document string overrides it.
  No other path reads it: not for the PNL format, codes or decoding; with the switch off a missing, locked or malformed sheet causes no message, and secondary models never open it.
  The writer opens it to update it in place; sheet rows never change the model's codes: a Frame-Config row the model does not know is kept, and a row that disagrees with the model is reported and left as it is, as is a recorded PNL format that differs from the model's.
  It writes sheet `PNL` only: the Unit-Type, Wall-Type, Frame-Config and Frame-Type tables located by their row-12 titles (codes from row 13) and the Job Code cells under the row-7 header (`Infrastructure/File/OpenXmlPanelNamingConventionWorkbook.cs`).
  Codes keep their rows, written descriptions are never changed, only the struck state of unused rows changes, new codes go below.
  Usage comes from non-excluded, non-reference panels.
  An unchanged sheet is not rewritten; writes go to a temporary copy moved over the original (`Infrastructure/File/OpenXmlPnlSheet.cs`); a locked sheet is reported and retried on the next save.
  The model is never modified by the sync.

## Command pipeline

1. **Adapter** (`UI/*Command.cs`): requires a saved active document, selects objects, composes services and passes `doc.Path` and object ids.
2. **Read**: the `Live/` service resolves `RhinoDoc.ActiveDoc` and requires its path to equal the passed path (`FILE_NOT_ACTIVE`, `ACTIVE_DOC_UNSAVED`), then builds Domain snapshots.
   `LivePanelCladdingRepository.ReadLayout` measures the panel in its frame and parses keys.
   Width and height are the extent of the trimmed Brep outer loops along the frame's X and Y axes, snapped by `PanelDimensionSnapping`; only a Brep without usable outer loops falls back to the render-mesh extent, which is still snapped.
3. **Plan**: a pure `Svc/` planner validates the whole batch and returns writes/deletes.
   Nothing is mutated when any panel fails (PCcreate, PCsync and PCbake instead report per-panel issues, skip those panels and select them; PCbake also marks them with dots).
4. **Prepare**: proposed `ObjectAttributes` are duplicates of the originals with the plan applied, then `LivePanelCladdingCidService.Normalize`: put back every output key whose PCauto switch is off exactly as it was (`LivePanelOutputSettings.Retain`, also used by PCclear), lowercase the role, write canonical `UD_FRAME_CONFIG` and, with naming convention sync on, its `CW_1.08` code, rewrite the panel CID and name.
   The editor save, PCcreate, PCmatchSrf/Crv, PCsync and PCbake (source panels) normalize fully; PCcrvTemplate applies only the frame-config code; PCpid writes identity itself; PCclear deletes its option groups, writes `CW_4` and the `CW_1.08` code (`LivePanelFrameConfigCodes.WriteCode`) only while their switch is on, and then retains outputs like every writer.
5. **Apply** in one Undo record named for the operation (`BeginUndoRecord`/`EndUndoRecord`), e.g. "Save Panel Cladding Attributes", "Clear Panel Cladding", "Match Panel Cladding".
   PCbake and PCpid reuse an open command record (`CurrentUndoRecordSerialNumber`) and roll back only what they changed; when PCbake owns the record it undoes it on failure.
6. **Verify and roll back**: on any failed write the service restores the original attributes in reverse order (`ROLLBACK_FAILED` when that fails).
   PCmatchSrf/Crv and PCsync read the written values back and restore the batch on mismatch.
   One redraw at the end.

Stale-edit guard: the editor keeps a fingerprint (SHA-256 of the Brep CRC, layer index and the `CW_2.*`, `CW_4.*`, `UD_*` and `CW_1.08` values, deprecated keys left out; `LivePanelCladdingRepository.BuildFingerprint`) and saves fail with `PANEL_CLADDING_STALE_EDITOR` when it changed.
PCsync re-checks it per panel.

### Background services

Registered once in `PanelCladdingEditorPlugin.OnLoad`; they are not commands.

- **Auto attributes** (`Live/LivePanelAutoAttributes.cs`, values in `Svc/PanelCladdingAutoAttributeService.cs`).
  Object add, replace and attribute changes (layer or an input key: the auto keys or `CW_6.01_PSF`) only queue ids; a full scan runs after opening a document (not merge or reference) and after a layer rename or reparent.
  Writes happen on `RhinoApp.Idle` when no command runs, never during Undo, with quiet `ModifyAttributes`, and only for keys whose value differs (a `UD_PLANE` describing the same frame is kept).
  Scope: every non-reference panel in the panel branch, excluded layers included.
  The values pass through `PanelCladdingAutoAttributeSettings.Filter`, read once per document and idle pass from `PanelCladdingEditor.AutoAttributesOff`, so switched-off keys are never written; `UD_PLANE` is always on.
  A document without that string uses `PanelCladdingAutoAttributeSettings.Default`, which switches off every switchable key, so only `UD_PLANE` is refreshed until someone switches keys on in PCauto.
  PCauto writes that string and queues a full scan of the document, which runs when the command ends.
- **Naming-convention sync**, above.
- The frame-config registry cache is keyed by runtime serial number and dropped on `CloseDocument`; PCtemplatePNL clears it.

## Model-level commands

| Command | Reads | Writes | Planner / adapter |
| --- | --- | --- | --- |
| PCcreate | Panels + H/V guide curves | Offsets, `UD_FRAME_CONFIG` (no merges), unit dimensions, CID; deletes old offsets, topology and assignments; deletes the logic only when it no longer fits the grid; a panel without an applicable guide or with another panel problem is skipped, reported and selected | `Svc/PanelCladdingCreatePlanningService.cs`, `Live/LivePanelCladdingCreateService.cs` |
| PCeditor save | Layout | Scope `Extrusions`: offsets, topology, assignments, dimensions; `Cladding`: logic + `CW_4`; `Both`. With Apply to same type, also the same-type panels (below) | `Application/Services/PanelCladdingSaveService.cs` |
| PCclear | Panels, options from `UI/ClearOptionsDialog.xaml` (or `UD`/`HV` when scripted) | UD option (default on): deletes `UD_CLADDING_LOGIC`, `UD_FRAME_CONFIG`, `UD_FRAME_ASSIGNMENTS` and the deprecated keys (`IsClearableUserDefinedKey`); H&V option (default off, forces UD): deletes the offsets (`IsOffsetKey`); never deletes `CW_4` or `CW_1.08`, which are rewritten from the cleared state only while their PCauto switch is on; identity and other keys stay | `Svc/PanelCladdingClearPlanningService.cs`, `Svc/PanelCladdingClearOptions.cs`, `Live/LivePanelCladdingClearService.cs` |
| PCmatchSrf | One configured source, targets | Target `CW_4` + logic only (offsets and topology stay); the same physical grid copies the source graph verbatim, otherwise a region mapping from `Svc/PanelCladdingMatchFeasibilityService.cs`; an unconfigured source fails `PANEL_CLADDING_MATCH_SOURCE_NOT_CONFIGURED` | `Svc/PanelCladdingMatchPlanningService.cs`, `Live/LivePanelCladdingMatchService.cs` |
| PCmatchCrv | Source, targets with equal H/V counts | `UD_FRAME_CONFIG` + `UD_FRAME_ASSIGNMENTS`; offsets and cladding stay | `Svc/PanelCladdingCurveMatchPlanningService.cs` |
| PCcrvTemplate | Panels, H or V priority | Maximal merge runs on the priority axis, split at missing segments and hide changes; panels already merged are skipped (all skipped = success, no Undo) | `Svc/PanelCladdingCurveTemplatePlanningService.cs` |
| PCsyncSrf | Panels, associated surfaces (and curves) | Offsets from surface edges plus stored tracks protected by complete `Merge_Mark` coverage (unmarked stored tracks without geometric evidence are dropped); tracks aligned to the stored layout and masks remapped (`Svc/PanelCladdingLayoutReconciliationService.cs`); owner graph and logic from coverage and material layers (a saved owner is kept when the covered cells resolve to it); surface PID/CID/`Cladding`/`Merge_Mark`/lot/name | `Svc/PanelCladdingSurfaceSyncPlanningService.cs`, `Live/LivePanelCladdingSurfaceSyncRepository.cs` |
| PCsyncCrv | Panels, associated curves | Curve-inferred offsets (authoritative) and topology from curve spans; stored hidden segments without a curve stay hidden; curve PID/CID/`CRV`/lot/colour/name; cladding keys only on configured panels | same |
| PCbake | Panels | Managed surfaces/curves (above), panel CID, point order; issue dots for skipped panels | `Live/LivePanelCladdingUpdateService.cs` |
| PCpid | All panels in the project panel scope as context | PID, CID, elevation, level, placeholders, name, point order; selected panels only | `Svc/PanelCladdingPidPlanningService.cs`, `Live/LivePanelCladdingPidService.cs` |
| PCreport | Whole model, read-only | Nothing; optional `.xlsx` export (`Summary`, `Issues`) | `Svc/PanelCladdingComplianceService.cs` (rules L01–L08, A01–A14, D01–D06) |
| PCtemplatePNL | Naming sheet | Sheet layout and `PNLFormat` property; document mirror; works whatever the naming switch | `Infrastructure/File/OpenXmlPanelNamingTemplate.cs` |
| PCauto | `PanelCladdingEditor.AutoAttributesOff`, `PanelCladdingEditor.NamingConventionSync`, `PanelCladdingEditor.CladdingCellKeys` | Those document strings (`none` when every auto key is on; never deleted, because an absent string means the default; the output switches as `on`/`off`); turning an output switch on needs a confirmed take-over warning; no panel is written by the command itself | `Svc/PanelCladdingAutoAttributeSettings.cs`, `Svc/PanelCladdingOutputSettings.cs`, `UI/AutoAttributesDialog.xaml` |

The compliance rules reuse the commands' own predicates and services, so the report and the commands agree; add a rule there when you add a document invariant.

## UI architecture

- WPF, code-behind; there are no view models.
  `UI/PanelCladdingEditorController.cs` is the only bridge from the window to Application services (load, project, save, catalogue, PDF import).
- `UI/PanelCladdingEditorCommand.cs` keeps a single modeless `PanelCladdingEditorWindow`, owned by Rhino's main window (`WindowInteropHelper.Owner = RhinoApp.MainWindowHandle()`); rerunning loads the new panel into it.
- The window holds the edit session: values, offsets, deleted/merged/hidden segment ids, its own snapshot undo stack, and dirty flags per scope.
  Edits are previews until Save; Save Cladding is refused while structural edits are unsaved; a grid-size change on a configured panel needs Save Both (`PANEL_CLADDING_LOGIC_REQUIRES_SAVE_BOTH`, `PanelCladdingSaveService.cs`).
- `UI/PanelCladdingGridCanvas.cs` (`Canvas`, custom `OnRender`) draws cells, segments and dimensions and raises events (drop, dimension edit, placement, zoom); it never writes.
  It resolves owner boundaries with the same `PanelCladdingLogicalCellService` and `PanelCladdingRegionService` as save: edges between logical cells of one region are dashed.
- Extrusion assignment is suspended by `_extrusionAssignmentEnabled = false` in `PanelCladdingEditorWindow.xaml.cs`; handlers, payloads and save are kept.
- Viewport feedback goes through `IPanelViewportHighlight` (`LivePanelViewportHighlight`, a read-only display conduit retargeted after each successful load).
  It draws the edited panel in red and its companions, the same-type panels of the current view, in thinner cyan.
- **Same type** (`Svc/PanelCladdingSameTypeService.cs`, `Live/LivePanelSameTypeService.cs`).
  Same cladding compares a canonical signature of the parsed cell map read by `PanelCladdingKeyService.ReadCladdingCellValues`: every cell's material and the partition of cells into regions, independent of key order, spacing, case and which cell of a region owns the material.
  Same extrusion compares the canonical `UD_FRAME_CONFIG` text (`PanelCladdingSameTypeService.FrameConfigSignature`), so the group is the same whether or not `CW_1.08` is written; a panel without logic, or without a readable configuration, has no group in that view.
  Candidates are every Brep in the project panel scope (`IsPanelLayerPath`), locked, hidden and reference panels included; the conduit skips panels it cannot draw, and the batch skips panels it cannot write.
  The window computes the groups from the stored values after each load and save, and again before a save with the switch on, so the preview and the targets come from the same code.
- **Apply to same type.**
  The canvas switch (`ApplyToSameTypeToggle`) is reset to off by the public `LoadPanel`, not by the reload after Save Both.
  With it on, `PanelCladdingSameTypeService.PlanApply` picks the groups from the save scope and blocks the batch when an extrusion save changes the H/V counts; `ISameTypeApplyPrompt` confirms, offers this panel only when blocked, and Cancel writes nothing.
  `LivePanelSameTypeService.SaveAndApply` opens the Undo record "Save Panel Cladding (Same Type)", runs the normal editor save inside it, then `LivePanelCladdingMatchService` with the `PCmatchSrf` and `PCmatchCrv` planners from the saved panel; the nested records of the save and the match return 0 and are not ended, so the whole save is one Undo step.
  Skipped targets get check dots of command `PCeditor cladding` or `PCeditor extrusions`; when a match fails as a whole, the panel and the targets already written are restored.
  The written panels are left selected, and nothing is baked.
  PCreport's modeless window navigates through `IPanelReportNavigator`.
- Dialogs (`MaterialSetupDialog`, `ExtrusionSetupDialog`, `MaterialCategoryDialog`, `PanelNumericEditorDialog`) take injectable prompts: `IMaterialColorPicker` (Rhino colour dialog, hence the WindowsForms framework reference), `IMaterialCategoryPrompt`, `IExtrusionCatalogueClearPrompt`.

## Test seams

- Smokes (`tests/Smoke/<capability>/`) reference the project with `PanelCladdingTestHost=true` and copy RhinoCommon locally; all build into `artifacts/tests/bin/<Configuration>/`, so build them serially and rebuild the production project before packaging.
- Pure planners are tested directly with in-memory user-text dictionaries; shared fixtures are in `tests/Shared/` (`CladdingLogicFixture.cs`, `RegressionPaths.cs`).
- Ports replaced by fakes: `ILivePanelCladdingRepository` (capturing/stub repositories for the editor and save), `ILivePanelCladdingSurfaceSyncRepository`, `IPanelCladdingWorkbookRepository`, `IPanelReportNavigator`, `ILivePanelSameTypeService`, the prompt interfaces (including `ISameTypeApplyPrompt`); `IPanelViewportHighlight` is optional.
- WPF windows and the canvas render off-screen in-process; private switches and fields are reached by reflection.
  There is no `InternalsVisibleTo`, so `internal` Live services are covered by the live suite (`tests/Live`, inside Rhino, not part of `Run-Regression.ps1`).
- Parts that need a Rhino host print `[SKIP]` in a plain run; a managed pass is not live acceptance.

## Changing the model safely

- New panel key: add the constant in `PanelCladdingKeyService.cs` (or the owning service), decide its class (authority, derived, output, hand input), include it in the fingerprint if the editor depends on it, in `PanelCladdingKeyService.UserDefinedValueKeys` if it is a `UD_` value PCclear's UD option should remove (offsets belong to the H&V option through `IsOffsetKey`; outputs are never cleared), and in a compliance rule if it can be wrong in a model.
- Retiring a key: add its exact name to `PanelCladdingKeyService.DeprecatedKeys` and stop reading and writing it; nothing migrates or deletes it except PCclear, and PCreport lists it.
  Match it by its full name only, never by number, and never reuse a number that old panels may still carry with another meaning.
- Writes that change cladding, topology or identity go through `LivePanelCladdingCidService.Normalize`; every mutating command plans the whole batch first and applies it in one named Undo record (see Command pipeline).
- Update the package README, this guide and the smokes the change affects (see the [contributing guide](../CONTRIBUTING.md)).

## Implementation notes

These notes keep the reasons that used to sit in code comments and are not obvious from the code.

- `UD_PLANE` is stored as `{ox, oy, oz};{xx,xy,xz};{yx,yy,yz}`: the origin is the lower-left corner of the panel, Y is up and X is right seen from outside, and Z = X × Y points out of the facade.
  A stored frame is kept when its origin is within the tolerance and its axes are parallel to the computed ones, whatever its number format.
- PCpid groups panels into rows and columns by comparing each coordinate with the first value of the row or column, not with the previous one, so a chain of near-equal values never merges rows whose ends are farther apart than the model tolerance.
- The four-point standardization works relative to a nearby point to avoid losing precision at large coordinates, and repeats the standard sequence exactly: clockwise rebuild, front and back flip, then the default `SwapUV`.
- PCpid setup never overwrites a key that already exists, in any case and even when blank, because many of those fields are filled by hand.
  Rhino does not reliably keep empty user strings, so a blank value is stored as a single space, the same convention the editor uses for unassigned cells.
- The auto attributes are written on idle outside a command, because changing the document inside object events is unsafe; object events only queue object ids, and Undo is left to restore the values recorded with the previous geometry.
- PCbake reads the panels again after its CID writes, so selection and generation see the same document state, and checks layer names and CID claims before any write, so one bad panel cannot fail the whole run halfway.
- The naming-convention workbook is edited in a copy that is moved over the original in one step, as Excel saves.
  `File.Replace` is not used because it needs a backup file, and a cloud drive such as Egnyte can hold that backup so it cannot be removed.
  Temporary and backup files of an earlier save that a sync client held are removed once they are over a minute old.
- A cell is written as a number only when its text is exactly how Excel would show that number, so codes such as `01` keep their leading zero.
  Equal fonts and formats are reused, so repeated saves do not grow the stylesheet.
- The viewport highlight draws in `DrawForeground`, where depth testing is off, so it stays legible on coplanar panels and generated cladding.
  It draws the Brep edges with `DrawCurve`, because the integer of `DrawBrepWires` is wire density, not pixel thickness (`tests/Checks/Test-ViewportHighlightDrawing.ps1`).
  The edited panel keeps the dark 6-pixel halo under a 3-pixel pure red line; companions are 2-pixel cyan without a halo and are drawn first, so the red outline stays on top where panels share an edge.
  Companion Breps are looked up by id once per viewport redraw rather than cached, so a moved or edited panel is never drawn stale.
- PCweb starts the Wireframe Web launcher through the shell and reads its output from files, so the launcher inherits none of Rhino's handles; a browser it starts would otherwise hold Rhino's handle on the open model and Rhino could no longer save it.
  The launcher's output files are read shared and deleted when possible, and files older than a day are removed on the next run.
- The material and extrusion catalogues keep loading the valid rows of a workbook; a malformed row stays editable in Excel instead of stopping the editor.
- Time-dependent infrastructure takes a `TimeProvider` (`OpenXmlPanelNamingConventionWorkbook`, `OpenXmlPanelNamingTemplate`, `WireframeWebLauncher.Open`), so tests drive it with `tests/Shared/ManualTimeProvider.cs`.

## Enforced rules

This is the closed list of rules the repository enforces in code.
Each one fails the check command `tools/check.ps1` when it is broken; anything not listed here is advice.

1. One command checks the repository and exits non-zero on any failure: `tools/check.ps1`, run by the pre-push hook and, as `tools/check.ps1 -Full`, by Super Agent (`.superagent2/check.json`).
   Only when `SUPERAGENT2_HUB_VERIFIES=1` is set and `-Full` is not given does it run a quick subset that skips the Release build and the unaffected smokes; the choice is made by `Get-CheckMode` in `tools/CheckSupport.ps1` and tested by `tests/Checks/Test-CheckMode.ps1`.
2. The build uses the .NET SDK pinned in `global.json`, and a downloaded SDK must match the SHA-512 pinned in `tools/dotnet-sdk.json`.
3. NuGet packages restore only from the committed `packages.lock.json` files.
4. Every project builds in Debug and Release with nullable reference types on and warnings as errors.
5. Every managed smoke in `tests/Smoke/` passes in Debug and Release, with no list of accepted failures.
6. No tracked file carries client project data: the content guard checks file types, raw live-output folders, company project-folder paths and the private client list.
7. The compiled RHP carries an assembly-level GUID equal to the plug-in class GUID and the package manifest `pluginId`, and its version equals the manifest version.
8. No project references code outside the repository or MCP_Rhino.
9. Text files are checked out with LF line endings (`.gitattributes`), except `.cmd` files.
10. No tracked file holds a comment: C# (Roslyn), PowerShell (the PowerShell parser), XML, YAML, shell, git, solution, batch and JSON files, and HTML comments in Markdown (`tools/RepoCheck`).
    A file type without a comment rule fails the check, so the list of file types stays closed.
11. Markdown and plain-text documents have one sentence per line, and no sentence is wrapped onto the next line (`tools/RepoCheck`).
    Headings, tables, HTML lines and code blocks are not prose.
12. Tests take time from a clock they control: C# test projects cannot use the system clock, `Stopwatch`, sleeps, delays, timers or waits with a time limit (`tests/BannedSymbols.txt`), and test scripts in `tests/` neither sleep nor wait with a time limit (`tools/RepoCheck`).
    The live suites in `tests/Live/` are excluded (see the decision log).

13. The pre-push hook always runs the client data guard, and skips the full check only when every pushed commit's tree hash was recorded by a clean full pass (`check-passed` in the git directory) or `SUPERAGENT2_HUB_VERIFIES=1` is set; the `repository-content-guard` smoke tests both skips and the guard under the variable.

The exclusions from rules 10 to 12 are listed in one place, `tools/RepoCheck/Exclusions.cs`.
