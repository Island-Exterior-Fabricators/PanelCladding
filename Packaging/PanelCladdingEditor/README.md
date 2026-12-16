# PanelCladdingEditor package

This plug-in is independent of MCP_Rhino.
Its product identity is `PanelCladdingEditor`; build it with `Build-PanelCladdingEditorPackage.ps1`, then install or validate it with `Install-PanelCladdingEditor.ps1`.

The Rhino command surface uses the `PC` prefix: `_PCeditor`, `_PCcreate`, `_PCclear`, `_PCcrvTemplate`, `_PCmatchSrf`, `_PCmatchCrv`, `_PCbake`, `_PCsyncSrf`, `_PCsyncCrv`, `_PCpid`, `_PCreport`, `_PCtemplatePNL`, `_PCweb` and `_PCauto`.
Since 1.3.0 every name is `PC`, the first word in lowercase and later words capitalized (`PNL` stays an acronym).
Rhino matches command names case-insensitively, so the former spellings (`PCEditor`, `PCSyncCrv`, ...), aliases and toolbar macros still run.

`PCbake` (1.3.0) replaces `PCupdate`, `PCspawnSrf` and `PCspawnCrv`; aliases and macros that call them must use `PCbake`.
It treats the selected panels' saved attributes as authoritative and bakes them into managed geometry.
Its `Scope` option is `Surfaces` (the default on every run), `Curves` or `All`; objects of a kind outside the scope are left as they are.
Cladding surfaces and extrusion curves are reconciled alike from the panel's current values: matching objects are overwritten in place (geometry, layer, colour and user text), missing ones are created, and stale or duplicate ones are deleted.
Edits made directly on baked curves or surfaces are replaced, so run `PCsyncSrf` or `PCsyncCrv` first to keep them; one Undo restores the whole run.
A panel with its own problem (no PID, locked or hidden, duplicate CID, a layout that cannot be generated, a layer name Rhino cannot create) does not stop the run: it is skipped, left unchanged and marked, while the other panels bake.
A panel with its own problem does not stop a command: `PCcreate`, `PCclear`, `PCcrvTemplate`, `PCmatchSrf`, `PCmatchCrv`, `PCbake`, `PCsyncSrf` and `PCsyncCrv` skip it, leave it unchanged and process the other panels.
Since 1.4.6 every skipped panel gets a `check!` text dot at its centre on layer `Reference::Dots - PanelCladding`; the dot's secondary text names the command, the problem and why the panel was skipped, and its attributes keep the panel id, PID, command, step, full reason and date.
Skipped panels are also listed on the command line and left selected.
The next run of the same command on that panel removes its dot; dots of other commands stay until their own command runs again.
Locked, hidden and worksession reference panels are skipped this way too.
`PCpid` still stops on any problem panel, because it numbers every panel together.
`PCsyncSrf` and `PCsyncCrv` go the other way, reading edited geometry back into the panel.
`PCcrvTemplate` assigns a full-run horizontal or vertical merge mask only to selected panel Breps that do not already have a merge code.
Configured panels in a mixed selection are skipped, marked with a `check!` dot and reported while the remaining eligible panels are updated.
Selecting only configured panels succeeds without changes.
A one-row/one-column case with no applicable run remains mask-free.
Surface commands operate only on cladding Breps; curve commands operate only on extrusion curves.

Since 1.4.7, while `PCeditor` is open, the Rhino viewport outlines the edited panel in red and every other panel of the same type in a thinner cyan.
The same type follows the editor's view: in Cladding view it is the panels whose `UD_CLADDING_LOGIC` has the same cells, materials and ownership (compared as parsed cells, so key order, spacing and case do not matter); in Extrusion view it is the panels with the same `UD_FRAME_CONFIG` configuration (the `CW_1.08_FRAME_CONFIG` code until 1.4.7; since 1.5.0 the group is the same whether or not codes are written).
Every panel in the project's `Surfaces - PNL` tree counts, except `Not in Scope` and `By Others` layers; a panel without cladding logic or without a readable configuration has no same-type panels in that view.
The groups come from the values stored on the edited panel when the editor opened or last saved, not from unsaved edits, and the count shows on the canvas (for example `12 same cladding`).
Hidden panels and panels not active in a viewport are not outlined; closing the editor removes every outline.

The **Apply to same type** switch on the canvas (1.4.7) is off every time the editor opens.
With it off, the three save buttons behave as before.
With it on, each save first asks for confirmation and lists what else will change: Save Cladding applies the cladding to the same-cladding panels, Save Extrusions applies the frame configuration to the same-extrusion panels, and Save Both does both; Cancel saves nothing.
The other panels keep their own dimensions and offsets: they receive `UD_CLADDING_LOGIC` (and the `CW_4` cell keys when that switch is on) as `PCmatchSrf` writes them, or `UD_FRAME_CONFIG` (and its `CW_1.08_FRAME_CONFIG` code when naming convention sync is on) and `UD_FRAME_ASSIGNMENTS` as `PCmatchCrv` writes them.
When the edit changed the H/V counts, the other panels' grids no longer fit, so the dialog offers to save this panel only or to cancel.
The edited panel and all other panels are written in one Undo step.
A panel that cannot be written (locked, hidden, a worksession reference, unreadable data or a grid that does not fit) is skipped, left unchanged and marked with a `check!` dot of command `PCeditor cladding` or `PCeditor extrusions`, and the command line lists it.
Nothing is baked: the written panels are left selected for `PCbake`.

`PCreport` (1.3.0) checks the active saved model's layer structure and attributes and opens a report window; it changes nothing in the model.
Issues are Error (a command fails or produces wrong output), Warning (non-compliant, tolerated or corrected on the next write) or Info.
It checks:

- Layers: project root, retired trees, panels on `Surfaces - PNL` without a type layer, names close to the standard, STEP family against material, `Curves - STEP` type layers without a panel type layer, `Not in Scope` / `By Others` layers (listed, not checked), and plug-in curves still in `Curves - PNL` (Info, one row per layer).
- Panels: keys repeated in another case, duplicate CIDs, unreadable cladding/frame data, PID format, CID and name against PID and role, unit type and role, old payloads in `CW_1.09_FRAME_TYPE`, missing setup keys (Info), deprecated keys to remove with `PCclear` (Info), role case, `UD_PLANE`, and a missing or unreadable `UD_FRAME_CONFIG` (Warning, the panel is read as the full H/V lattice).
- Cladding surfaces and curves: missing or untracked owner panel, duplicate CIDs, `Cladding` against the layer, curves off their panel's curve layer, and panels with materials but no surfaces.

Since 1.4.0, objects the plug-in does not manage, such as the wireframe `Surfaces - GLS` copies, are not checked, even when they carry a PID.

Select issue rows to select and zoom to their objects in Rhino; Rescan reads the model again and Export writes `<model> - PC Report.xlsx` (Summary and Issues sheets).

`PCweb` opens the active saved model in Wireframe Web, the team's read-only web viewer, when it is installed (per user, from https://github.com/Island-Exterior-Fabricators/wireframe-web/releases).
The model must be named `<CODE> - ....3dm`.
Wireframe Web reads the saved file, so unsaved changes are first saved (Yes), left out (No: the last save opens) or the command stops (Cancel); `-PCweb` offers `Save` and `LastSave` on the command line.
PCweb runs Wireframe Web's launch command (`HKEY_CURRENT_USER\Software\IEF\Wireframe Web` `Launcher`, else `%LOCALAPPDATA%\Programs\Wireframe Web\wireframe-web.cmd`) and returns at once; the page address, or Wireframe Web's message, follows on the command line.
The first start can take a minute.
Wireframe Web keeps running after Rhino closes.

Since 1.1.0, panel attributes follow the project naming convention workbook `<PROJECT> - Naming Convention.xlsx` (PNL sheet):

| Attribute | Value |
| --- | --- |
| `CW_1.06_UNIT_TYPE` | `C` Curved, `F` Flat, `L` Two Face, `Z` Three Face |
| `CW_1.08_FRAME_CONFIG` | code in the project's Frame-Config format (`AA`, `AB`, … by default; no `I`/`O`); written only with naming convention sync on (below) |
| `CW_1.09_FRAME_TYPE` | hand-filled frame type (e.g. `oCornerL`); recorded in the PNL sheet's Frame-Type table, otherwise not read or written (1.2.5) |
| `CW_5.00_DEFINITION_A` | role: `parent`, `child`, `child 1`, `child 2` (lowercase since 1.2.5; any case is read) |
| `UD_CLADDING_LOGIC` | cell cladding JSON, e.g. `{"0A":"AL-01","0B":"0A","1A":""}` (ownership only before 1.2.4) |
| `UD_FRAME_CONFIG` | readable configuration, e.g. `2H 1V \| delete A1 0B \| merge B0–1 \| hide 0A` |
| `UD_FRAME_ASSIGNMENTS` | frame/extrusion assignment JSON |
| `UD_PLANE` | panel frame, an auto value: `{origin};{X axis};{Y axis}` (see below; `Plane` before 1.2.5 is not read) |

Since 1.2.5 the plug-in never overwrites or deletes the hand-assigned fields: `CW_1.09_FRAME_TYPE`, `CW_1.10_*`, `CW_1.12_INSTALL_SEQUENCE`, `CW_2.06_PENETRATION_DIMENSION`, `CW_7.00_*`.
PCpid adds a blank placeholder only for a setup key that does not exist yet.

Since 1.5.0 the plug-in reads a panel's managed data only from `UD_FRAME_CONFIG`, `UD_CLADDING_LOGIC` and `UD_FRAME_ASSIGNMENTS`, plus the `CW_2.03`/`CW_2.04` offsets and the identity, hand-input and auto keys.
Deprecated keys have no effect: no command reads them, renames them or deletes them, except that `PCclear` removes them and `PCreport` lists the panels that still carry them.
They are matched by their exact full name, case ignored, never by key number, so a user key such as `CW_1.10_CAD_TYPE` or `CW_2.10_FOO` is never treated as deprecated.
The deprecated keys are `CW_9.01_CLADDING_LOGIC`, `CW_9.02_FRAME_CONFIG`, `CW_2.09_FRAME_ASSIGNMENTS`, `CW_2.10_MERGE_MASK`, `CW_2.11_HIDE_MASK`, `CW_2.12_DELETE_MASK`, `CW_2.13_CLADDING_LOGIC`, `CW_1.03_CLADDING_CELLS`, `CW_2.14_CLADDING_TYPE`, `CW_2.13_CLADDING_TYPE`, `CW_1.10_CLADDING_TYPE`, `CW_4.00_CLADDING_TYPE`, `CW_4.00_CLADDING_SIGNATURE`, `Signature`, `CW_1.5D_FRAME TYPOLOGY`, `Plane`, `Config` and `AUTO_panel`.
A panel whose data is only in deprecated keys (for example `CW_9.01`/`CW_9.02` from 1.1.0–1.2.1 or the binary masks) loads as the full lattice with unconfigured cladding and no assignments.

Since 1.5.0 `PCclear` opens a dialog after the panel selection, with two options; every run starts with the defaults, and the choice is not stored.
**Clear all other values (UD)**, ticked by default, deletes `UD_CLADDING_LOGIC`, `UD_FRAME_CONFIG`, `UD_FRAME_ASSIGNMENTS` and every deprecated key listed above, by exact name.
**Clear H&V**, unticked by default, deletes the `CW_2.03_OFFSET_H<i>` and `CW_2.04_OFFSET_V<i>` offsets; ticking it also ticks and locks the UD option, because the UD values no longer fit the grid once the offsets are gone.
Cancel, or Clear with nothing ticked, changes nothing.
Identity, lot, wall type, auto attributes, hand-input fields and every other key stay, including user keys that only share a number with a deprecated key.
`PCclear` no longer deletes the output-only `CW_4.<cc>_CLADDING_<c><R>` keys or `CW_1.08_FRAME_CONFIG`: with the matching `PCauto` output switch off they are left as they are, and with it on they are rewritten from the cleared state in the same write (blank `CW_4` keys for every cell of the remaining grid, and the `CW_1.08` code of its full lattice).
A panel that keeps its offsets opens in `PCeditor` as the full lattice of its tracks with unconfigured cladding, with the notice about the missing `UD_FRAME_CONFIG`; a panel whose offsets were cleared is a single unconfigured cell.
For scripts, `-_PCclear` takes the command-line options `UD=Yes|No` and `HV=Yes|No` during the selection instead of the dialog.

`UD_FRAME_CONFIG` is authoritative and lets the plug-in read a panel even when the workbook is unavailable.
The `CW_1.08_FRAME_CONFIG` code is never used to work out a configuration.
A panel without `UD_FRAME_CONFIG`, or whose text cannot be read or does not fit its H/V offsets, is read as the full lattice of its own H/V tracks (nothing deleted, merged or hidden), and nothing is written by reading it.
`PCeditor` shows a notice when it opens such a panel, `PCbake`, `PCsyncSrf`, `PCsyncCrv`, `PCmatchSrf`, `PCmatchCrv` and `PCcrvTemplate` print a warning line for it and carry on, and `PCreport` lists it; the next extrusion save writes `UD_FRAME_CONFIG` from the configuration in use.
`2H 1V` is the number of horizontal and vertical intermediates; horizontal segments are track letter + bay number and vertical segments track number + bay letter, as in the `INT-` curve codes.
Codes are assigned per document, from the model alone, when a configuration is first written with naming convention sync on, and are never reassigned or reused; configurations with the same intermediate counts share the first letter.
The code table lives in the document string `PanelCladdingEditor.FrameConfigCodes`.
Only `L` and `Z` panels take a CID role suffix (`_P`, `_C`, `_C1`, `_C2`) from Definition A; `C` and `F` panels are `parent` without a suffix.
PCpid reserves Definition A, moving existing definitions down (adding `E`, `F`, … as needed).
The former JSON frame configuration is no longer read (see above), and `flat`/`corner_parent`/`corner_child` values must be migrated.

Since 1.2.3 the plug-in keeps these values current on every panel of `<PROJECT>-IEF-Wireframe::Surfaces - PNL` and its sublayers (it replaces the AutoATT script; the `AUTO_panel=1` mark is no longer needed, is not read and is removed only by `PCclear` with Clear all other values).
Every value except `UD_PLANE` is off by default since 1.4.7 (1.4.5 and 1.4.6 switched off only the weight), and `PCauto` switches single values on or off (below):

| Attribute | Value (90 × 305 in panel, `CW_6.01_PSF` = 85) |
| --- | --- |
| `CW_2.00_UNIT_DIMENSION` | `90.00000x305.00000` |
| `CW_2.01_UNIT_WIDTH` | `90.00000` (model units) |
| `CW_2.02_UNIT_HEIGHT` | `305.00000` (model units) |
| `CW_2.07_UNIT_AREA` | `190.625 sqf` (surface area in square feet) |
| `CW_6.02_UNIT_WEIGHT` | `16203.125` (`CW_6.01` × area; blank without a numeric `CW_6.01`; off by default like the other four, switched on with `PCauto`) |
| `UD_PLANE` | `{x, y, z};{1,0,0};{0,0,1}` (since 1.2.5) |

`UD_PLANE` is the panel frame every command uses: Z points out of the facade (the front face normal), Y is up and X is right seen from outside; the origin is the panel's lower-left corner.
Curved panels use their best-fit plane.
A stored value that describes the same frame (origin within the document tolerance, same axes) is kept as written.

Width and height are the same measurement `PCeditor` and `PCsyncSrf` use.
Since 1.4.7 they are measured from the trimmed Brep boundary along the panel's own width and height directions, and a value within 0.001 in of a 1/32 in step is set to that step, so modelling noise such as `106.49988` or `120.00002` is stored as `106.50000` or `120.00000`.
Values farther than 0.001 in from the grid, such as `171.37037`, are kept as measured.
Values refresh after a panel is added, copied, edited or moved onto the branch, after `CW_6.01` changes, and for all panels when a model opens (which marks the model modified if any value changed).
The refresh runs when no command is active and is not a separate Undo step; Undo restores the previous values.

`PCauto` opens a dialog with one switch per value, for the active model.
A value switched off is no longer refreshed and keeps whatever text it has, so it can be filled by hand.
`UD_PLANE` is shown but always on, because every command reads the stored frame and a stale frame would place managed geometry wrongly.
The choice is saved in the model, in the document string `PanelCladdingEditor.AutoAttributesOff` (the switched-off keys, separated by `; `, or `none` when every value is on), so everyone who opens the model works with the same switches.
A model without that string has never had a choice saved, and there every value except `UD_PLANE` is off and keeps whatever text it has until someone switches it on.
After Save the plug-in refreshes the values that are on, on every panel, when the command ends.
The switches apply only to this background refresh: `PCcreate`, `PCpid`, `PCsyncSrf`, `PCsyncCrv` and the `PCeditor` save still write the width, height and dimension they measure.
`PCreport` checks the grid offsets against the stored width and height, so a hand-filled size that differs from the panel can show up there as unreadable data.
Plug-in versions before `PCauto` ignore the string and refresh every value.
Versions 1.4.3 and 1.4.4 read a saved choice as 1.4.5 does, `none` included, but still refresh the weight in a model without the string; versions 1.4.5 and 1.4.6 refresh every value except the weight there.

Since 1.5.0 `PCauto` also has two output switches, both off by default, also in models that never saved a choice:
- **Naming convention sync** writes `CW_1.08_FRAME_CONFIG` on every panel the plug-in writes and the naming convention sheet when the main model is saved.
- **Cladding cell keys (CW_4.xx_CLADDING)** writes the `CW_4.<cc>_CLADDING_<c><R>` keys from `UD_CLADDING_LOGIC` whenever a panel's cladding is written (PCeditor Save Cladding, `PCmatchSrf`, `PCsyncSrf`); they are never read back.

Ticking either switch shows a warning naming the values the plug-in takes over, and the switch is on only after OK; Cancel leaves it off.
With a switch off the plug-in leaves those keys exactly as they are on every panel, neither updating nor deleting them, and with naming convention sync off it never opens the sheet.
Changing a switch writes nothing by itself: panels get the keys on their next write (`PCbake` writes `CW_1.08`), and the sheet on the next save of the main model.
The switches are saved in the document strings `PanelCladdingEditor.NamingConventionSync` and `PanelCladdingEditor.CladdingCellKeys` (`on` or `off`); versions 1.4.7 and older ignore them, still write both kinds of key and sync the sheet on save.

With naming convention sync on, every save of the project's main model, `<PROJECT> - Wireframe.3dm` (the whole file name, any case), updates the code tables in the PNL sheet.
Since 1.2.1 other models of the project, such as `XYZ - Wireframe_STN.3dm` or a copy like `ABC - Wireframe - v2.3dm`, never write the sheet and print once per session that only the main model updates it.
Since 1.5.0 no model reads the sheet for its format, reserved codes or anything else: the format comes from the model's copy (below), Frame-Config codes come from the model, and a sheet row that disagrees with the model is reported and left as it is.
Each table is found by its title in row 12 (`Unit-Type`, `Wall-Type`, `Frame-Config`, `Frame-Type`, matched ignoring case, spaces and hyphens): the code is in the title's column, the description in the next one, and the rows start at row 13.
Missing titles are added in E, H and J; Frame-Type under its row-7 header (else L), and only once there is a frame type to record.
Wall-Type codes are single letters (`A`, `B`, …, no `I`/`O`) for the `CW_1.07_WALL_TYPE` values.
Since 1.2.5 the Frame-Type table lists the `CW_1.09_FRAME_TYPE` values with codes in the project's Frame-Type format, the same way; a row whose value is `NA` stands for panels with a blank frame type.
Only these columns are written; header rows and any other tables in the sheet are left as they are, and nothing is written when the tables are already current.
Since 1.1.1 the PNL header order is Unit-Type | Wall-Type | Frame-Config | Frame-Type | Cladding | Definition | Seq (1.1.0 wrote E/F, I/J and W/X from row 12).
Since 1.1.3 the save also writes the project code into the example-row cells under the row-7 `Job Code` header, one letter per cell (or whole in a single cell); a code that does not fit is reported once and the cells are left as they are.
Codes no panel uses are kept, struck through and greyed.
The workbook is found next to the model, or at the document string `PanelCladdingEditor.NamingConventionPath`.
If it is open or locked the model still saves, a warning is printed, and the next save retries.
The plug-in does not generate `CW_1.00_PNL`.

Since 1.2.0 each project records its PNL code format with `PCtemplatePNL`.
The command asks for the Wall-Type, Frame-Config, Frame-Type and Cladding formats one at a time; each answer is required and is one of `AA` (two letters), `A` (one letter), `A1` (letter + digit), `01` (two digits) or `001` (three digits).
Letters `I` and `O` are never used.
Definition is always `01` and, like every two-digit segment, continues `01`..`99`, `A1`..`Z9`, `AA`..`ZZ`.
A format that codes already written in the sheet do not fit is refused, because codes never move.
The command then lays out the PNL sheet: the row-7 segments (Wall-Type as wide as its code, the others at least two columns; a segment that is too narrow gains columns at its end and everything to its right moves), the example row 8 (one character per cell, merged across the segment for a one-character code), the row-12 titles and 24 placeholder codes under each table (none for grouped `AA`/`A1` frame configurations).
The format is stored in the workbook's custom property `PanelCladdingEditor.PNLFormat`, so every model of the project shares it; each model also keeps a copy in the document string of the same name, and since 1.5.0 uses only that copy, so run `PCtemplatePNL` in each model that should follow a recorded format.
Close the workbook in Excel first.
For XYZ the answers are `A`, `A`, `01`, `001`; ABC, which has no recorded format, keeps `A`, `AA`, `01`, `01`, `01`.

Since 1.2.0 the save-time sync follows the recorded format and changes the sheet in place: a code keeps its row, a placeholder (code without value) is filled when a new value takes that code, a written value is never replaced (a different model value is reported), only the struck state of used/unused rows changes, and new codes go below the table.
Placeholder rows, other rows, merges and number cells are kept.
With naming convention sync on, `CW_1.08` follows the format on every panel write; without a recorded format a code of another shape (such as XYZ's one-letter `A`) is left as it is.

Since 1.0.99, identifiers use `-` between the tokens of one ID and `_` between a panel CID and its role or component: `PID-ABC-N2-05-05`, panel `CID-ABC-N2-05-05_C`, cladding surface `CID-ABC-N2-05-05_C_0A`, and extrusion curve `CID-ABC-N2-05-05_C_FRM-0`.
Curve codes (`CRV`) also use `-`: `FRM-0`…`FRM-3`, `INT-A0`, `INT-0A`, merged `INT-A0–1`, and `UD_FRAME_ASSIGNMENTS` keys perimeter frames as `FRM-n`.
Object names follow the CID (`N2-05-05_C`).
The former `PID_ABC_N2_05_05` / `CID_ABC_N2_05_05-C` / `FRM_0` forms are no longer produced or matched; migrate existing documents before using 1.0.99.

Since 1.1.3 the project code comes from the Rhino file name: the text before the first ` - `, up to its first non-alphanumeric character, so `ABC - Wireframe.3dm` is `ABC`.
It names the only project root layer, `ABC-IEF-Wireframe`; panels and curves under another `*-IEF-Wireframe` root are outside the project.
The same code is the naming-convention workbook's name and Job Code, and PCpid offers it as the default project code.
Unsaved documents accept any `*-IEF-Wireframe` root.

Since 1.0.98, the plug-in follows the project layer standard.
`<PROJECT>` is the project code of the top-level `<PROJECT>-IEF-Wireframe` layer, for example `ABC`:

| Objects | Layer |
| --- | --- |
| Source panels | `<PROJECT>-IEF-Wireframe::Surfaces - PNL::Surfaces - <type>` |
| Extrusion curves | `Reference::Curves - STEP::Curves - <type>` |
| Cladding surfaces | `Reference::Surfaces - STEP::Surfaces - <prefix>::<material>` |

A panel on `Surfaces - WT_01` gets its curves on `Reference::Curves - STEP::Curves - WT_01`; nested type layers keep their path, so `Surfaces - PNL::Tower A::Surfaces - WT_09` maps to `Curves - STEP::Tower A::Curves - WT_09`.
Curves of panels from different wireframes can share a layer, because ownership is by PID and CID.
The cladding family layer is the material code's leading letters, so `GLS-001` goes to `Surfaces - GLS::GLS-001` and `MPL-002` to `Surfaces - MPL::MPL-002`.
Missing layers are created by `PCbake`.
Only the two `Reference` output trees are treated as managed dependencies; copies elsewhere (for example the wireframe `Surfaces - GLS` glass) are not discovered, updated or deleted by bake or sync.
The former `01_CW Panels`, `02_CW Extrusions`, `04_STEP Surfaces` and `03_Material Surfaces (STEP)` trees are no longer recognized; re-layer older documents first.

Since 1.3.0, layers whose name contains `Not in Scope` or `By Others` (any case; spaces, `-` and `_` ignored), at any depth under `Surfaces - PNL` or `Curves - STEP`, are not tracked: PCpid does not number their panels, the naming sync skips them, `PCbake` does not create curves for them or treat curves there as managed, and `PCreport` leaves them out.

Up to 1.4.7, `PCbake` wrote curves to `<PROJECT>-IEF-Wireframe::Curves - PNL::Curves - <type>`.
The plug-in no longer creates, replaces, moves or deletes anything under `Curves - PNL`: curves already there stay exactly as they are and are no longer updated, the next `PCbake` with `Scope=Curves` or `All` creates the managed curves in `Reference::Curves - STEP`, and `PCsyncSrf` and `PCsyncCrv` read curves only from there.
`PCreport` lists plug-in curves left in `Curves - PNL` (rule L08) so they can be deleted by hand.
Since 1.4.0 the auto attributes (sizes, area, weight, `UD_PLANE`) are kept current on those panels again.

Since 1.0.96, `PCmatchCrv` copies extrusion assignments together with the frame configuration (deleted, merged and hidden segments).
Select target panel Breps, then the source; horizontal/vertical grid counts must match.
Profiles, quantities, formulas, parent links and length modifiers are replaced by the source assignments, while target dimensions, offsets and cladding remain intact.
Configuration is stored in `UD_FRAME_CONFIG` (with its `CW_1.08_FRAME_CONFIG` code when naming convention sync is on), and profile assignments in `UD_FRAME_ASSIGNMENTS`.
An unassigned source clears target assignments.
Run `PCbake` with `Scope=Curves` to rebuild the panels' curves in `Reference::Curves - STEP` from the matched settings.

Since 1.0.95, Extrusion Setup includes Clear all beside Cancel.
After a Yes/No confirmation it clears configured and unconfigured profiles, editor values and the schedule PDF path.
Confirm saves the cleared catalogue; Cancel discards it.
The project workbook remains selected so a new schedule can be extracted.

Since 1.0.94, Material Setup includes a trash button beside the project material catalogue.
Select a material to remove it from the working catalogue, then choose Confirm to save or Cancel to discard the change.
Existing panel assignments are preserved.

Since 1.0.93, PCpid measures the outer boundary on Rhino's verified face plane.
It no longer treats bounding-box thickness as nonplanarity; actual nonplanar surfaces are still rejected at the document tolerance.

`PCpid` (1.0.89) is the first setup step, before PCcreate.
In a saved document it prompts for a three-character project code of letters or digits, the panels to update, a north-facade panel, and a first-floor panel.
It writes `CW_1.03_ELEVATION`, `CW_1.04_LEVEL`, `CW_1.01_PID` and `CW_1.02_CID`, for example `PID-ABC-W3-05-11` and `CID-ABC-W3-05-11`.
CID keeps the existing unit-type role suffix policy, and the panel name follows the existing shortened-CID convention.
Bay is the last PID/CID segment; PCpid does not introduce another user-text key.

Since 1.0.90, numbering considers every surface/Brep on `<PROJECT>-IEF-Wireframe::Surfaces - PNL` (before 1.0.98, `01_CW Panels::Surfaces-PNL`) and every nested sublayer, including hidden, locked and reference panels as read-only context.
Only selected editable panels in this subtree receive PID/CID/elevation/level/name changes.
North and first-floor references may be unselected panels in the subtree.
Unrelated layers and similarly named sibling layers are excluded from numbering.

Since 1.0.91, PCpid also ensures all 30 panel setup keys requested for CW_1.00–1.11, CW_2.00–2.02, the four CW_2.05 anchor fields, CW_2.06 penetration, the four CW_5.00 definitions, CW_6.00 wind loads, CW_6.01 PSF, CW_6.02 weight and CW_7.00 blinds exist on selected panels.
Existing non-generated values are retained; unassigned fields use a stored space so Rhino retains the key.
Width and height come from each panel's tight bounds in its own facade plane, in model units with five decimal places.
Unit dimension is `widthxheight`.
These three dimensions are refreshed alongside the IDs on every run.
Conflicting case variants fail before any writes.

Since 1.0.92, both PCpid and PCbake also standardize selected source surfaces using the MCP standard four-point skill's convention: lower-left anchor viewed from the oriented front, clockwise corners in a gravity-aligned local frame, four-point rebuild, front/back flip, then SwapUV.
The original front direction, footprint, object ID and metadata are retained.
Already-standardized surfaces are not replaced again.
Geometry changes share the owning command's Undo record.
PCbake generates dependencies after this preparation and continues to exclude duplicate-CID sources.
PCpid's unselected context surfaces are never reordered.

Point ordering supports planar, straight, convex four-corner surfaces without holes.
Unsupported or ambiguous surfaces are reported as skipped for point order; their geometry is retained and the command's other supported operations continue.
Horizontal faces have no gravity-defined lower-left and are also reported as skipped by the ordering step (PCpid still requires vertical facade geometry overall).

The panels must be vertical planar single-face surfaces/Breps with outward normals.
The north reference defines project north, including for rotated buildings; world Z defines up.
Same-facing panels on different planes receive separate elevation numbers, ordered left-to-right then bottom-to-top when viewed from outside.
Aligned bottom edges identify levels across the full panel subtree; the picked floor is 01 and observed rows increment above it (00, -01, etc. below it).
Aligned left edges identify bays, restarting at 01 for every elevation.
All alignment uses document tolerance.
Unequal panel heights/widths are supported when their starting edges align.
Missing floors/bays are not inferred from gaps, and staggered layouts may require preparation.
Temporary IDs, existing elevation text, and object names do not drive numbering.
Updating a single panel retains the same inferred address as updating the complete panel subtree with the same references.

All geometry and document-wide identity checks run before any attribute write.
Duplicate addresses and collisions with unselected objects fail without changes.
The PID audit checks the resulting state of all panels in the subtree: selected proposed IDs plus unselected existing IDs.
Even duplicate PIDs on two unselected panels are reported and block writes.
Blank unselected IDs stay blank; selected updates that resolve old duplicates are allowed.
Renumbering a panel that already has generated dependencies is blocked until those dependencies are cleared.
An identical rerun makes no changes.
Attribute changes share one Rhino Undo entry; unrelated metadata and geometry are preserved.
Escape at any of the four prompts exits before attributes are written.

`PCcreate` initializes the selected panels' grid from selected guide curves.
A panel that no selected guide applies to (or that has another problem of its own) is skipped and left unchanged, its reason is printed and it stays selected; the other panels still get their grid.
Since version 1.0.80 it also writes `CW_2.00_UNIT_DIMENSION`, `CW_2.01_UNIT_WIDTH`, and `CW_2.02_UNIT_HEIGHT` from each panel's local extents, using invariant five-decimal values (`widthxheight` for the combined dimension).
Existing dimension values are refreshed.
Rerunning PCcreate resets the generated grid; since 1.2.4 it no longer writes or deletes cell assignments (see *Cladding configuration* below).
Since version 1.0.81, its intermediate tracks start segmented even when a guide spans multiple cells.
Guide coverage still determines missing segments; guide continuity does not create a merge mask.
Merge explicitly in PCeditor or apply PCcrvTemplate when desired.
Perimeter frame behavior is unchanged.

Since version 1.0.82, changing H/V values or row/column dimensions in PCeditor preserves the current delete, hide, and merge masks by track/segment index.
Cladding materials, parent-cell links, and extrusion profile assignments retain their layout while coordinates move.
Save/reload persists the same masks; adding or removing tracks remains an explicit topology edit.

Since version 1.0.84, cladding-view dashed boundaries follow the resolved cladding region across actual shared edges, including indirect parent references and spanning/nonrectangular logical cells.
Cell label numbering and material code equality do not determine line style: separate owners stay solid even with the same material, and deleted logical-cell interiors remain absent.

Use `PCsyncSrf` after editing associated cladding surfaces or their material layers to reconstruct the selected panels' cladding layout, material assignments, and cell ownership.
Use `PCsyncCrv` after editing associated extrusion curves to reconstruct the selected panels' H/V grid and curve topology.
Both read existing geometry back into panel attributes and refresh dependency metadata and panel dimensions; select the source panel Breps in a saved document.

`PCbake` participates in Rhino's command-owned Undo record when invoked from the command line and opens its own record only when called without an active command record.
A successful batch therefore appears as one normal Rhino Undo entry without attempting an unsupported nested record.
Since version 1.0.83, PCbake normalizes parent/child CIDs before checking selected panel identities.
Parent and child panels sharing a PID can update together.
Every panel in a duplicate-CID group is skipped and marked like any other failing panel; unique-CID panels still update.
An all-duplicate selection succeeds without dependency changes.
Legacy unsuffixed dependencies whose ownership is ambiguous between selected panels are preserved and reported; dependencies belonging to skipped panels are excluded from updates.
Existing managed dependencies can remain object-locked, object-hidden, or on locked/hidden managed layers: update and stale/duplicate deletion bypass those mutation modes without unlocking/showing the objects or changing layer state, and retained object-level mode is preserved.
Managed extrusion curves use object colors by planned type: main-frame curves are Blue (`RGB 0,0,255`), horizontal intermediate curves are Purple (`RGB 128,0,128`), and vertical intermediate curves are DarkGreen (`RGB 0,100,0`).
`PCbake` applies the colors to the curves it creates, and `PCsyncCrv` corrects existing curves within the selected-panel scope.

Panel cladding saves persist cell ownership and materials under `UD_CLADDING_LOGIC` (`CW_9.01_CLADDING_LOGIC` in 1.1.0–1.2.1, `CW_2.13_CLADDING_LOGIC` before).
This key stores the cladding JSON, separate from the hidden segments in `UD_FRAME_CONFIG`.

### Cladding configuration (1.2.4)

`UD_CLADDING_LOGIC` is the only cladding the plug-in reads.
Each cell holds its material code (owner cell), its owner's label (member cell) or `""` (unassigned).
The `CW_4.xx_CLADDING_*` keys are output for schedules and scripts, written on cladding saves only with the `PCauto` switch "Cladding cell keys" on (since 1.5.0; always before), and never read: their number or content cannot stop a panel from loading.

- Unconfigured panel (no `UD_CLADDING_LOGIC`): it loads from the `CW_2.03`/`CW_2.04` offsets alone, with blank cells.
  `PCcreate` writes no `CW_4` placeholders or logic and leaves any `CW_4` keys already on the panel untouched; `PCsyncCrv` leaves its cladding keys alone; `PCmatchSrf` refuses it as a source.
- Configured panel: the logic must name exactly the cells of the H/V grid (`PANEL_CLADDING_LOGIC_GRID_MISMATCH` otherwise); a `UD_FRAME_CONFIG` that does not fit H/V reads as the full lattice with a warning.
  Rerunning `PCcreate` keeps the logic when the grid size is unchanged and deletes it when the grid size changed.
  In `PCeditor`, a grid-size change on a configured panel must be saved with Save Both.
- Logic saved before 1.2.4 holds ownership only; since 1.5.0 `CW_4` is never read, so such a panel loads with its owner cells blank until its materials are assigned and saved again.
  `PCsyncSrf` combines that saved owner graph with current Rhino surface coverage and material layers, while edited splits and merges remain geometry-authoritative.

Since version 1.0.85, panel roles come from `CW_1.06_UNIT_TYPE` (since 1.1.0 together with `CW_5.00_DEFINITION_A`, see above; before 1.1.0 `flat` had no suffix, `corner_parent` used `_P` and `corner_child` `_C`, and `-P`/`-C` before 1.0.99).
Keys and values ignore case and surrounding value whitespace.
The old `parent` and `child` flags are ignored.
Material surfaces and extrusion curves inherit the suffix before their cell/curve code, for example `CID-ABC-W1-03-01_P_0A` and `CID-ABC-W1-03-01_P_INT-B1`.
Existing PC save/create/match/spawn/sync/update paths apply the rule.
Changing to `flat` clears a stale panel CID role suffix.
A missing or unsupported unit type does not rewrite an existing custom panel CID or fall back to legacy flags.

Since version 1.0.86, panel and managed dependency object names use a shortened CID: `CID-ABC-S1-06-14` becomes `S1-06-14`, and `CID-ABC-S1-06-14_P_INT-B1` becomes `S1-06-14_P_INT-B1`.
Since 1.2.5 the leading `CID-<project>-` of any project is removed (`CID-XYZ-S-04-36` becomes `S-04-36`), without changing the full CID user text; a `CID-` identifier without a second `-` loses only `CID-`, and custom identifiers are preserved.
Prefix matching ignores case.
Create, save, match, bake, and sync normalize source-panel names from the current CID.
Bake and sync apply the same rule to surfaces and extrusion curves.
Run PCbake on existing configured panels to refresh their surface names; existing curves keep theirs until `PCsyncCrv` runs.
Both sync commands detect name-only changes; missing CID leaves the panel name alone.

Since version 1.0.87, PCeditor displays total width and height on separate lines with five decimal places and shows the shortened panel CID in Current Panel.
In Extrusion view, selecting frame or intermediate curves opens the floating profile-assignment panel on the canvas.
Drag profiles from the sidebar into it; clear the selection or press Escape to hide it.
Version 1.0.88 fits assigned profiles into two columns within the same floating panel width, with each profile code above its length modifier and remove button.

Curve profile assignment is suspended.
PCeditor's Extrusion view edits the layout only (merge, explode, hide, add, delete and offsets); it no longer shows the profile catalogue, the floating assignment panel or assigned codes on curve labels.
Existing `UD_FRAME_ASSIGNMENTS` are kept, follow layout edits and are saved back; PCmatchCrv, PCsyncCrv and PCbake (for curves it creates) still use them.
The assignment UI remains dormant for a later decision.

Baked cladding surfaces and extrusion curves inherit the panel's `CW_1.05_LOT` value, including leading zeros.
`PCbake`, `PCsyncSrf`, and `PCsyncCrv` use this canonical lot key for inherited metadata.
An absent panel lot leaves synced dependencies without that key; baking surfaces requires a populated lot.
Version 1.0.79 replaces `CW_1.05_RELEASE` with `CW_1.05_LOT` without an old-key fallback.
Existing Rhino data must already use the new name.

Every baked cladding Brep persists its complete logical coverage under `Merge_Mark`, including the owner: a single-cell surface stores `0A`, while a merged surface stores values such as `0A;1A`.
A complete baked coverage partition lets `PCsyncSrf` distinguish a hidden mullion inside one merged surface from an obsolete boundary between separate surfaces.
Unmarked surface sets do not preserve geometry-missing offsets from the PCeditor parent graph; unmatched stored values are cleared and the geometry-derived canonical coverage is then written.
Mixed or invalid coverage fails before mutation rather than guessing.
The former `CW_1.03_CLADDING_CELLS` name is not read since 1.5.0, and sync leaves it on the surface as it is.

Combined cladding types and cladding signatures are suspended: the plug-in writes no type or signature keys, and the editor shows no cladding type preview.
Material, owner-graph, and topology validation remain active.
The old identity/workbook utilities remain dormant for a future design decision.

Frame configuration is the readable `UD_FRAME_CONFIG` text, plus the `CW_1.08` code when naming convention sync is on.
A saved default grid also gets a complete config.
No dimensions, profile definitions or generated typology hash are included in this value.
The versioned JSON once stored in `CW_1.08_FRAME_CONFIG` (1.0.96 to 1.0.99) and the binary masks are not read since 1.5.0.

`UD_FRAME_ASSIGNMENTS` stores the version-2 assignment JSON: `f` contains perimeter assignments, `s` segment assignments, `d` profile definitions and calculation settings, and `x` length modifiers.
No assigned profiles means this key is removed.
Generated curve attributes (`Extrusions` and per-code formulas) keep their existing format.
Malformed payloads fail validation.
PCcreate resets frame settings; cladding-only saves preserve them.

The extrusion view maintains an image-backed project catalogue of framing profiles in the workbook `Extrusions` sheet.
PDF schedule die numbers such as `ALU-H0651` import as `1D-ALU-H0651`; profile codes are additive per `FRM`/`INT` curve and baked curves expose the sorted codes in `Extrusions` user text for length take-off.
Panel assignment state is stored in `UD_FRAME_ASSIGNMENTS`.

The package keeps the Windows x64 Skia/HarfBuzz native binaries both in their `.deps.json` runtime paths and beside the RHP.
Rhino's plug-in load context requires the top-level copies for native P/Invoke resolution during PDF profile extraction.

When Rhino is open, the production installer stages the bundle under LocalAppData instead of overwriting a loaded plug-in.
Close Rhino and run the installer inside the reported staged bundle to activate it.

The installed RHP and its private dependencies live at `%LOCALAPPDATA%\PanelCladdingEditor\plugin\<version>`.
The installer writes the complete Rhino 8 current-user registration directly: root product/startup metadata, `PlugIn\FileName`, and the exact fourteen-command `CommandList`.
It does not rely on Rhino consuming a shorthand root `FileName` during first startup.
Installer validation rejects shorthand-only, partial, stale-command, or mixed registrations.
It removes the legacy `PanelCladdingEditor` root from Rhino Package Manager discovery.
Do not place the RHP under `%APPDATA%\McNeel\Rhinoceros\packages` while the registry installation exists; doing so gives Rhino two loaders for one plug-in identity and produces `ID already in use`.
To move to the Yak package, uninstall this installation first (see Package Manager installation).

Only `PanelCladdingEditor.rhp` is shipped for the plug-in assembly.
Do not also ship the identical `.dll`; Rhino interprets both files as plug-ins with the same ID.

The installer writes `%LOCALAPPDATA%\PanelCladdingEditor\install-manifest.json` for hash validation and ownership-aware uninstall.
Run `Uninstall-PanelCladdingEditor.ps1` only while Rhino is closed.

## Package Manager (Yak) installation

Since 1.2.4 the plug-in is also published as a Rhino Yak package, so users install and update it from Rhino's `_PackageManager` instead of running the zip installer.
The package goes to a company-internal package source, not the public McNeel server: a shared folder (or a private Yak server) that Package Manager lists alongside `https://yak.rhino3d.com`.
Only people with access to that folder see the package.

Build, and optionally publish, from the repository:

```powershell
# Build artifacts\panelcladdingeditor-<version>-rh8_<n>-win.yak and its .sha256
.\Packaging\PanelCladdingEditor\Build-PanelCladdingEditorYak.ps1
# Build and copy the package into the company source folder
.\Packaging\PanelCladdingEditor\Build-PanelCladdingEditorYak.ps1 -Source \\server\share\RhinoPackages
# Publish a package that is already built and verified
.\Packaging\PanelCladdingEditor\Build-PanelCladdingEditorYak.ps1 -PackagePath <file.yak> -Source \\server\share\RhinoPackages
```

The script reuses `Build-PanelCladdingEditorPackage.ps1` (same files and GUID checks), writes the Yak `manifest.yml` with a `guid:` keyword so Rhino can offer the package when a model needs the plug-in, and runs Rhino 8's `Yak.exe build --platform win`.
A folder source only needs the `.yak` file copied in, so publishing needs no Rhino Accounts login; an `http(s)` source is pushed with `Yak.exe push` and that server's own authentication.
The public McNeel server is refused.
A published version is never replaced: publishing different content under an existing version fails, so bump the version for every release.

The `rh8_<n>` tag follows the RhinoCommon the plug-in was compiled against: a package built with Rhino 8.33 installed is offered only to Rhino 8.33 or newer.

Each user, once:

1. Close Rhino.
   If the zip release is installed, run its `Uninstall.cmd` (the Yak copy and the registry copy must never both exist; the zip installer also moves a Package Manager copy aside).
2. Start Rhino, open `Options > Package Manager`, and add the company folder (for example `\\server\share\RhinoPackages`) to `Sources`.
3. Run `_PackageManager`, search `PanelCladdingEditor`, install, and restart Rhino.

Updating: publish a new version to the source; users see it in `_PackageManager` (Updates) and the new version loads after a Rhino restart.
Rhino installs packages under `%APPDATA%\McNeel\Rhinoceros\packages\8.0\PanelCladdingEditor\<version>`.

## Downloadable release installation

Download the `PanelCladdingEditor-<version>-win-x64.zip` asset from [GitHub Releases](https://github.com/Island-Exterior-Fabricators/PanelCladding/releases/latest), extract all files, close Rhino, and run `Install.cmd` normally.
The launcher installs for the current Windows user and runs `-Mode Validate` before reporting success.
Restart Rhino and run `PCeditor`.
Use `Uninstall.cmd` with Rhino closed to remove it.
See `QUICKSTART.txt` for command-line repair, validation and checksum verification.

Installation uses LocalAppData and HKCU only.
It requires no administrator rights, SDK, MCP server, or machine-wide execution-policy changes.
Rhino 8 with its .NET 8 runtime must already be installed on Windows x64; macOS is not supported by the WPF UI.
Organization script policies may still restrict unsigned PowerShell scripts.

Rhino 8.20 or newer includes .NET 8 by default.
If Rhino is configured to use .NET Framework, select .NET Core with `SetDotNetRuntime` and restart it.
See [McNeel's runtime guide](https://developer.rhino3d.com/guides/rhinocommon/moving-to-dotnet-core/).

The package builder verifies compiled assembly/class/manifest GUIDs and versions, then produces a ZIP and SHA-256 sidecar beside the bundle directory.
Only the direct RHP and private managed/Windows x64 native dependencies are shipped.
Build machines require the .NET 8 SDK and RhinoCommon; end users do not need the SDK.
