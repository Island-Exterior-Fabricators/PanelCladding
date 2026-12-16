PanelCladdingEditor 1.5.0 for Rhino 8 on Windows x64.
The plug-in now reads panel data only from the current `UD_` keys, no longer reads the naming convention sheet, bakes curves into `Reference::Curves - STEP`, and `PCclear` asks what to clear.
Read **Before upgrading** below: this release changes what the plug-in reads and writes in existing models, and the changes cannot be undone by going back to an older version.
Read **Before upgrading from 1.4.7 or older** if colleagues on your team still run an older version.

### Install without administrator access

1. Download **PanelCladdingEditor-1.5.0-win-x64.zip** (not the source-code ZIP).
2. Extract all files and close every Rhino window.
3. Double-click **Install.cmd** normally; do not use Run as administrator.
4. After installation and validation pass, start Rhino and run **PCeditor**.

To upgrade an earlier zip installation, follow the same steps.
The installer replaces the previous version and keeps it in a rollback folder.
Do not also install through Rhino Package Manager.

Requires **Windows x64 and Rhino 8 running .NET 8**.
Files install to `%LOCALAPPDATA%\PanelCladdingEditor\plugin\1.5.0`, with registration only in `HKEY_CURRENT_USER`.
Close Rhino and run **Uninstall.cmd** to uninstall.
**QUICKSTART.txt** has repair, validation and SHA-256 verification commands.

### Before upgrading

- **Panels that carry only deprecated data lose it.**
  A panel's configuration is now read only from `UD_FRAME_CONFIG`, `UD_CLADDING_LOGIC` and `UD_FRAME_ASSIGNMENTS`, plus the `CW_2.03` / `CW_2.04` offsets and the identity, hand-input and auto keys.
  Older versions used to read, migrate or fall back to other keys; this version ignores them.
  The deprecated keys are `CW_9.01_CLADDING_LOGIC`, `CW_9.02_FRAME_CONFIG`, `CW_2.09_FRAME_ASSIGNMENTS`, `CW_2.10_MERGE_MASK`, `CW_2.11_HIDE_MASK`, `CW_2.12_DELETE_MASK`, `CW_2.13_CLADDING_LOGIC`, `CW_1.03_CLADDING_CELLS`, `CW_2.14_CLADDING_TYPE`, `CW_2.13_CLADDING_TYPE`, `CW_1.10_CLADDING_TYPE`, `CW_4.00_CLADDING_TYPE`, `CW_4.00_CLADDING_SIGNATURE`, `Signature`, `CW_1.5D_FRAME TYPOLOGY`, `Plane`, `Config` and `AUTO_panel`.
  Legacy content inside current keys is ignored as well: the versioned JSON or readable text in `CW_1.08_FRAME_CONFIG`, the `CW_4` materials of cladding logic written before 1.2.4, the binary masks, the `CW_2.09` assignments and assignment payloads in `CW_1.09_FRAME_TYPE`.
  Such a panel loads as the full lattice of its own H/V tracks with unconfigured cladding (owner cells blank until materials are assigned and saved again) and no assignments.
  Its old configuration is lost the next time the panel is saved, because the save writes the configuration in use.
  Before upgrading, run **PCreport** in each model: rule A11 lists the panels that still carry deprecated keys, and rule A09 the assignment payloads in `CW_1.09_FRAME_TYPE`.
  `PCclear` is the only command that removes the deprecated keys.
  Keys are matched by their exact full name, case ignored, never by number, so a key such as `CW_1.10_CAD_TYPE` or `CW_2.10_FOO` is never treated as deprecated.
- **A panel without a readable `UD_FRAME_CONFIG` no longer fails.**
  When the key is missing, its text does not parse, does not fit the panel's H/V track counts or breaks the topology rules, the panel is read as the full lattice with a warning.
  Before, `PANEL_FRAME_CONFIG_BACKUP_MISSING` stopped the command.
  `PCeditor` shows the warning as a status notice and a toast when it opens such a panel, `PCbake`, `PCsyncSrf`, `PCsyncCrv`, `PCmatchSrf`, `PCmatchCrv`, the same-type apply and `PCcrvTemplate` print one warning line per such panel and carry on, and `PCreport` lists it under the new rule A14.
  Reading writes nothing; the next extrusion save stores `UD_FRAME_CONFIG`.
- **The naming convention sheet is no longer read or written, and `CW_1.08_FRAME_CONFIG` and `CW_4.xx_CLADDING` are no longer written, until you switch them on.**
  Two new `PCauto` switches, **Naming convention sync** and **Cladding cell keys (CW_4.xx_CLADDING)**, are off in every model, including models that never saved a `PCauto` choice.
  With a switch off, every panel write leaves the keys it controls exactly as they are: nothing is added, changed or deleted, and with naming convention sync off the sheet is never opened.
  Values already in the model stay as they are, but they are not kept up to date: a `CW_1.08` code or a `CW_4` key written before the upgrade goes stale as the panel changes.
  To keep them current, run `PCauto` in that model, tick the switch and confirm the warning; the choice is stored in the model for everyone who opens it.
  Changing a switch writes nothing by itself: panels get the keys on their next write (`PCbake` writes `CW_1.08`), and the sheet on the next save of the main model.
  Nothing reads the sheet any more: the PNL format comes from the model's copy in the document string `PanelCladdingEditor.PNLFormat`, so run `PCtemplatePNL` in each model that should follow a recorded format, and Frame-Config codes come from the model's own table.
  A sheet row that disagrees with the model is reported and left as it is.
- **Curves are baked into `Reference::Curves - STEP`; `Curves - PNL` is left alone.**
  `PCbake` with `Scope=Curves` or `All` creates the managed curves on `Reference::Curves - STEP::Curves - <type>…`, following the panel's layer path below `Surfaces - PNL`, and creates the layers when missing.
  `PCsyncSrf` and `PCsyncCrv` read curves only from there.
  Nothing in `<root>::Curves - PNL` is created, changed, moved or deleted any more.
  Curves that older versions baked there stay in place and are no longer updated; `PCreport` rule L08 lists them, one issue per layer, so you can delete them by hand when you are ready.
  After the first `PCbake` of curves, a panel therefore has its current curves in `Curves - STEP` and its old ones in `Curves - PNL`; do not delete the old ones until you have checked the new ones.
  A panel directly on `Surfaces - PNL` still gets no curves; it needs a panel type layer.
- **`PCclear` opens a dialog and keeps the output-only keys.**
  After the panel selection, `PCclear` asks what to clear, and every run starts with the defaults.
  **Clear all other values (UD)** is ticked by default and deletes `UD_CLADDING_LOGIC`, `UD_FRAME_CONFIG`, `UD_FRAME_ASSIGNMENTS` and every deprecated key listed above.
  **Clear H&V** is unticked by default and deletes the `CW_2.03` / `CW_2.04` offsets; ticking it also ticks and locks the UD option, because the UD values no longer fit the grid without the offsets.
  Cancel, or Clear with nothing ticked, changes nothing.
  Identity, lot, wall type, auto attributes, hand-input fields and other keys stay.
  `PCclear` no longer deletes `CW_4.<cc>_CLADDING_<c><R>` or `CW_1.08_FRAME_CONFIG`: with the matching `PCauto` switch off they stay as they are, and with it on they are rewritten from the cleared state.
  A cleared panel that keeps its offsets opens as the full lattice with the notice about the missing `UD_FRAME_CONFIG` until its next extrusion save.
  Scripts and macros that call `-_PCclear` now get the dialog unless they give the options `UD=Yes|No` and `HV=Yes|No` during the selection.

### Before upgrading from 1.4.7 or older

- **Mixed versions in a team give mixed results.**
  Colleagues still on 1.4.7 or older keep reading and migrating the deprecated keys, keep writing `CW_1.08_FRAME_CONFIG` and the `CW_4` keys on every save, and keep syncing the naming convention sheet when they save the main model.
  They also keep baking curves into `Curves - PNL`, so a model that two versions edit collects curves in both places.
  They ignore the two new `PCauto` switches.
  A colleague on an older version can therefore write the keys and the sheet that you switched off.
  Upgrade everyone who edits the same model together, or agree who saves the main model until then.
- Going back to an older version does not restore anything that a save with 1.5.0 dropped.
  Keep a copy of each model before its first save with 1.5.0.

### Changes in 1.5.0

- **Panel data is read only from the `UD_` keys** (see Before upgrading).
  The migration that renamed older keys is removed, `PCsyncSrf` no longer reads or deletes `CW_1.03_CLADDING_CELLS` on surfaces, and the editor's change detection leaves the deprecated keys out.
  The frame-config code is never used to work out a configuration, not through the code registry, the `PanelCladdingEditor.FrameConfigCodes` document string or the sheet; `PCeditor` compares the configuration text to find panels of the same extrusion type, so the group is the same whether or not codes are written.
- **A missing or unreadable `UD_FRAME_CONFIG` is a warning, not a failure** (see Before upgrading).
  A panel without tracks gets no warning, because the full lattice is its only configuration.
  A cladding logic that does not fit the panel's grid still fails, as before.
- **`PCreport`:** rule A11 is now "Deprecated keys" and lists the panels that carry any key of the deprecated list; the new rule A14 lists panels whose `UD_FRAME_CONFIG` is missing or unreadable; rules L06 and D05 check the `Curves - STEP` layers; the new Info rule L08 lists old curves left in `Curves - PNL`; rule A09 still reports assignment payloads in the hand-input key `CW_1.09_FRAME_TYPE`, which `PCclear` must not delete.
- **Two new `PCauto` output switches**, both off by default (see Before upgrading).
  The `PCauto` dialog now shows the auto values and the two output switches; the choice of the output switches is stored in the document strings `PanelCladdingEditor.NamingConventionSync` and `PanelCladdingEditor.CladdingCellKeys` (`on` or `off`; absent means off).
  `PCtemplatePNL` keeps working whatever the switches are.
  `PCpid` still adds a blank `CW_1.08_FRAME_CONFIG` slot on a panel that has no such key; it never changes an existing value.
- **Curves are baked into `Reference::Curves - STEP`** (see Before upgrading).
  Layers named `Not in Scope` or `By Others` under `Surfaces - PNL` or `Curves - STEP` are still not tracked.
- **`PCclear` has an option dialog** (see Before upgrading).

The plug-in still has 14 commands, and no command was added or renamed.
The full details are in the package README.

### Changes in 1.4.7

- **Panel width and height snap to the 1/32" grid.**
  They are measured from the trimmed Brep boundary along the panel's own width and height directions, and a measured value within 0.001 in of a 1/32 in step is set to that step; any other value is kept as measured.
  The first time a model is opened or a panel is refreshed, a few panels can change by at most 0.001 in, and the model is marked modified, so save it afterwards.
- **Every auto value is off by default.**
  In a model without a saved `PCauto` choice, every value except `UD_PLANE` is kept as it is until you run `PCauto`, tick the values you want and Save.
- **`PCeditor` outlines panels of the same type** (red for the edited panel, thinner cyan for the others) and has an **Apply to same type** switch that applies a saved cladding, extrusion or both to the other panels of the same type in one Undo step; the switch is off every time the editor opens.

Releases 1.4.6 and older are described in the package README, which says in which version each behaviour started.

### Validation

The repository check (`tools/check.ps1 -Full`) passed on the release preparation commit: Debug and Release builds with zero warnings and errors, and the full regression suite in both configurations, including the smokes for the `UD_`-only reading and the missing-configuration warning, the `PCauto` output switches and the retained keys, the `Curves - STEP` baking and `PCreport` rule L08, and the `PCclear` options.
The package release verification (`Verify-Release.ps1`) and the regression run on the tagged commit are done when the release is published.
None of these changes has been run in a live Rhino acceptance session on a real project model yet; check a copy of a model before you save the real one.
