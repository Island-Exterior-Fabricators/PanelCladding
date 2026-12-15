# PanelCladding decision log

This log records why PanelCladdingEditor works the way it does where the code alone does not say.
Many of these choices were made after a live failure or at the user's explicit request, and several look odd or redundant until you know the reason.
Read the entry before you reverse one of them.
If you still change it, add a new entry at the end and mark the old one superseded rather than rewriting it.
Entries are in chronological order by the date each decision was first taken, newest last, and later refinements of the same decision are folded into its entry.
Each new entry gives the date and a title, then what was chosen, why, and what the other options were.
Key, command and file names are today's names unless an entry says otherwise.
The original development records are kept at git tag `records-2026-11-06`.

### 2026-08-04 — Standalone plug-in with a fixed identity

**Decision:** PanelCladdingEditor is a standalone Rhino 8 plug-in.
It has no MCP_Rhino, Router, Transport, MCP SDK or dependency-injection dependency, and since 2026-10-13 it has its own repository.
The product name, the plug-in GUID `7C1A4D3B-5E29-4F68-9A72-1D8C6B0F4E35` and the command GUIDs do not change.

**Why:** The first version was built inside `MCP_Rhino.Server`, and the user then required the editor to be independent of MCP_Rhino.
The current GUID replaced a development identity that Rhino had stored and kept reporting as "ID already in use".
A new GUID makes Rhino treat the plug-in as a different product.

**Status:** current

### 2026-08-04 — H/V offsets are orthogonal distances in the panel frame

**Decision:** `CW_2.03_OFFSET_H<n>` and `CW_2.04_OFFSET_V<n>` are distances from the lower-left corner of the panel envelope, measured in the panel's local frame.
This holds on curved panels too: they are never UV or arc-length distances.
If the grid cannot be projected cleanly onto the geometry, the panel is refused rather than shown with a fake flat grid.

**Why:** That is the meaning the original Grasshopper workflow and its users gave these keys, and a key's meaning must not change with curvature.
A misleading grid is worse than a refusal.

**Status:** current

### 2026-08-04 — One Undo record per command, all-or-nothing batches

**Decision:** Each command that changes the document commits in one named Undo record and opens none when nothing changes.
It validates every selected object before changing any, and if a later write fails it restores the objects it already changed.
Since 2026-09-03, services that can run inside a command (bake, PCpid) join the record Rhino already has open (`CurrentUndoRecordSerialNumber`).
They end or undo only a record they opened themselves.

**Why:** The user should recover with one Undo.
Rhino has no transaction across many objects, so a half-applied batch is hard to diagnose.
Inside a command Rhino refuses a nested `BeginUndoRecord`, and closing the command's own record breaks Rhino's tracking of who owns it.

**Status:** current; for `PCbake`, superseded in part on 2026-11-25 by "PCbake skips a failing panel and marks it with a dot" (the single Undo record and the rollback of a failed write stand)

### 2026-08-05 — Plug-in id comes from the assembly-level GUID; the RHP is built directly

**Decision:** `AssemblyInfo.cs` declares `[assembly: Guid(...)]`, equal to the plug-in class `[Guid]`, the package manifest `pluginId` and the HKCU key.
The project compiles straight to `.rhp` (`TargetExt`).
A package that also contains a same-name `PanelCladdingEditor.dll` is rejected.

**Why:** RhinoCommon reads only the assembly-level attribute.
Without it each such RHP gets `Guid.Empty` and the second one fails to load, and an early test passed because it checked the class GUID instead.
A DLL copied to `.rhp` kept a `.deps.json` that named the DLL, so no command registered.
An RHP beside a same-name DLL is found twice.

**Status:** current

### 2026-08-05 — Registry-only per-user install, loaded at startup

**Decision:** The zip installer places the plug-in under `%LOCALAPPDATA%\PanelCladdingEditor\plugin\<version>` and registers it under HKCU with `LoadMode=1` and `DirectoryInstall=0`.
The plug-in loads `AtStartup`, and the installer moves any Package Manager copy aside.
While Rhino runs, the installer only stages the bundle and never replaces loaded files.

**Why:** A second copy under Package Manager caused "ID already in use" and missing commands, so Rhino must have exactly one place to find the plug-in.
Loading at startup registers the commands before first use, and Rhino cannot replace a plug-in that is already loaded.

**Status:** current

### 2026-08-12 — Merged regions are owner and reference cells

**Decision:** A cell whose value is another cell's label (for example `1A` holding `0A`) belongs to that owner's region.
The owner is the cell in the lowest row, then the lowest column.
Regions must share edges, and a reference to a blank or unknown cell is an error.
Deleting an intermediate segment merges the cells on both sides, and the same rule picks their representative.

**Why:** Neighbouring cells can form one physical piece across a divider, and the panel's own user text must describe that completely.
A fixed rule for the representative keeps keys stable and matches what the editor shows.

**Status:** current (stored in `UD_CLADDING_LOGIC` since 2026-10-27)

### 2026-08-12 — Native WPF editor owned by Rhino's main window

**Decision:** The editor is a single-instance WPF window (`net8.0-windows`, `UseWPF`) whose owner is `RhinoApp.MainWindowHandle()`.
It uses no Eto, WebView, HTML or Rhino dock panel.

**Why:** The design handoff had to become a real desktop window rather than an embedded web page, and the plug-in targets only Rhino 8 on Windows.
The first editor was an Eto window.

**Status:** current

### 2026-08-13 — The workbook is a project material catalogue, not panel data

**Decision:** Cell, offset and layout data live only in Rhino user text.
The `.xlsx` holds only the `Materials` and `Extrusions` sheets the plug-in manages, and saving a panel never opens it.
Workbook writes go through a temporary copy, touch only those sheets, and use OpenXML rather than Excel automation.

**Why:** Material setup must be shared across a project.
The earlier per-type preview sheets made Excel part of every save and were not useful.
Rhino Undo cannot reverse a write to an external file.

**Status:** current

### 2026-08-18 — Narrow WindowsForms framework reference

**Decision:** The project references `Microsoft.WindowsDesktop.App.WindowsForms` as a `FrameworkReference` and must not set `UseWindowsForms`.

**Why:** RhinoCommon's `ShowColorDialog` overloads need WinForms metadata (`IWin32Window`).
`UseWindowsForms` adds global usings whose `Color`, `Brush`, `Point` and input types clash with WPF throughout the code.

**Status:** current

### 2026-08-18 — PCcreate reads the grid from guides conservatively

**Decision:** PCcreate takes panels first, then guide curves, and writes nothing unless every panel has an applicable guide.
A guide counts for a bay only if it covers the whole bay; touching an endpoint does not count.
Empty tracks are dropped until none remain, and since 2026-10-06 all new segments start unmerged.

**Why:** A mistaken selection would otherwise reset a panel to a 1x1 grid, and incidental contact created false offsets and dividers.
Reading continuous guides as merges left new curves merged, which users did not want.
Merges now come only from the editor, PCcrvTemplate or sync.

**Status:** current; "writes nothing unless every panel has an applicable guide" superseded on 2026-12-01 by "PCcreate skips a panel without applicable guides and creates the rest" (a panel without one is still never reset)

### 2026-08-18 — Sync trusts geometry, not stored ids or grid indices

**Decision:** PCsyncSrf and PCsyncCrv match surfaces and curves to panels by position (geometric coincidence) and treat stale PID/CID values as fixable.
They also line up old and new H/V tracks by geometry, so topology and curve names follow the tracks that remain; curves are renamed, not respawned.
A panel with any ambiguity is skipped whole and left selected while the others continue.

**Why:** Hand-edited geometry must be usable as the authority for the layout.
Resetting topology after a small surface split threw away unrelated design work.
One bad panel must not block a large selection.

**Status:** current

### 2026-08-18 — Registered commands are user-facing only, with stable GUIDs

**Decision:** No test or smoke command is registered; validation lives in `tests/`.
A rename changes only `EnglishName`, never the command class or its `[Guid]`, and adds no alias.
Since 2026-10-31, names are `PC` plus camelCase (`PCeditor`, `PCmatchSrf`, `PCtemplatePNL`).

**Why:** Rhino shows every registered command in autocomplete, and aliases would keep the old names registered.
Rhino command lookup ignores case, so the casing change did not break any macros.

**Status:** current

### 2026-08-18 — Topology as binary segment, merge and hide masks

**Decision:** Panel topology was stored as versioned Base64 bit masks.
Each mask had a header with the grid size.
The masks were later stored only when not default and renumbered to `CW_2.10_MERGE_MASK`, `CW_2.11_HIDE_MASK` and `CW_2.12_DELETE_MASK`.

**Why:** The header stopped a mask from being applied to a grid of a different size.
At the user's request the masks became one combined configuration on 2026-10-07 and then readable text.
The mask keys are now read only as a legacy fallback.

**Status:** superseded by "Frame configuration is readable text on the panel plus a code"

### 2026-08-19 — A blank cell is stored as a single space

**Decision:** Unassigned cells, and the blank placeholder keys that PCpid adds, are written as `" "` (`PanelCladdingKeyService.PersistedBlankCellValue`).
Every reader trims the value.

**Why:** Rhino deletes a user-text key whose value is set to an empty string, which would drop the cell from the layout.

**Status:** current

### 2026-08-19 — Hide is distinct from delete

**Decision:** A hidden segment keeps the cells on both sides separate but produces no extrusion.
A deleted segment merges those cells.
If every segment of a track is deleted, the track is removed and later rows or columns are relabelled.
Hidden segments never cause that removal, and merges cannot cross hidden or deleted segments.

**Why:** A material boundary can need separate cells with no frame member behind it.
Treating it as a deletion would merge or renumber cells.
A track with every segment deleted had left phantom grid lines and dimensions.

**Status:** current

### 2026-08-19 — Surface and curve commands are independent families

**Decision:** Surface work (`PCsyncSrf`, the Surfaces scope of `PCbake`) and curve work (`PCsyncCrv`, `PCmatchCrv`, the Curves scope) neither need nor write the other family.
Surface sync on its own never removes a structural H/V track without proof; see the `Merge_Mark` entry.

**Why:** Users must be able to regenerate or reconcile one family alone.
Surface geometry cannot tell an obsolete divider from a mullion that one cladding piece spans on purpose.

**Status:** current

### 2026-08-19 — PCmatchSrf copies the source cell graph exactly, and nothing else

**Decision:** PCmatchSrf writes each source cell's stored value exactly, so references stay references.
It writes only cell assignments and keeps the target's offsets, frame configuration, IDs and other keys.
It overwrites targets that already have assignments, and it reads every write back before accepting the batch.

**Why:** The first match command (2026-08-05) copied offsets, but offsets describe the target's own layout.
A later version rewrote the source graph into a standard form and silently replaced the user's choice of owner cell.
Refusing targets that already had assignments meant a half-written target could never be repaired.
A successful `ModifyAttributes` call did not prove that the writes had landed.

**Status:** current

### 2026-08-19 — Cladding logic as a material-free hint

**Decision:** `CW_2.08_CLADDING_LOGIC` held only owner and reference labels as JSON.
It was derived from the `CW_4.xx` cell keys, was explicitly not a source the user edits, and let sync keep the user's choice of owner cell.

**Why:** Without it, sync always chose the top-left cell as owner.
At the user's request the logic key later became the single source, materials included.

**Status:** superseded by "`UD_CLADDING_LOGIC` is the only cladding read source"

### 2026-08-20 — The panel owns extrusion assignments

**Decision:** Frame and extrusion profile assignments are a versioned JSON payload on the panel (now `UD_FRAME_ASSIGNMENTS`), and baked curves only carry copies.
Merging segments combines their codes, deleting a segment drops its codes, and formula text such as `LL` or `(LL+mod)*n` is kept exactly as written.

**Why:** One continuous baked curve must carry one unambiguous take-off set, while the panel stays the place users edit.
Take-off reads the formula text, so its exact format must not change.

**Status:** current

### 2026-08-20 — Skia native DLLs sit beside the RHP

**Decision:** The package build copies `libSkiaSharp.dll` and `libHarfBuzzSharp.dll` into the plug-in folder itself, as well as into `runtimes/win-x64/native`.
PDF rendering uses `PdfPig.Rendering.Skia`.

**Why:** When Rhino loads a plug-in it does not find native DLLs in nested runtime folders, and this failed in the field with `0x8007007E`.
PdfPig with Skia needs no external Poppler or Python.

**Status:** current

### 2026-08-25 — `Merge_Mark` is the only proof that keeps a track

**Decision:** Every baked cladding surface records the cells it covers in `Merge_Mark`, owner first (`0A;1A`).
In PCsyncSrf, a stored H/V track with no matching surface edge survives only if a complete, valid set of `Merge_Mark` values shows one surface spanning it.
The key replaced `CW_1.03_CLADDING_CELLS`, which is read only to migrate old documents.

**Why:** Keeping every stored offset doubled tracks when surfaces moved.
The editor's owner graph cannot prove which cells a surface actually covers.
Marking only merged surfaces would leave the unmarked ones ambiguous.
The `CW_1.03` prefix wrongly suggested a panel key.

**Status:** current

### 2026-08-26 — The installer writes the full registration; Rhino then owns root and CommandList

**Decision:** The installer writes the complete HKCU record: root identity, `LoadMode=1`, `DirectoryInstall=0`, `PlugIn\FileName` and the exact `CommandList`.
It rejects the short form with a `FileName` value on the root key.
Once Rhino loads the plug-in, it rewrites the root and `CommandList`, but `PlugIn\FileName` stays as the installer wrote it.

**Why:** Rhino 8 ignored the short first-load form and never loaded the RHP, yet a mix of both forms passed the old validator.
`PlugIn\FileName` never repairs itself, so only `-Mode Validate` and the timestamp check catch a stale path there.

**Status:** current

### 2026-09-03 — Installer self-validation is not proof of installation

**Decision:** A production install counts only when two checks pass:
- A fresh process, started after the installer exits, reads the real registry and finds the new RHP and the exact `CommandList`.
- The next Rhino start loads that RHP.

Until then the previous RHP stays in place.
The agent's sandboxed shell does not install; installs run from the user's Terminal panel.

**Why:** Version 1.0.70 passed validation while the real registry still pointed at the removed 1.0.69 RHP, because the sandbox redirected the registry writes.
It happened again on 2026-10-26 and left the commands unknown for several minutes.

**Status:** current

### 2026-09-03 — Managed scope: only objects under managed layer roots count

**Decision:** CID conflict checks and the discovery done by sync and bake consider only surfaces and curves under the managed layer roots, through one shared check.
The same PID or CID elsewhere, such as in detail models or wireframe copies, is ignored.

**Why:** A search of the whole document let copies made for detail modelling block baking and get pulled into sync.
Separate checks for spawn and sync had drifted apart.

**Status:** current (roots renamed by the 2026-10-23 layer standard)

### 2026-09-03 — Baking reconciles managed objects in place

**Decision:** For the selected panels, baking:
- updates the object for each expected CID in place, keeping its Rhino object id;
- creates missing objects and deletes managed objects of that PID whose CID is no longer expected;
- changes locked or hidden objects with `ignoreModes` and keeps their mode;
- skips groups of panels that share a CID;
- keeps old dependent objects that several panels could own, instead of assigning them by PID.

**Why:** Stable object ids protect references to those objects elsewhere.
Lock and visibility only control display and editing, so they must neither block the update nor be reset silently.
Parent and child panels share a PID, so ownership cannot be worked out from the PID alone.

**Status:** current (as `PCbake`)

### 2026-09-16 — PCcrvTemplate never overwrites configured merges

**Decision:** Panels that already have merge runs are skipped and reported, and the others get the template.
A selection where every panel is configured succeeds without changing anything.

**Why:** The user asked that hand-configured merges never be overwritten and never block a batch.
This replaced a rule that rejected the whole batch, which had itself replaced overwriting.

**Status:** current

### 2026-09-23 — The CID role suffix is derived from the PID

**Decision:** A panel's CID is rebuilt from the `CID-` form of its PID plus a role suffix (`_P`, `_C`, `_C1`), never by adding to the stored CID.
The role now comes from the unit type (`CW_1.06_UNIT_TYPE`: C, F, L or Z) and, for L and Z panels, from lowercase `parent`/`child` in `CW_5.00_DEFINITION_A`.
If the unit type is not specified, the stored CID is kept.

**Why:** Rebuilding from the PID means re-runs and role changes cannot stack suffixes.
An explicit flat or curved type must remove a stale suffix, so "no suffix" has to be different from "not specified".

**Status:** current

### 2026-09-30 — User key renames ship with a document migration

**Decision:** When the user renames attribute keys, live documents are migrated together with the new plug-in version, and older builds are not run on them.
`CW_1.05_RELEASE` became `CW_1.05_LOT` with no fallback to the old key.
Lot values are copied to dependent objects as trimmed raw text and never trigger geometry changes.

**Why:** The user owns the attribute schema, and an older RHP would recreate old keys beside the new ones.
Lots are identifiers, so leading zeros and text must survive.

**Status:** current

### 2026-09-30 — Cladding type identity suspended, code kept dormant

**Decision:** The derived cladding type code and signature are no longer generated, read or written.
Saves, and syncs that change a panel, delete the retired keys (`CW_2.14_CLADDING_TYPE` and its earlier names, `CW_4.00_*`, `Signature`).
The identity and workbook code stays in place for a redesign.

**Why:** The user is reconsidering what a combined identity should contain, and a stale hash would mislead.
Two lessons for the redesign:
- The short code was never the identity; a full versioned SHA-256 signature was stored.
- An identity based on materials only broke once merged regions existed.

**Status:** current

### 2026-10-07 — PCpid numbers from user-picked references and infers nothing

**Decision:** PCpid takes north from the outward normal of a north panel the user picks, and levels from bottom edges relative to a first-floor panel the user picks.
It takes bays from aligned left edges and never fills in missing floors or bays.
It reads the whole panel-layer tree for context, writes only the selected panels, and rejects any duplicate PID in that tree.

**Why:** A guess based on the building's centroid mislabelled a set-back facade.
Panels of different heights must be compared by their bottom edges.
Before PCpid read the whole tree, the numbers changed with the size of the selection.

**Status:** current

### 2026-10-07 — Point order is fixed inside the command; curved panels are never flattened

**Decision:** PCpid and baking normalise four-sided panel surfaces in this order: lower-left start corner seen from the front, clockwise corners, four-point rebuild, front/back flip, then `SwapUV`.
This happens inside the command's own Undo record and before dependent objects are generated.
Curved, non-four-sided, holed or degenerate panels are reported and skipped.

**Why:** A separate scripted pass would split the work across two Undo records.
The rebuild changes the surface's UV parameters, so generation must come after it.
Flattening, or taking corners from a bounding box, would change real geometry.

**Status:** current

### 2026-10-14 — Releases are per-user and immutable

**Decision:** A release is a zip with a SHA-256 checksum that installs to LocalAppData and HKCU without elevation.
The installer refuses a registration that belongs to another product before moving any file, and restores the previous HKCU export if installation fails.
Published assets and release notes are never replaced.
A fix is a new version, and the `vX.Y.Z` tag goes on the commit that built the package.

**Why:** A release test found a path, after the installer refused a repair, that could delete another product's registration.
The installer decides replacement and rollback by version number.
The RHP product version embeds the commit it was built from (`1.2.5+<commit>`).

**Status:** current

### 2026-10-23 — IDs use `-` inside an identifier and `_` between components

**Decision:** IDs look like `PID-ABC-N2-05-05` and `CID-ABC-N2-05-05`, with roles `_P`/`_C`, cells `_0A` and curves `_FRM-0`.
The retired `PID_…` form is not read as an ID.
Since 2026-10-06, Rhino object names are the CID without `CID-<project>-` and are overwritten on every plug-in write.
The CID itself is never changed to produce a name.

**Why:** This was the user's decision.
Accepting both forms would let mixed IDs exist in one document.
Documents were migrated by swapping the two characters, which converts every old ID exactly.
Object names must follow the ID through every command.

**Status:** current

### 2026-10-23 — Project layer standard

**Decision:** Each kind of object has a fixed layer:
- Panels: `<CODE>-IEF-Wireframe::Surfaces - PNL::Surfaces - <type>`
- Curves: `<CODE>-IEF-Wireframe::Curves - PNL::Curves - <type>`
- Cladding surfaces: `Reference::Surfaces - STEP::Surfaces - <prefix>::<material>`

The project code comes from the file name (`ABC - Wireframe.3dm`).
Older root layers are no longer recognised, and PCreport flags them.

**Why:** The project wireframe holds copies with the same PID and CID, and these must stay out of conflict checks and sync.
Any project must work without configuration.

**Status:** superseded in part by "Plug-in curves are written to `Reference::Curves - STEP`; `Curves - PNL` is left alone" (curves)

### 2026-10-23 — Frame configuration is readable text on the panel plus a code

**Decision:** Planners write the readable configuration (`2H 1V | delete … | merge … | hide …`) to `UD_FRAME_CONFIG`.
Live writes derive a two-letter `CW_1.08_FRAME_CONFIG` code from it through the naming sheet.
Codes skip I and O and are never reassigned or reused, and change detection ignores the derived code.

**Why:** These were the user's decisions.
Keeping the full text on each panel means layouts still read and load when the sheet is locked or missing.
A code without its text fails with `PANEL_FRAME_CONFIG_BACKUP_MISSING` rather than guessing.

**Status:** superseded in part on 2026-12-15 by "Panel data is read only from `UD_` keys; deprecated keys have no effect": a code without its text no longer fails but reads as the full lattice with a warning; and in part on 2026-12-15 by "The naming sheet and the `CW_1.08` / `CW_4` outputs are behind two PCauto switches, off by default": the code is derived from the model's own registry, not the sheet, and only written with naming convention sync on; the readable text stands

### 2026-10-23 — The naming sheet is written on save and never blocks it

**Decision:** After each save of the main model (named exactly `<CODE> - Wireframe.3dm`), the plug-in updates only its own columns of `<CODE> - Naming Convention.xlsx`.
It edits a copy and moves it over the original.
A locked sheet only produces a warning, and the next save catches up; if nothing changed, nothing is written.
Since 2026-10-26, other models read the sheet but do not write it.

**Why:** `File.Replace` needs a backup file, and the project share and a synced cloud drive keep hold of that backup.
Several models share one sheet, and saving a secondary model changed which codes were marked used or unused.

**Status:** superseded in part on 2026-12-15 by "The naming sheet and the `CW_1.08` / `CW_4` outputs are behind two PCauto switches, off by default": the sheet is written only with naming convention sync on and no model reads it any more; the write rules stand

### 2026-10-26 — Per-project code format in the workbook; assigned codes never move

**Decision:** The code format for the PNL sheet is stored in the workbook custom property `PanelCladdingEditor.PNLFormat` (tokens `AA`, `A`, `A1`, `01`, `001`).
Sync updates the sheet in place:
- A code keeps its row, and new codes take the first free row.
- Descriptions that are not empty are never rewritten; differences are reported as conflicts.
- Unused codes are struck through.
- Rows are never cleared or reordered.

**Why:** A property inside the workbook is shared by every model of the project, survives editing in Excel, and uses no cell the team edits.
An earlier sync that rewrote the sheet dropped placeholder rows and turned numbers into text.

**Status:** current

### 2026-10-27 — Auto attributes are always on and stay outside Undo

**Decision:** On every panel in the `Surfaces - PNL` branch the plug-in keeps these values current:
- unit width, height and dimension (measured in the panel's own frame, five decimals, `<w>x<h>`)
- area (`F3` plus ` sqf`) and weight (PSF × area)
- `UD_PLANE` (object user text, `origin;X;Y`), which replaced the `Plane` key

It writes when Rhino is idle, outside Undo, only for keys that changed, and never while an Undo is running.

**Why:** This replaced the standalone AutoATT script.
A world-aligned bounding box gives rotated facades too large a width.
Writing only differences ends event loops, and Undo restores values that belong to the old geometry.
The old code read `Plane` from the wrong place, so stored planes were never used.

**Status:** superseded in part on 2026-11-30 by "Auto attributes can be switched off per key, except `UD_PLANE`"; the values, the idle writing outside Undo and the differences-only rule stand

### 2026-10-27 — `UD_` keys for plug-in payloads, migrated lazily

**Decision:** Payloads the plug-in writes use `UD_` keys (`UD_CLADDING_LOGIC`, `UD_FRAME_CONFIG`, `UD_FRAME_ASSIGNMENTS`).
Reads fall back to the legacy key, and the next plug-in write to a panel renames its legacy key.
There is no model-wide migration: legacy and retired keys are cleaned only on panels an operation touches.
Conflicting case variants, or a current value that does not parse, fail instead of falling back.

**Why:** The user changed the naming convention.
Old models must keep loading and migrate gradually without mass-editing panels nobody touched; the same rule retired `Signature` on 2026-08-19.
A silent fallback would hide corrupt data.
The logic key went from `CW_2.08` to `CW_2.13`, `CW_9.01` and then `UD_CLADDING_LOGIC`.

**Status:** superseded on 2026-12-15 by "Panel data is read only from `UD_` keys; deprecated keys have no effect"; the `UD_` key names stand, the fallback reads and the lazy migration are gone

### 2026-10-27 — `UD_CLADDING_LOGIC` is the only cladding read source

**Decision:** Cell materials are read only from `UD_CLADDING_LOGIC`: owner cells hold the material, and member cells hold the owner's label.
The `CW_4.xx_CLADDING_*` keys are written but never read.
A panel without cladding configured loads from H/V alone, and PCcreate never writes `CW_4` keys.
A configured panel whose logic no longer fits its grid fails with `PANEL_CLADDING_LOGIC_GRID_MISMATCH`.

**Why:** This was the user's decision: until the user configures cladding, loading depends only on H/V, and the plug-in must not generate or overwrite cladding data.
The accepted cost is that hand edits to `CW_4` keys are ignored and overwritten on the next save.

**Status:** current; since 2026-12-15 the one-time material read from `CW_4` for logic written before 1.2.4 is gone as well

### 2026-10-27 — Hand-filled keys belong to the user

**Decision:** The plug-in never writes or deletes `CW_1.09_FRAME_TYPE` and reads it only for the naming sheet; assignment payloads moved to `UD_FRAME_ASSIGNMENTS`.
PCpid adds missing setup keys as `" "` placeholders but never overwrites a key that already exists, in any letter case.

**Why:** Users fill in `CW_1.09` by hand.
The plug-in had rejected their values as invalid payloads, and PCcreate deleted them.
Placeholders give users the full set of keys without inventing business values.

**Status:** current

### 2026-10-27 — Yak is a second, exclusive install channel

**Decision:** `Build-PanelCladdingEditorYak.ps1` packages the same verified files as the zip.
It publishes only to a company source the user names and refuses `yak.rhino3d.com`; a folder source gets a file copy instead of `yak push`.
A machine uses the zip or Yak, never both, and switching to Yak starts with the zip's `Uninstall.cmd`.

**Why:** The user chose Rhino Package Manager over writing a self-update command.
With both channels installed, Rhino would find the same GUID twice, and the zip installer moves Package Manager copies aside anyway.
`yak push` to a folder demands a Rhino Accounts token.

**Status:** current

### 2026-10-28 — Tests live in `tests/`, and no failure is accepted

**Decision:** All rerunnable test code sits under `tests/` with one runner, `tests/Run-Regression.ps1`:
- It builds one project at a time (`-m:1`) into a shared `artifacts/tests/bin/<Configuration>/`, and each project keeps its own `obj`.
- Runs never write files tracked by git.
- A stale smoke test is updated, never accepted as a known failure.
- Probes that need RhinoCommon's native code report `[SKIP]` outside Rhino.

**Why:**
- Test code kept beside dated evidence drifted from it.
- Test runs rewrote committed images.
- Per-project output grew to about 16 GB.
- Five "accepted" failures hid real regressions.
- The RHP and the test DLL build from one project and clashed when built in parallel.
- Moving `obj` breaks WPF markup compilation.
- Rhino's native engine does not load outside Rhino.

**Status:** current

### 2026-10-31 — Excluded layers stay out of tracking but keep auto values

**Decision:** A layer segment containing "Not in Scope" or "By Others" (ignoring case, spaces, `-` and `_`) takes its panels out of PCpid, the naming sync, PCreport and curve routing.
Their values are left alone, and their PIDs still count as duplicates.
Auto attributes still refresh on them (`IsPanelBranchPath` versus `IsPanelLayerPath`).

**Why:** The user decided such layers need no tracking, and refusing a duplicate PID is better than creating one.
In live tests, stale sizes on excluded panels hid the real error, and some data is better than none.

**Status:** current

### 2026-10-31 — Extrusion assignment UI suspended behind a switch

**Decision:** `_extrusionAssignmentEnabled = false` in `PanelCladdingEditorWindow` hides the assignment drop zone and the profile catalogue.
The assignment code and the stored `UD_FRAME_ASSIGNMENTS` remain and still drive match, sync and bake.

**Why:** The user asked to remove assignment temporarily, and the switch keeps that reversible.
This is not dead code to delete.

**Status:** current

### 2026-10-31 — PCbake replaces the update and spawn commands

**Decision:** `PCbake` replaced `PCupdate`, `PCspawnSrf` and `PCspawnCrv`.
Its scope is Surfaces by default on every run, or Curves or All, and kinds outside the scope are untouched.
A panel that already owns any managed curve keeps all its curves: nothing is rebuilt, deleted or added.

**Why:** "Bake" names the direction, attributes into geometry, which is the opposite of sync; the spawn commands duplicated what update already did.
Existing curves carry hand work that a rebuild would lose while assignment is suspended.
To re-bake curves, delete them first.

**Status:** superseded in part on 2026-11-18 by "PCbake overwrites existing curves"; the command replacement and the Scope option stand

### 2026-10-31 — PCreport is read-only with fixed rules

**Decision:** `PCreport` writes nothing, opens no Undo record and offers no automatic fixes.
Its rules are fixed in code and reuse the plug-in's own checks.
It examines only objects on managed layers and reports missing keys as Info.
Retired layer names may appear in the source only in its `RetiredRootLayers` list.

**Why:** These were the user's decisions.
A rule that also checked unmanaged objects flooded a live model with rows for wireframe copies that must keep their PID, and it was removed.

**Status:** current

### 2026-11-01 — PCweb starts the launcher through the shell

**Decision:** `PCweb` depends only on the path to the Wireframe Web launcher (an HKCU value or the default) and on the launcher's arguments, output files and exit codes.
It starts the launcher with `UseShellExecute = true`, reads results from files, and waits off the UI thread for at most three minutes.

**Why:** With redirected stdout the launcher inherits Rhino's handles, including the lock on the open model.
The browser it starts outlives it, and later saves fail with "File Is Read-only".
Do not switch back to redirected streams.

**Status:** current

### 2026-11-04 — Fictional project codes are three letters

**Decision:** Examples and tests use `ABC` and `XYZ`, with `QRS` and `JKL` where a further project is needed.
The metal material category code in the material catalogue is not a project code and must stay.

**Why:** The repository is public and once held client data.
PCpid accepts only three-letter project codes, so longer placeholders broke smoke tests.
A blind replacement of that category code once broke the material category.

**Status:** current

### 2026-11-05 — Client-data guard in local hooks with a private denylist

**Decision:** The hooks in `.githooks` (`pre-commit`, `commit-msg`, `pre-push`), enabled by `tools/install-hooks.ps1`, run `Test-RepositoryContent.ps1`.
It checks against `content-rules.json` and against a list of real client names kept on each machine outside the repository (`%APPDATA%\PanelCladding\content-denylist.txt`).
Reports give the file, line and rule but never the matched text.
Live evidence goes to `%LOCALAPPDATA%\PanelCladding\LiveEvidence`, and `PcLive` refuses any folder inside a git working tree.

**Why:** Most leaked files were dumps from live runs written into tracked folders.
A smoke test over committed files catches leaks too late.
A list of real clients inside a public repository would itself be a leak.

**Status:** current

### 2026-11-06 — Living guides instead of per-change records

**Decision:** Changes no longer write PLAN, EXET or TEST records.
Each change updates the architecture, operations and decision guides, the package README and the release notes it affects, and its pull request description records what changed and how it was validated.
The former records are kept at tag `records-2026-11-06`.

**Why:** The records had grown larger than the source code (about 43,000 lines), nearly every commit had to touch them, and work stayed open in them because later verification was never written back.
The knowledge later work needs was spread over hundreds of dated files while the guides stayed thin, and dated evidence folders were where client data had leaked.

**Status:** current

### 2026-11-06 — Each checkout runs its own client-data hooks

**Decision:** Git must take the hooks from the checkout's own `.githooks` folder.
The Claude desktop app writes the main checkout's absolute `.githooks` path as `core.hooksPath` into the `config.worktree` of each worktree it creates; `tests/Run-Regression.ps1` replaces exactly that shape (worktree scope, another checkout's `.githooks`) with `git config --worktree core.hooksPath .githooks` and only warns about any other hooks folder.
The `repository-content-guard` smoke accepts any `core.hooksPath` that resolves to the checkout's own `.githooks` and fails on anything else.

**Why:** With the main checkout's path, a worktree's commits and pushes are checked by whatever branch the main checkout has checked out: a branch's own rule changes are not exercised, and no hook runs at all if that branch has no `.githooks`.
A relative `.githooks` works in every worktree because git runs hooks from the working tree root.
Changing only that one shape in the worktree's own config leaves a deliberately chosen hooks manager alone.

**Status:** current

### 2026-11-18 — PCbake overwrites existing curves

**Decision:** `PCbake` reconciles extrusion curves the way it reconciles surfaces.
Within the `Curves` or `All` scope, a curve whose kind, PID and CID are still expected is overwritten in place from the panel's current values, missing curves are created, and obsolete or duplicate curves are deleted.
Nothing asks the user to delete curves first.

**Why:** The user found that keeping every curve of a panel that already had curves made `PCbake` unable to apply changed panel values without deleting the curves by hand.
The panel is the source of truth for curves as well (frame assignments on curves are only copies), and `PCsyncCrv` reads hand edits back into the panel before a bake when they must be kept.
One Undo restores a run.

**Status:** current

### 2026-11-25 — PCbake skips a failing panel and marks it with a dot

**Decision:** A problem that belongs to one panel no longer stops `PCbake`.
That panel is skipped whole and left unchanged (no CID, point-order, surface or curve write; its existing dependents are protected), it gets a text dot on the top-level layer `PCbake Issues` naming the step and the reason, and it stays selected; the other panels bake normally.
Panel problems are: not found, no PID, locked/hidden/reference, duplicate CID, point order, and surface or curve generation (including a layer name Rhino cannot create and two dependents claiming one CID).
A panel that fails after its CID or point order was written has both restored before the run goes on.
A dot carries its panel's object id (`PCbake_Panel`); each run deletes the dots of the panels it was given before adding new ones, so a fixed panel loses its dot on the next bake.
Failures that are not about one panel (no saved document, unreadable material workbook, no Undo record, Rhino refusing a write) still stop the run and roll it back.
The run stays one Undo record, dots included.

**Why:** One panel with any problem stopped the whole bake, so nothing in the batch was baked.
The user asked that a problem panel be left with a dot explaining the problem while the other panels bake normally.
Duplicate-CID panels were already skipped and `PCcrvTemplate` and `PCsyncSrf`/`PCsyncCrv` already skip problem panels; a dot shows where each skipped panel is and why.

**Status:** current; the dot layer, text and keys superseded on 2026-12-02 by "Every PC command skips a problem panel and marks it with a check! dot"

### 2026-11-27 — One check command, run the same way locally, in CI and by Super Agent

**Chosen:** The repository follows the Super Agent development standard.
`tools/check.ps1` is the one command that checks the repository: the pinned SDK, the client data guard, the static checks, the Debug and Release solution builds with warnings as errors and locked restore, the plug-in identity check and every managed smoke in both configurations.
The pre-push hook (`tools/install-hooks.ps1` enables it), the CI workflow and `.superagent2/check.json` all run that command.
The live suites, the probes and the package, installer, registration and Yak checks stay outside it and are run by hand.
`tests/Checks/Verify-Migration.py` became the PowerShell script `tests/Checks/Test-StandaloneReferences.ps1`, so the check needs no Python.

**Why:** The owner chose full adoption of the standard, and other people also contribute, so every pull request must get the same objective checks.
The excluded tests need a running Rhino, an installed plug-in or an interactive user session, which a CI runner does not have.
Windows PowerShell is on every Windows machine, while Python would be one more tool chain to pin and verify.

**Other options:** A `make` or `pnpm` entry point, which would add a tool chain the repository does not otherwise need; keeping the Python check and pinning Python on the runner; running the package installation tests in CI against throwaway registry roots, which writes to the runner account's HKCU.

**Status:** superseded in part on 2026-12-01 by "No CI; the local pre-push check guards `master`": the one command, run by the pre-push hook and Super Agent, stands

### 2026-11-27 — CI on GitHub Actions with a self-hosted Windows runner that has Rhino 8

**Chosen:** `.github/workflows/check.yml` runs `tools/check.ps1` on pull requests, on pushes to `master` and on manual start, on a runner labelled `self-hosted`, `windows` and `rhino`, with one overall job timeout.
Pull requests from forks are skipped, so outside code never runs on the self-hosted runner.
`actions/checkout` is pinned to a commit.

**Why:** The owner chose GitHub Actions with a self-hosted Windows runner.
Every project references RhinoCommon from the Rhino 8 installation, and Rhino cannot be downloaded in a workflow, so the build needs a machine with Rhino 8 installed and the `rhino` label says so.
The standard asks for pushes to the default branch, which here is `master`, not `main`.

**Other options:** GitHub-hosted runners, which have no Rhino; Woodpecker; compiling against the RhinoCommon NuGet package instead of the installed Rhino, which would change what every project builds against and could differ from the Rhino the plug-in runs in.

**Status:** superseded on 2026-12-01 by "No CI; the local pre-push check guards `master`"

### 2026-11-27 — Pinned .NET SDK and locked NuGet restore

**Chosen:** `global.json` pins .NET SDK 8.0.101 with `rollForward` set to `disable`.
`tools/use-dotnet-sdk.ps1` uses an installed copy, or downloads the official zip and checks it against the SHA-512 pinned in `tools/dotnet-sdk.json`, which is copied from Microsoft's published release metadata.
Every project has a committed `packages.lock.json`, and the check command restores in locked mode.

**Why:** The standard pins tool chains in the repository and installs dependencies from lock files only.
8.0.101 is the SDK already installed on the owner's machines, so their builds need no download, and `disable` makes every machine build with exactly that SDK.

**Other options:** A newer 8.0 SDK, which every machine would first have to download; `rollForward` `latestPatch` or `latestFeature`, which would let each machine build with whatever newer SDK it has; Microsoft's `dotnet-install.ps1`, which is itself an unpinned download.

**Status:** current

### 2026-11-27 — Documents under docs/, contributor flow in CONTRIBUTING.md

**Chosen:** The guides moved from `Project_Guides/` to `docs/`: the architecture guide is `docs/design.md`, which also lists the enforced rules, the decision log is `docs/decisions.md` and the operations guide is `docs/operations.md`.
The workflow guide became `CONTRIBUTING.md`, and `AGENTS.md` became a short page of advice that names the check command and links to these documents.
`.gitattributes` makes every text file LF, except `.cmd` files, which stay CRLF for `cmd.exe`.

**Why:** The standard keeps decisions in `docs/decisions.md` and the enforced rules in one closed list in the design document, and asks for a short, advisory `AGENTS.md`.
One decision log is easier to keep current than two.
Other contributors look for `CONTRIBUTING.md`.
`cmd.exe` can misread labels and `goto` targets in batch files with LF line endings.

**Other options:** Keeping `Project_Guides/` and adding a second, new decision log beside the old one; keeping the hard rules in `AGENTS.md`, which the standard reserves for advice.

**Status:** current

### 2026-11-27 — Zero comments, one sentence per line and deterministic tests, checked by tools/RepoCheck

**Chosen:** `tools/RepoCheck`, a .NET tool run by the check command, fails on any comment in a file git tracks, on any document line with two sentences or a wrapped sentence, and on test scripts that sleep or wait with a time limit.
C# comments come from Roslyn and PowerShell comments from the PowerShell parser; XML, YAML, shell, git, solution, batch and JSON files have their own rules, Markdown comments are HTML comments, and a file type without a rule fails the check.
Code examples inside fenced Markdown blocks are content, not comments, and are not checked.
`tests/BannedSymbols.txt` (Microsoft's banned API analyzer) keeps the system clock, `Stopwatch`, sleeps, delays, timers and timed waits out of every C# test project.
Every existing comment was removed; reasons worth keeping went to the design document's implementation notes, the operations guide and `tests/Live/README.md`.
`tests/Live/Show-Results.py` became `Show-Results.ps1`, so no Python is left.

**Why:** The owner required these rules to be enforced by the check command.
One .NET tool needs no new tool chain on the runner, and the language parsers find comments exactly where a pattern would guess.

**Other options:** The Python checkers of Island-Exterior-Fabricators/MCP_AutoCAD, which would need a pinned Python on the runner; regular expressions for C# and PowerShell, which misread comment characters inside strings and here-strings; checking code samples inside Markdown fences as code.

**Status:** current

### 2026-11-27 — Time-dependent code takes a TimeProvider; the live suites keep their polling

**Chosen:** `WireframeWebLauncher.Open`, `OpenXmlPanelNamingConventionWorkbook` and `OpenXmlPanelNamingTemplate` take an optional `TimeProvider` (the system clock by default), so the smokes test the launcher timeout and the stale-file cleanup with `tests/Shared/ManualTimeProvider.cs` instead of real time.
The PCweb smoke's fake launcher blocks on a named pipe the test controls, so it waits for events rather than for seconds.
`tests/Run-Regression.ps1` lost its per-smoke time limit, and the content guard smoke its per-process limit; only the pipeline's overall limit ends a run that hangs.
The live suites in `tests/Live/` are excluded from the timing rule: the PCreport duration on a large model is now recorded as a note instead of checked, but the steps still poll once per Rhino idle tick with attempt limits, and the helper scripts still have `-TimeoutSeconds`.

**Why:** The standard and the owner require that no test waits for a duration, has its own time limit or asserts how long something took.
The live suites run inside Rhino through MCP_Rhino on a desktop, wait for Rhino's own background work, and cannot be run or verified by the check command or by an agent without the installed plug-in and an interactive session, so rewriting them blind would risk the release acceptance they exist for.
The plug-in's behaviour is unchanged: production code still uses the system clock.

**Other options:** Rewriting the live suite runner around Rhino events without being able to run it; leaving the live suites inside the rule and failing the check; keeping wall-clock checks in the smokes with generous limits.

**Status:** current; converting the live suites to event waits is open work

### 2026-11-30 — Auto attributes can be switched off per key, except `UD_PLANE`

**Chosen:** The command `PCauto` opens a dialog with one switch for each of `CW_2.00_UNIT_DIMENSION`, `CW_2.01_UNIT_WIDTH`, `CW_2.02_UNIT_HEIGHT`, `CW_2.07_UNIT_AREA` and `CW_6.02_UNIT_WEIGHT`.
The background refresh skips a switched-off key and leaves its stored text alone; it never deletes it.
`UD_PLANE` is listed but cannot be switched off.
The choice is stored per model in the document string `PanelCladdingEditor.AutoAttributesOff` as the list of switched-off keys, and a model without it has every key on.
The switches govern only the background refresh, not the commands that measure and write sizes themselves.

**Why:** The owner asked for a simple way, opened by one command, to stop the plug-in from overwriting values that a project fills by hand.
Every command reads the stored `UD_PLANE` before it measures a panel, so a frame left behind after a panel moves would place offsets and managed geometry wrongly without any error.
A per-model setting protects hand-filled values from a colleague whose plug-in would otherwise overwrite them, and storing the switched-off keys keeps older models and any auto key added later on by default.

**Other options:** A per-user setting in the Rhino plug-in settings, which lets two people refresh the same model differently; storing the switched-on keys, which would turn a new auto key off in every model that has the string; letting `UD_PLANE` be switched off with a warning; command-line options instead of a dialog.

**Status:** superseded in part on 2026-12-02 by "The weight is off by default"; a model without the string no longer has every key on, and the rest stands

### 2026-12-01 — No CI; the local pre-push check guards `master`

**Chosen:** `.github/workflows/check.yml` is removed, and the pre-push hook, which runs the content guard on the commits being pushed and then `tools/check.ps1`, is the check that guards `master`.
Contributors push from a clean working tree, because the hook checks the files on disk rather than the pushed commit.
Before a pull request is merged, its branch is brought up to date with `master` and pushed again, so the hook has checked the tree that the squash merge produces.
A change from a fork is checked by a maintainer who runs the check command on its branch before merging, and pull requests give the pre-push result under Validation.

**Why:** The build needs Rhino 8, so the check can run on GitHub only on a self-hosted runner, and registering a runner needs an administrator of the repository or the organization.
The team works with the maintain role and will not have administrator rights, so no runner can be registered, and the workflow's job only waited in the queue until GitHub cancelled it after 24 hours while every pull request showed a pending check.
The pre-push hook already runs everything the workflow ran, and more; what CI added was a run on a clean checkout of the exact commit, a run for every push whoever made it, and a run on the merge result, which the three practices above stand in for.

**Other options:** Keeping the workflow for a runner that may come later, which leaves a pending check on every pull request; asking an organization administrator for one runner shared by every repository; one runner per repository, which needs an administrator for each.

**Status:** current

### 2026-12-01 — PCcreate skips a panel without applicable guides and creates the rest

**Chosen:** A problem that belongs to one panel no longer stops `PCcreate`.
That panel is skipped and left unchanged, its reason is printed on the command line, and it stays selected; the other panels get their grid in the same Undo record.
Panel problems are: no applicable guide (`PANEL_CLADDING_CREATE_APPLICABLE_GUIDES_REQUIRED`), an invalid extent, a frame that cannot be built, a grid or topology that cannot be encoded, and a panel that is not a Brep.
Failures that are not about one panel (no saved document, no panel or curve selected, a selected curve not found, Rhino refusing a write) still stop the run and roll it back.
A run in which every panel is skipped succeeds, changes nothing and opens no Undo record.

**Why:** The owner found that one panel without cutting curves stopped the whole batch, so no panel got its grid.
They accept that such a panel gets no values, as long as the other panels run.
A skipped panel is still never reset to a 1x1 grid, which was the reason for the 2026-08-18 rule, and `PCbake`, `PCsyncSrf`, `PCsyncCrv` and `PCcrvTemplate` already skip problem panels the same way.

**Other options:** Skipping only panels without applicable guides and still stopping on the other panel problems; failing the run when every panel is skipped; marking skipped panels with text dots as `PCbake` does.

**Status:** current

### 2026-12-02 — The weight is off by default

**Chosen:** In a model without the document string `PanelCladdingEditor.AutoAttributesOff` the background refresh writes every auto key except `CW_6.02_UNIT_WEIGHT` (`PanelCladdingAutoAttributeSettings.DefaultOffKeys`).
This holds for existing models too: their stored weight is kept as it is and is no longer refreshed until someone switches it on in `PCauto`.
A choice saved with every key on is stored as `none`, and `PCauto` never deletes the string, because an absent string now means the default.
The string still lists the switched-off keys, so an auto key added later stays on by default.

**Why:** The owner asked for the weight to be off by default, and chose the same default for models that never saved a choice in `PCauto`.
Telling new models from existing ones would need a mark written when a document is created, which models made by export or Save As would miss.
Versions 1.4.3 and 1.4.4 ignore the unknown token `none` and read it as every key on, so a saved choice means the same in every version that has `PCauto`.

**Other options:** Turning the weight off only in new documents; a second document string listing the keys switched on; storing an empty string for every key on, which the parser cannot tell apart from no saved choice.

**Status:** superseded in part on 2026-12-14 by "Every switchable auto attribute is off by default"; the default is now all five switchable keys off, and the stored-choice rules stand

### 2026-12-02 — Project codes are three letters or digits

**Chosen:** PCpid accepts a project code of exactly three ASCII letters or digits, such as `ABC` or `AB3`, and writes it in upper case (`PanelCladdingPidPlanningService.IsProjectCode`).
Spaces, separators and non-ASCII characters are still rejected, because the code is joined into the PID with the ID separator.

**Why:** Project codes can contain digits (fictional example `AB3`), and the file-name project code already keeps letters and digits, so PCpid rejected the default it offered for those models.
The rule is three characters, not three letters; the 2026-11-04 entry on fictional codes still holds for examples and tests.

**Other options:** Allowing any length; allowing any Unicode letter or digit.

**Status:** current

### 2026-12-02 — Every PC command skips a problem panel and marks it with a check! dot

**Chosen:** `PCcreate`, `PCclear`, `PCcrvTemplate`, `PCmatchSrf`, `PCmatchCrv`, `PCsyncSrf`, `PCsyncCrv` and `PCbake` skip a panel whose problem is its own, leave it unchanged and process the other panels.
Every skipped panel gets one text dot at its bounding-box centre on `Reference::Dots - PanelCladding`, with the text `check!`; the secondary text names the command, the step and the reason, and the dot's user text keeps the panel id, PID, command, step, full reason and date (`PC_Check_*`).
A run deletes only the dots its own command left on the panels it was given, so a dot stays until the command that found the problem runs on that panel again.
Locked, hidden and worksession reference panels are skipped before planning, because Rhino refuses their writes and that refusal still rolls back a whole run.
`PCcrvTemplate` panels that already have merge runs are skipped with a dot too, and a `PCmatch` source that is also picked as a target is used as the source only.
`PCbake` moved from its own `PCbake Issues` dots to these and deletes its old dots on the panels it bakes; the old layer is left in place.
`PCpid` is unchanged: it still stops on any problem panel.

**Why:** The owner asked that no command stop or skip a whole batch because of one panel, and that every skipped panel be marked the same way, with the reason on the dot.
An audit found that `PCcrvTemplate`, `PCmatchSrf`/`PCmatchCrv` and the write stage of `PCsyncSrf`/`PCsyncCrv` still failed a whole run on one bad panel, although the 2026-11-25 entry described `PCcrvTemplate` and `PCsync` as already skipping problem panels.
Keeping a dot until its own command runs again means a passing `PCsyncSrf` does not hide a problem only `PCbake` found.
`PCpid` numbers levels, bays and elevations by clustering every panel in the panel-layer tree, so leaving one panel out could renumber the others; how it should skip panels needs its own decision.

**Other options:** Any command deleting every check dot on the panels it was given; leaving dots until the user deletes them; keeping the `PCbake Issues` layer for PCbake only; marking only problem panels and not already-configured `PCcrvTemplate` panels.

**Status:** current

### 2026-12-08 — Quick check mode for hub-verified workers, and one full check per content

**Chosen:** `tools/check.ps1` runs a quick subset when `SUPERAGENT2_HUB_VERIFIES=1` is set and `-Full` is not given: the pinned SDK, the client data guard, the static checks, RepoCheck, the Debug build and the Debug smokes of the changed smoke projects (all smokes when plug-in or shared test code changed).
`.superagent2/check.json` passes `-Full`, so the hub's gate is unchanged.
The pre-push hook always runs the client data guard, and skips the full check when the variable is set or when every pushed commit's tree hash is in `check-passed` in the git directory, which only a passing full run on a clean tree writes.
The check command also sets `core.hooksPath = .githooks` in a clone that has none and prints one line.
The skips are a time saver, not a security boundary.

**Why:** A Super Agent ticket ran the full check up to three times on the same commit, and the owner wants the same commit never fully checked twice, for workers, colleagues and other tools alike, enforced in code and not by prose.
The record is keyed by the tree hash, so rewording a commit keeps it valid and any file change invalidates it.
It lives in the git common directory so linked worktrees of one clone share it, it is never committed, and it keeps the last 20 trees so several branches can be pushed after one run each.
Quick mode drops the Release configuration and unaffected smokes, because the hub's full run on the head decides the merge.

**Other options:** Skipping the whole hook under the variable, which would drop the client data guard on a public repository; running every smoke in quick mode; storing the record in the working tree; keeping only one recorded tree.

**Status:** current

### 2026-12-14 — Panel width and height are measured from the Brep and snapped to the 1/32 inch grid

**Chosen:** `LivePanelCladdingRepository` measures a panel's width and height as the extent of the trimmed Brep's outer loops along the panel frame's X and Y axes, not from the render mesh.
The result goes through `PanelDimensionSnapping`: the value is converted to inches, the nearest 1/32 inch step is found, and when the value lies within 0.001 inch of that step the step is used; otherwise the measured value is kept.
The comparison is between the new measurement and the nearest step, never against the stored text, so a real change from `106 1/2"` to `106 17/32"` is still written.
The snapped value is used for the width, height and dimension user text, the type signature, the PCpid writes and the layout that the editor, the workbook and PCsync read.
Only a Brep without usable outer loops falls back to the mesh extent, which is snapped the same way.
Rhino's model tolerance is unchanged, and `Changes` keeps comparing the written text exactly, because snapped values already make the text stable; the tolerance comparison stays only for `UD_PLANE`.

**Why:** The live refresh rewrote a stored `106.50000"` as `106.49988"`, because render mesh vertices are single precision and lose about 0.00012" at coordinates of 2,000 to 3,000 inches, and the owner's re-entered value did not stick.
The Brep of the same panel measures `106.50000000221"`, but modelling noise such as `120.00002"` and `59.99998"` sits in the Brep as well, so a better measurement alone does not fix it.
A read-only survey of a real project with 807 panels found the largest error from a 1/32" step at about 0.00022" and the next distance up at about 0.0019", with nothing between them, so 0.001" separates noise from deliberate sizes such as `171.370370"`, `192.629630"` and `93.458333"`.
With the rule the first refresh rewrites 93 of the 807 panels, each by at most 0.001", almost all onto clean grid values.
Snapping before the type signature means `120"` and `120.00002"` fall in one group and leave no gap in the PNL sequence.
The signature of a panel in a millimetre document can change once when its converted size was a few bits off a grid value.

**Other options:** Measuring from the Brep without snapping; snapping against the previously stored value; a threshold of 1/64 inch, which would also take values such as `291.751878"` that may be modelling slips but cannot be told from intent; changing Rhino's model tolerance; snapping only in the refresh and not in the signature.

**Status:** current

### 2026-12-14 — Every switchable auto attribute is off by default

**Chosen:** In a model without the document string `PanelCladdingEditor.AutoAttributesOff`, `PanelCladdingAutoAttributeSettings.Default` switches off every key in `ToggleableKeys`: `CW_2.00_UNIT_DIMENSION`, `CW_2.01_UNIT_WIDTH`, `CW_2.02_UNIT_HEIGHT`, `CW_2.07_UNIT_AREA` and `CW_6.02_UNIT_WEIGHT`.
`UD_PLANE` stays always on, so the background refresh still keeps the panel frame current.
`DefaultOffKeys` is removed, because the default is now the whole toggleable list.
A model that stores a choice keeps it unchanged, including `none` for every key on and any partial list.
The `PCauto` dialog opens with every switch unticked in a model without a choice, and confirming without ticking anything serializes like the default, so the command writes nothing.
The refresh message now names the keys the refresh actually keeps current instead of a fixed list.
The storage key, its format and the command name are unchanged.

**Why:** The owner wants no automatic width, height, dimension, area or weight refresh until someone turns the items on in `PCauto`, so a hand-entered size is never overwritten by a background pass.
Changing only the default keeps every saved choice meaning what it meant, and the list of switched-off keys still leaves an auto key added later off by default as well.
Existing models without a stored choice also stop refreshing the four keys that were on, because an absent string cannot be told from a never-configured model.

**Other options:** Writing the all-off choice into new documents only; keeping `DefaultOffKeys` as a separate list that happens to equal the toggleable keys; leaving the refresh message unchanged.

**Status:** current; supersedes the default of "The weight is off by default", which switched off only `CW_6.02_UNIT_WEIGHT`

### 2026-12-14 — PCeditor shows and applies to panels of the same type

**Chosen:** While `PCeditor` is open, the viewport draws the edited panel in pure red over the existing dark 6-pixel halo and every other panel of the same type as a 2-pixel cyan outline without a halo, drawn first.
The same type follows the editor view: the same `UD_CLADDING_LOGIC` in Cladding view and the same `CW_1.08_FRAME_CONFIG` code in Extrusion view (since 2026-12-15 the same `UD_FRAME_CONFIG` configuration), over every panel in the project panel scope.
The cladding comparison canonicalizes the parsed cell map into each cell's material and the partition of cells into regions, so two logics that differ only in which cell of a region owns the material count as the same.
A canvas card at the top left shows the count for the current view (`12 same cladding`) and holds the **Apply to same type** switch, which is off each time the editor opens and stays on through the reload after Save Both.
With the switch on, a save confirms in one dialog and then saves the panel and runs the existing `PCmatchSrf` and `PCmatchCrv` planners and match service from the saved panel, inside one Undo record; a changed H/V count offers to save this panel only.
When the group for the save scope is empty, the save asks nothing and changes this panel only.
Skipped targets get check dots under the command names `PCeditor cladding` and `PCeditor extrusions`, and the written panels are left selected.

**Why:** The owner asked to see how widespread a configuration is and to apply a change to the panels of the same type without new save buttons.
Reusing the match planners keeps the targets' offsets and dimensions exactly as the match commands already do, and the existing nested Undo handling (a nested `BeginUndoRecord` returns 0 and is not ended) makes the whole save one Undo step without a new write path.
The dark halo stays because it separates the red line from coloured cladding and from the cyan outlines better than a dark red one.
Two check-dot command names keep a Save Both run from deleting the cladding step's dots when the extrusion step writes the same panel.
The card sits on the canvas like the total-size card, because the toolbar has no room for a switch and a count at the minimum window width.
Release notes are written when a release is prepared, as the operations guide describes, so this change updates the README, the package README and the design document now.

**Other options:** A dark red halo; caching companion edge curves; comparing the raw JSON text; one check-dot command name; placing the switch and count in the toolbar; showing an empty confirmation dialog when no other panel shares the configuration; writing a release-notes file before the release.

**Status:** current

### 2026-12-15 — Panel data is read only from `UD_` keys; deprecated keys have no effect

**Chosen:** A panel's managed data is read only from `UD_FRAME_CONFIG`, `UD_CLADDING_LOGIC` and `UD_FRAME_ASSIGNMENTS`, plus the `CW_2.03`/`CW_2.04` offsets and the identity, hand-input and auto keys.
The frame configuration is the readable text in `UD_FRAME_CONFIG` only; the `CW_1.08_FRAME_CONFIG` code is never used to work out a configuration, through the code registry, the `PanelCladdingEditor.FrameConfigCodes` document string or the naming sheet.
When `UD_FRAME_CONFIG` is missing, or its text does not parse, does not fit the H/V track counts or breaks the topology invariants, the panel reads as the full lattice of its own H/V tracks with a warning (`PANEL_FRAME_CONFIG_MISSING`, `PANEL_FRAME_CONFIG_UNREADABLE`) instead of failing, and `PANEL_FRAME_CONFIG_BACKUP_MISSING` is gone.
A panel without tracks gets no warning, because the full lattice is its only configuration.
PCeditor shows the warning as a status notice and toast on load, PCbake, PCsyncSrf, PCsyncCrv, PCmatchSrf, PCmatchCrv, the same-type apply and PCcrvTemplate print one warning line per such panel and carry on, and PCreport lists it under the new rule A14.
Reading never writes; the next topology write stores `UD_FRAME_CONFIG` from the configuration in use.
The deprecated keys are one exact-name list, `PanelCladdingKeyService.DeprecatedKeys`: `CW_9.01_CLADDING_LOGIC`, `CW_9.02_FRAME_CONFIG`, `CW_2.09_FRAME_ASSIGNMENTS`, `CW_2.10_MERGE_MASK`, `CW_2.11_HIDE_MASK`, `CW_2.12_DELETE_MASK`, `CW_2.13_CLADDING_LOGIC`, `CW_1.03_CLADDING_CELLS`, `CW_2.14_CLADDING_TYPE`, `CW_2.13_CLADDING_TYPE`, `CW_1.10_CLADDING_TYPE`, `CW_4.00_CLADDING_TYPE`, `CW_4.00_CLADDING_SIGNATURE`, `Signature`, `CW_1.5D_FRAME TYPOLOGY`, `Plane`, `Config` and `AUTO_panel`.
No command reads them as data or fallback, renames them (`PlanUserDefinedKeyMigration` is removed), deletes them during a normal write, or lets them change what it shows or writes; the editor fingerprint leaves them out, and PCsyncSrf no longer reads or deletes `CW_1.03_CLADDING_CELLS` on surfaces.
Only PCclear deletes them and only PCreport rule A11 (now "Deprecated keys") lists them, both through `IsDeprecatedKey`, which compares the full name case-insensitively and never a number or pattern, so `CW_1.10_CAD_TYPE` or `CW_2.10_FOO` are never deprecated.
Legacy content inside current keys is ignored too: JSON or readable text in `CW_1.08`, `CW_4` materials for logic written before 1.2.4, and assignment payloads in `CW_1.09_FRAME_TYPE`.
Rule A09 still reports those payloads separately, because `CW_1.09` is hand input that PCclear must not delete.
`EncodeNonDefaultTopology`, the mask decoder and the mask-only helpers are removed; `EncodeTopology` stays as the topology validator, and the mask smokes now check that masks are neither read nor deleted.

**Why:** These were the owner's decisions after a real panel with code `G` and no `UD_FRAME_CONFIG` became unreadable although its H/V offsets were on the panel.
The naming sheet is a pure output, so the panel's own `UD_` values and offsets are the only inputs, and users reuse key numbers, so only exact names are safe.
The owner accepted that panels whose data is only in deprecated keys lose it and load as the full lattice, unconfigured cladding and no assignments.
Text that does not fit the grid falls back with a warning, as the issue suggested, instead of failing, because no command depends on that failure and every writer stores a fresh configuration; a cladding logic that does not fit the grid still fails, as before.
`Plane`, `Config` and `AUTO_panel` join the list because the design document already named them as legacy keys that only PCreport reported, and one list keeps PCclear and PCreport in agreement.
Release notes are written when a release is prepared; they should say that 1.4.7 and older still read and migrate the deprecated keys.

**Other options:** Looking the code up in the registry or the naming sheet (rejected by the owner); keeping the failure for text that does not fit the grid; warning also for panels without tracks; keeping `Plane`, `Config` and `AUTO_panel` out of the list; folding rule A09 into A11.

**Status:** current; supersedes "`UD_` keys for plug-in payloads, migrated lazily" and, in part, "Frame configuration is readable text on the panel plus a code"

### 2026-12-15 — The naming sheet and the `CW_1.08` / `CW_4` outputs are behind two PCauto switches, off by default

**Chosen:** Every value the plug-in needs is in `UD_` keys, the offsets and the identity keys; the naming convention sheet, `CW_1.08_FRAME_CONFIG` and the `CW_4.<cc>_CLADDING_<c><R>` keys are outputs only.
PCauto has two independent output switches, stored per document as `on`/`off` in `PanelCladdingEditor.NamingConventionSync` and `PanelCladdingEditor.CladdingCellKeys`; absent means off, also in models that never saved a PCauto choice.
"Naming convention sync" controls `CW_1.08_FRAME_CONFIG` and the sheet; "Cladding cell keys (CW_4.xx_CLADDING)" controls the `CW_4` keys, which the cladding writers fill one way from `UD_CLADDING_LOGIC` and nothing reads.
Ticking a switch that was off shows a warning naming the values the plug-in takes over, and the switch is ticked only after OK; changing a switch writes nothing to panels by itself.
With a switch off, every panel write (editor save, PCcreate, PCmatchSrf/Crv, PCsync, PCbake identity, the same-type apply and PCclear) puts the keys it controls back exactly as they were, through one retention step (`PanelCladdingOutputSettings.Retain`) inside `LivePanelCladdingCidService.Normalize`, so no write adds, changes or deletes them.
No model reads the sheet: the PNL format comes from the `PanelCladdingEditor.PNLFormat` document string that PCtemplatePNL writes, the frame-config code registry is built from the model alone, and the sheet is opened only to write it, only with the switch on and only from the main model; its rows never change the model's codes.
Same extrusion in PCeditor compares the canonical `UD_FRAME_CONFIG` text instead of the code.
PCtemplatePNL keeps working whatever the switch.

**Why:** These were the owner's requirements in the issue.
A retention step at the one place every panel write already passes keeps the rule in one place instead of in each planner, and it is what makes "left exactly as they are" hold for writers that delete keys as well as those that add them.
Comparing the configuration text groups the same panels the code would, because codes map one to one to configurations, and gives the same answer whether or not codes are written.
Codes are assigned only while the switch is on, so a model that turns it on later assigns them then, from its own registry, and they never move afterwards.
Release notes are written when a release is prepared; they should say that colleagues on 1.4.7 or older still write these keys and sync the sheet on save.

**Other options:** One token inside `PanelCladdingEditor.AutoAttributesOff` (its "absent means default" and `none` semantics are tied to the auto keys and older versions parse it); filtering in each planner; assigning codes while the switch is off; keeping the sheet's PNL format as the source; deriving the `CW_4` keys from the logic in every normalized write, including PCbake (the issue keeps today's writers); dropping the `CW_1.08` blank placeholder that PCpid writes for a missing setup key (kept, because PCpid only adds a blank slot where the key is absent and never changes a value).

**Status:** current; supersedes in part "The naming sheet is written on save and never blocks it" and "Frame configuration is readable text on the panel plus a code"

### 2026-12-15 — Plug-in curves are written to `Reference::Curves - STEP`; `Curves - PNL` is left alone

**Chosen:** PCbake writes managed curves to `Reference::Curves - STEP::Curves - <type>…`, the panel's path below `Surfaces - PNL` with `Surfaces - ` → `Curves - `, and creates `Reference` and `Curves - STEP` when missing.
The managed curve root is everything at or below `Reference::Curves - STEP` in any project, minus excluded layers, and ownership stays PID + CID + kind, as for surfaces.
`<root>::Curves - PNL` is no longer managed: no command creates, replaces, moves or deletes anything there, and plug-in curves that 1.4.7 and older left there are neither stale, duplicate nor owned.
Every curve lookup already used one predicate, `IsManagedExtrusionLayerPath`, so PCbake (scope `Curves` and `All`), PCsyncSrf and PCsyncCrv curve discovery, the PCpid CID conflict scope and PCreport all switched together; PCmatchCrv, PCcrvTemplate, PCclear, the same-type apply and PCcreate guide curves do not look curves up by layer and are unchanged.
PCreport rules L06 and D05 now check the `Curves - STEP` layers, and a new Info rule L08 lists, per layer, plug-in-style curves (any PID, CID or `CRV` value) still in `<root>::Curves - PNL` for clean-up by hand.
A panel directly on `Surfaces - PNL` still gets no curves (`PANEL_CLADDING_PANEL_TYPE_LAYER_REQUIRED`).

**Why:** These were the owner's requirements in the issue: generated curves must not overwrite the curves in `Curves - PNL`, and the existing ones stay as they are.
A root shared by every project mirrors the surfaces and keeps two wireframes with the same type path apart through PID and CID.
Keeping the type-layer rule means untyped curves never collect on the `Curves - STEP` root, and PCreport rule L03 already tells the user to fix such panels.
One issue per layer keeps the report readable in old models with thousands of such curves, while still naming every layer to clean up.
Release notes are written when a release is prepared; they should say that old curves in `Curves - PNL` are no longer updated and that colleagues on 1.4.7 or older still bake into `Curves - PNL`.

**Other options:** Keeping the project root in the curve path (`Reference::Curves - STEP::<root>::…`); moving or deleting the old curves on the next PCbake (rejected by the owner); routing a panel directly on `Surfaces - PNL` to the `Curves - STEP` root; one PCreport issue per old curve.

**Status:** current; supersedes in part "Project layer standard"

### 2026-12-15 — PCclear asks what to clear: the `UD_` values by default, the H&V offsets on request

**Chosen:** After the panel selection PCclear opens a dialog in the PCauto style with two options, and every run starts with the defaults, which are not stored.
"Clear all other values (UD)", ticked by default, deletes `UD_CLADDING_LOGIC`, `UD_FRAME_CONFIG` and `UD_FRAME_ASSIGNMENTS` (`PanelCladdingKeyService.UserDefinedValueKeys`) and every deprecated key, through `IsClearableUserDefinedKey`, which compares exact names only.
"Clear H&V", unticked by default, deletes the `CW_2.03` / `CW_2.04` offsets (`IsOffsetKey`), and ticking it ticks and locks the UD option with a note, because the UD values no longer fit the grid without the offsets.
Cancel, or Clear with nothing ticked, writes nothing; a scripted `-_PCclear` takes `UD=Yes|No` and `HV=Yes|No` as command-line options during the selection instead of the dialog.
PCclear no longer deletes `CW_4.<cc>_CLADDING_<c><R>` or `CW_1.08_FRAME_CONFIG`.
While a PCauto output switch is on, the same write refreshes its keys from the cleared state: blank `CW_4` keys for every cell of the remaining grid (other cell keys deleted), and the `CW_1.08` code of the remaining grid's full lattice through `LivePanelFrameConfigCodes.WriteCode`; while it is off, the retention step keeps them exactly as they were.
`IsClearableCladdingAssignmentKey` and its cell-key regex are removed from PCclear.
No `UD_` key describes only the offsets: `UD_OFFSET_CUSTOM` is not a plug-in key, so it stays like any user key.
`UD_FRAME_CONFIG` is deleted rather than reset, so a cleared panel that keeps its offsets loads as the full lattice of its tracks with the "`UD_FRAME_CONFIG` missing" notice (PCreport A14) until its next extrusion save.

**Why:** These were the owner's requirements in the issue, including deleting all three `UD_` values and making PCclear the only command that removes deprecated keys.
Exact-name sets per option keep users' keys that only share a number with a deprecated key, and keep the option groups easy to read in code and documents.
Refreshing the outputs in the planner and coding `CW_1.08` with the shared registry writer makes PCclear behave like every other writer while a switch is on, and the existing retention step already guarantees that nothing changes while it is off.
Command-line options follow Rhino's convention for dash-prefixed commands at little cost, because the selection getter already exists.
Release notes are written when a release is prepared; they should describe the dialog, its defaults and that `CW_4` and `CW_1.08` are no longer deleted by PCclear.

**Other options:** Resetting `UD_FRAME_CONFIG` to the plain full lattice instead of deleting it (no notice afterwards, but not what the owner asked for); storing the last choice per document; a separate option for deprecated keys; skipping the command-line options.

**Status:** current
