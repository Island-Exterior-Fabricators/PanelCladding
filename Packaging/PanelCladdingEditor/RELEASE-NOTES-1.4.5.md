PanelCladdingEditor 1.4.5 for Rhino 8 on Windows x64.
The panel weight `CW_6.02_UNIT_WEIGHT` is no longer refreshed by default; switch it on per model with `PCauto`, and every other command behaves as in 1.4.4.
Read **Before upgrading from 1.2.5** if you still run 1.2.5.

### Install without administrator access

1. Download **PanelCladdingEditor-1.4.5-win-x64.zip** (not the source-code ZIP).
2. Extract all files and close every Rhino window.
3. Double-click **Install.cmd** normally; do not use Run as administrator.
4. After installation and validation pass, start Rhino and run **PCeditor**.

To upgrade an earlier zip installation, follow the same steps.
The installer replaces the previous version and keeps it in a rollback folder.
Do not also install through Rhino Package Manager.

Requires **Windows x64 and Rhino 8 running .NET 8**.
Files install to `%LOCALAPPDATA%\PanelCladdingEditor\plugin\1.4.5`, with registration only in `HKEY_CURRENT_USER`.
Close Rhino and run **Uninstall.cmd** to uninstall.
**QUICKSTART.txt** has repair, validation and SHA-256 verification commands.

### Changes in 1.4.5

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
  The choice is saved in the model (document string `PanelCladdingEditor.AutoAttributesOff`), so everyone who opens the model works with the same switches; since 1.4.5 a model without it has the weight off and every other value on.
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
The repository check passed on the same commit in the pre-push hook, including the full regression suite (84 smokes) in both configurations with the updated PCauto checks for the weight default and the `none` value.
The weight default has not been run in a live Rhino acceptance session.
