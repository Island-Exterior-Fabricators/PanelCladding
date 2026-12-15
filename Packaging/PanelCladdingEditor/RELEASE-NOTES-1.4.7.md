PanelCladdingEditor 1.4.7 for Rhino 8 on Windows x64.
Panel sizes snap to the 1/32" grid, every `PCauto` value is off by default, and `PCeditor` outlines the panels of the same type and can apply a saved configuration to them.
Read **Before upgrading** below: sizes and auto values behave differently after the upgrade.
Read **Before upgrading from 1.2.5** if you still run 1.2.5.

### Install without administrator access

1. Download **PanelCladdingEditor-1.4.7-win-x64.zip** (not the source-code ZIP).
2. Extract all files and close every Rhino window.
3. Double-click **Install.cmd** normally; do not use Run as administrator.
4. After installation and validation pass, start Rhino and run **PCeditor**.

To upgrade an earlier zip installation, follow the same steps.
The installer replaces the previous version and keeps it in a rollback folder.
Do not also install through Rhino Package Manager.

Requires **Windows x64 and Rhino 8 running .NET 8**.
Files install to `%LOCALAPPDATA%\PanelCladdingEditor\plugin\1.4.7`, with registration only in `HKEY_CURRENT_USER`.
Close Rhino and run **Uninstall.cmd** to uninstall.
**QUICKSTART.txt** has repair, validation and SHA-256 verification commands.

### Before upgrading

- **Panel sizes snap to the 1/32" grid.**
  The first time a model is opened or a panel is refreshed, a width or height within 0.001 in of a 1/32 in step is rewritten to that step, so a few panels of an existing model change by at most 0.001 in (for example `106.49988` becomes `106.50000`).
  Sizes farther from the grid, such as `171.37037`, are kept as measured.
  The model is marked modified when this happens, so save it afterwards.
- **No auto value is refreshed until you switch it on.**
  In a model where nobody has saved a choice in `PCauto`, `CW_2.00_UNIT_DIMENSION`, `CW_2.01_UNIT_WIDTH`, `CW_2.02_UNIT_HEIGHT`, `CW_2.07_UNIT_AREA` and `CW_6.02_UNIT_WEIGHT` are no longer refreshed in the background; before, only the weight was off.
  This includes existing models: the values they hold are kept as they are, so a hand-entered size is never overwritten.
  To have values refreshed again, run `PCauto`, tick the values you want and Save; the choice is stored in the model for everyone who opens it.
  A choice already saved in a model keeps its meaning.
  `UD_PLANE` is always refreshed.
  Colleagues on 1.4.5 or 1.4.6 still refresh the four other values in a model without a saved choice, so save one with `PCauto` if the team runs mixed versions.

### Changes in 1.4.7

- **Panel width and height snap to the 1/32" grid.**
  They are now measured from the trimmed Brep boundary along the panel's own width and height directions instead of from the render mesh, which loses about 0.0001 in at large coordinates and used to rewrite a stored `106.50000` as `106.49988`.
  A measured value within 0.001 in of a 1/32 in step is set to that step; any other value is kept as measured, so deliberate sizes such as `171.37037` stay.
  The snapped value is used for the width, height and dimension text, for grouping panels of one type (so `120"` and `120.00002"` are one type and leave no gap in the PNL sequence) and for `PCpid`, `PCeditor`, the naming workbook and `PCsyncSrf`.
  In a millimetre model, the type of a panel can change once when its converted size was a few bits off a grid value.
- **Every auto value is off by default.**
  A model without a saved `PCauto` choice now keeps every value except `UD_PLANE` as it is (see Before upgrading).
  `PCauto` opens with every switch unticked in such a model, and confirming without ticking anything changes nothing.
  The command-line message after a refresh names the values it actually kept current.
  `PCcreate`, `PCpid`, `PCsyncSrf`, `PCsyncCrv` and the `PCeditor` save still write the sizes they measure.
- **PCeditor outlines panels of the same type.**
  While the editor is open, the viewport draws the edited panel in red and every other panel of the same type in a thinner cyan.
  The type follows the editor's view: in Cladding view, the same `UD_CLADDING_LOGIC` (same cells, materials and ownership, compared as parsed cells); in Extrusion view, the same `CW_1.08_FRAME_CONFIG` code.
  Every panel in the `Surfaces - PNL` tree counts except `Not in Scope` and `By Others` layers.
  A card at the top left of the canvas shows the count for the current view, for example `12 same cladding`.
  Closing the editor removes every outline.
- **PCeditor can apply a saved configuration to the same type.**
  The **Apply to same type** switch on the canvas is off every time the editor opens.
  With it on, each save asks for confirmation, then saves the edited panel and applies the saved cladding (Save Cladding), frame configuration (Save Extrusions) or both (Save Both) to the other panels of the same type, in one Undo step.
  The other panels keep their own dimensions and offsets, as with `PCmatchSrf` and `PCmatchCrv`; a panel that cannot take the change is skipped, marked with a `check!` dot and left unchanged.
  When the edit changed the H/V counts, the other panels' grids no longer fit, and the dialog offers to save this panel only or to cancel.

### Changes in 1.4.6

- **One problem panel no longer stops a command.**
  `PCcrvTemplate`, `PCmatchSrf`, `PCmatchCrv`, `PCclear` and the write stage of `PCsyncSrf` and `PCsyncCrv` used to stop the whole run, with no panel changed, when one selected panel could not be read or planned.
  They now skip that panel, leave it unchanged and process the others, as `PCcreate` and `PCbake` already did.
  Examples: a `PCmatchCrv` target whose H/V counts differ from the source, a `PCmatchSrf` target the source does not fit, a `PCcrvTemplate` panel with unreadable frame data.
  A source panel that is also picked as a target is now used as the source only.
  Locked, hidden and worksession reference panels are skipped before anything is written, instead of making Rhino refuse the write and undo the run.
  Problems that are not about one panel (the model not saved, nothing selected, an unreadable source panel or workbook, Rhino refusing a write) still stop the run and undo it.
  `PCpid` is unchanged: it numbers every panel together, so it still stops on any problem panel.
- **Every skipped panel is marked with a `check!` dot.**
  `PCcreate`, `PCclear`, `PCcrvTemplate`, `PCmatchSrf`, `PCmatchCrv`, `PCbake`, `PCsyncSrf` and `PCsyncCrv` put one text dot at the centre of each panel they skipped, on layer `Reference::Dots - PanelCladding` (created in red when missing).
  The dot shows `check!`; its secondary text names the command, the problem and why the panel was skipped, and its attributes (`PC_Check_Panel`, `PC_Check_PID`, `PC_Check_Command`, `PC_Check_Stage`, `PC_Check_Detail`, `PC_Check_Date`) keep the details and the date.
  Skipped panels are listed on the command line and left selected; one Undo removes the dots with the rest of the run.
  The next run of the same command on a panel removes the dot it left there; dots of other commands stay.
  `PCbake` no longer uses the layer `PCbake Issues`: it removes its old dots from the panels it bakes, and the empty layer can be deleted.
  `PCcrvTemplate` panels that already have merge runs are marked too.
- **PCpid accepts digits in the project code.**
  The code is any three letters or digits, such as `ABC` or `AB3`; before, only three letters were accepted, so models whose code has a digit could not use it.
- **One failing panel no longer stops the automatic attribute refresh.**
  When the sizes, area, weight or `UD_PLANE` of one panel cannot be refreshed, the other panels are still refreshed and the command line names up to ten panels that were not.

### Changes in 1.4.5

Superseded in 1.4.7: every switchable value is now off by default, not only the weight.

- **The weight auto attribute is off by default.**
  In a model where nobody has saved a choice in `PCauto`, the plug-in keeps the sizes, area and `UD_PLANE` current but no longer refreshes `CW_6.02_UNIT_WEIGHT`.
  This includes existing models: the weight they already hold is kept as it is, so it can be filled by hand.
  To have the weight calculated again (`CW_6.01_PSF` × area), run `PCauto`, tick `CW_6.02_UNIT_WEIGHT` and Save; the choice is stored in the model for everyone who opens it.
  A model in which every value is switched on now stores `none` in the document string `PanelCladdingEditor.AutoAttributesOff`.
  Choices saved with 1.4.3 or 1.4.4 keep their meaning.
  Colleagues still on 1.4.3 or 1.4.4 refresh the weight in a model without a saved choice, so save one with `PCauto` if the team runs mixed versions.

### Changes in 1.4.4

- **PCcreate skips a panel without applicable guides instead of stopping.**
  A panel that none of the selected curves cuts, or that has another problem of its own such as a frame that cannot be built, is skipped and left unchanged; the other panels get their grid as usual.
  The command line names each skipped panel with its reason, the summary counts the skipped panels, and the skipped panels stay selected after the command so they can be inspected.
  Before, one such panel stopped the whole run with `PANEL_CLADDING_CREATE_APPLICABLE_GUIDES_REQUIRED` and no panel was changed.
  Problems that are not about one panel (the model not saved, no panel or curve selected, Rhino refusing a write) still stop the run and undo it.
  When every selected panel is skipped, nothing changes and no Undo step is added.

### Changes in 1.4.3

- **New command PCauto.**
  It opens a dialog with one switch for each auto attribute the plug-in keeps current on panels: `CW_2.00_UNIT_DIMENSION`, `CW_2.01_UNIT_WIDTH`, `CW_2.02_UNIT_HEIGHT`, `CW_2.07_UNIT_AREA` and `CW_6.02_UNIT_WEIGHT`.
  A value switched off is no longer refreshed and keeps its current text, so it can be filled by hand.
  `UD_PLANE` is shown but always stays on, because every command reads the stored panel frame.
  The choice is saved in the model (document string `PanelCladdingEditor.AutoAttributesOff`), so everyone who opens the model works with the same switches; from 1.4.5 to 1.4.6 a model without it had the weight off and every other value on, and since 1.4.7 every value except `UD_PLANE` is off.
  After Save, the values that are on are refreshed on every panel when the command ends.
  The switches apply only to the background refresh: `PCcreate`, `PCpid`, `PCsyncSrf`, `PCsyncCrv` and the `PCeditor` save still write the sizes they measure.
- The plug-in now has 14 commands, and the installer registers `PCauto` with the others.

### Changes in 1.4.2

- **PCbake overwrites existing curves.**
  With `Scope=Curves` or `All`, curves are reconciled like surfaces from the panel's current values: a curve that is still expected is overwritten in place, missing curves are created and obsolete or duplicate ones deleted.
  Hand edits made directly on baked curves are replaced, so run `PCsyncCrv` first to keep them.
- **PCbake skips a failing panel instead of stopping.**
  A panel with its own problem (no PID, locked or hidden, duplicate CID, a layout that cannot be generated, a layer name Rhino cannot create) is skipped, left unchanged and marked with a red dot on layer `PCbake Issues` that names the problem; the other panels bake normally.
  Fix the panel and bake it again: its dot is removed.

### Before upgrading from 1.2.5

- **Command names (1.3.0):** every command is `PC` plus camel case: `PCeditor`, `PCcreate`, `PCclear`, `PCcrvTemplate`, `PCmatchSrf`, `PCmatchCrv`, `PCbake`, `PCsyncSrf`, `PCsyncCrv`, `PCpid`, `PCreport`, `PCtemplatePNL`, `PCweb` (1.4.0) and `PCauto` (1.4.3), 14 commands.
  Old spellings such as `PCEditor` still run.
- **PCbake (1.3.0)** replaces `PCupdate`, `PCspawnSrf` and `PCspawnCrv`, which no longer exist.
  Change aliases, toolbar buttons and macros that call them.
  `PCbake` has a `Scope` option (`Surfaces`, `Curves`, `All`) that starts at `Surfaces` on every run.
- **Not in Scope / By Others (1.3.0):** layers whose name contains these words (any case; spaces, `-` and `_` ignored) under `Surfaces - PNL` or `Curves - PNL` are not tracked: PCpid does not number their panels, PCbake creates no curves for them (since 1.4.2 such a panel is skipped and marked), the naming sheet and PCreport leave them out.
  Their auto values are kept current (1.4.0).
- **PCeditor (1.3.0):** the Extrusion view edits the layout only (merge, explode, hide, add, delete, dimensions).
  Profile assignment is suspended; existing `UD_FRAME_ASSIGNMENTS` are kept when extrusions are saved.

### Changes from 1.2.5 to 1.4.1

- New command **PCreport** (1.3.0): checks the active saved model's layers, panel attributes and managed surfaces and curves, read-only.
  Selecting rows selects and zooms to their objects; Rescan reads the model again; Export writes `<model> - PC Report.xlsx` (Summary and Issues).
- New command **PCweb** (1.4.0): opens the active saved model in Wireframe Web, the team's read-only web viewer, when it is installed (Wireframe Web 1.0.0 or later, a separate per-user install).
  The model must be named `<CODE> - ....3dm`.
  With unsaved changes PCweb asks: Yes saves first, No opens the last save, Cancel stops.
- 1.4.0 corrections: auto values are refreshed on Not in Scope / By Others panels; PCreport checks only objects the plug-in manages (26 rules); PCreport's Detail column fills the window.
- 1.4.1: the package README uses fictional project codes; the installer's registration names "Panel Cladding Editor contributors" as the organization and moves only the `PanelCladdingEditor` folder out of Rhino Package Manager's packages folder.

The full details are in the package README.

### Validation

The release check passed on the release commit: Debug and Release builds with zero warnings and errors, compiled assembly/class GUID and version checks, the payload hashes, and the extracted-package install/repair/validate/uninstall and registration tests, which expect the 14 commands, under non-elevated Windows PowerShell 5.1.
The repository check passed on the same commit, including the full regression suite in both configurations with the checks for the 1/32" snapping, the all-off `PCauto` default and the same-type outline and apply logic.
Neither the new size snapping, the new defaults nor the same-type outline and apply switch have been run in a live Rhino acceptance session yet.
