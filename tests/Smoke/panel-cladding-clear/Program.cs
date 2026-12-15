using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PanelCladdingEditor.Application.Interfaces;
using PanelCladdingEditor.Application.Services.PanelCladding;
using PanelCladdingEditor.Contracts.Responses;
using PanelCladdingEditor.Domain.Models.PanelCladding;
using PanelCladdingEditor.UI;

namespace PanelCladdingClearSmoke;

internal static class Program
{
    private static readonly Guid PanelOneId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid PanelTwoId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly string[] UserDefinedValues =
    [
        PanelCladdingKeyService.CladdingLogicKey,
        PanelCladdingKeyService.FrameConfigBackupKey,
        PanelCladdingKeyService.FrameAssignmentsKey
    ];

    private static readonly string[] Untouched =
    [
        "CW_4.00_CLADDING_0A", "CW_4.02_CLADDING_2A", PanelCladdingKeyService.FrameConfigKey,
        "CW_1.01_PID", "CW_1.02_CID", "CW_1.05_LOT", "CW_1.07_WALL_TYPE", PanelCladdingKeyService.UnitWidthKey,
        PanelCladdingKeyService.PlaneKey, PanelCladdingKeyService.FrameTypeKey, "CW_1.10_CAD_TYPE", "CW_2.10_FOO",
        "CW_9.01_NOTE", "CW_9.99_OFFSET_CUSTOM", "UD_OFFSET_CUSTOM", "CW_4.00_CLADDING_NOTE", "Signatures", "Custom"
    ];

    [STAThread]
    private static void Main()
    {
        var keys = new PanelCladdingKeyService();
        VerifyKeySets(keys);
        VerifyOptions();
        var planner = new PanelCladdingClearPlanningService(keys);
        VerifyUserDefinedOnly(planner);
        VerifyOffsetsForceUserDefined(planner);
        VerifyNothingTicked(planner);
        VerifyOutputsFollowSwitches(planner);
        VerifyClearedPanelLoads(keys, planner);
        VerifyDialog();
        VerifyAssemblyContract();
        Console.WriteLine("PASS: PCclear regression");
    }

    private static void VerifyKeySets(PanelCladdingKeyService keys)
    {
        Require(PanelCladdingKeyService.UserDefinedValueKeys.SequenceEqual(UserDefinedValues),
            "The UD option covers exactly UD_CLADDING_LOGIC, UD_FRAME_CONFIG and UD_FRAME_ASSIGNMENTS.");
        foreach (string key in UserDefinedValues.Concat(PanelCladdingKeyService.DeprecatedKeys)
                     .Concat(["ud_cladding_logic", "cw_2.13_cladding_logic", "SIGNATURE", "auto_panel"]))
        {
            Require(PanelCladdingKeyService.IsClearableUserDefinedKey(key), "The UD option must clear: " + key);
        }
        foreach (string key in Untouched.Concat(["", "CW_2.03_OFFSET_H0", "CW_2.04_OFFSET_V0", "CW_2.13_CLADDING_LOGIC_NOTE",
                     "CW_2.14_CLADDING_TYPE_NOTE", "cw_12.34_cladding_27zz", " Plane", "Config2"]))
        {
            Require(!PanelCladdingKeyService.IsClearableUserDefinedKey(key), "The UD option must keep: " + key);
        }
        Require(keys.IsOffsetKey("CW_2.03_OFFSET_H0") && keys.IsOffsetKey("cw_2.04_offset_v12") &&
                !keys.IsOffsetKey("CW_9.99_OFFSET_CUSTOM") && !keys.IsOffsetKey("UD_OFFSET_CUSTOM") &&
                PanelCladdingKeyService.IsHorizontalOffsetKey("CW_2.03_OFFSET_H3") &&
                !PanelCladdingKeyService.IsHorizontalOffsetKey("CW_2.04_OFFSET_V3"),
            "The H&V option covers exactly the CW_2.03 / CW_2.04 offsets.");
        string source = File.ReadAllText(Path.Combine(RegressionPaths.RepositoryRoot,
            "src", "PanelCladdingEditor", "Application", "Services", "PanelCladdingKeyService.cs"));
        Require(!source.Contains("IsClearableCladdingAssignmentKey", StringComparison.Ordinal),
            "The pattern-based clear classifier is gone.");
        Console.WriteLine("[OK] UD keys and deprecated keys by exact name; offsets by the H&V keys; number-sharing keys stay");
    }

    private static void VerifyOptions()
    {
        Require(PanelCladdingClearOptions.Default == new PanelCladdingClearOptions(true, false),
            "Every run starts with UD ticked and H&V unticked.");
        Require(new PanelCladdingClearOptions(false, true).Effective == new PanelCladdingClearOptions(true, true),
            "H&V forces the UD option.");
        Require(new PanelCladdingClearOptions(false, false).IsEmpty &&
                new PanelCladdingClearOptions(false, false).Describe() == "nothing" &&
                PanelCladdingClearOptions.Default.Describe() == "the UD values and the deprecated keys" &&
                new PanelCladdingClearOptions(false, true).Describe() == "the UD values, the deprecated keys and the H&V offsets",
            "The options describe the groups they clear.");
        Console.WriteLine("[OK] options default to UD on and H&V off; H&V forces UD");
    }

    private static void VerifyUserDefinedOnly(PanelCladdingClearPlanningService planner)
    {
        PanelCladdingClearPlan plan = RequireData(planner.CreatePlan(
            [PanelOne(), PanelTwo(), PanelOne()], PanelCladdingClearOptions.Default, PanelCladdingOutputSettings.Off),
            "UD-only plan");
        Require(plan.Panels.Select(panel => panel.ObjectId).SequenceEqual([PanelOneId, PanelTwoId]),
            "Input order is kept and duplicate panels collapse.");
        PanelCladdingClearPanelPlan one = plan.Panels[0];
        string[] expected = UserDefinedValues.Concat(["CW_9.01_CLADDING_LOGIC", "CW_2.10_MERGE_MASK", "Signature", "Plane",
            "CW_4.00_CLADDING_TYPE", "CW_1.10_CLADDING_TYPE"]).ToArray();
        Require(one.ClearedKeys.ToHashSet(StringComparer.Ordinal).SetEquals(expected) &&
                one.UserTextDeletes.ToHashSet(StringComparer.Ordinal).SetEquals(expected),
            "UD only removes the three UD values and the deprecated keys: " + string.Join(", ", one.UserTextDeletes));
        Require(one.UserTextWrites.Count == 0 && one.FrameConfiguration.Length == 0,
            "With both PCauto outputs off nothing is written.");
        Require(!one.UserTextDeletes.Any(key => Untouched.Contains(key) || key.StartsWith("CW_2.0", StringComparison.Ordinal)),
            "Offsets, identity, CW_4, CW_1.08 and unrelated keys stay.");
        Require(!plan.Panels[1].HasChanges && plan.Panels[1].UserTextDeletes.Count == 0,
            "A panel without UD values or deprecated keys is not written.");
        Require(plan.RemovedKeyCount == expected.Length, "The removed key count counts the cleared keys.");
        RequireFailure(planner.CreatePlan([], PanelCladdingClearOptions.Default, PanelCladdingOutputSettings.Off),
            "CLEAR_SELECTION_REQUIRED");
        Console.WriteLine("[OK] default run: UD values and deprecated keys only; CW_4, CW_1.08, offsets and identity stay");
    }

    private static void VerifyOffsetsForceUserDefined(PanelCladdingClearPlanningService planner)
    {
        PanelCladdingClearPanelPlan one = RequireData(planner.CreatePlan(
            [PanelOne()], new PanelCladdingClearOptions(false, true), PanelCladdingOutputSettings.Off), "H&V plan").Panels.Single();
        Require(one.ClearedKeys.Contains("CW_2.03_OFFSET_H0") && one.ClearedKeys.Contains("CW_2.04_OFFSET_V0") &&
                UserDefinedValues.All(one.ClearedKeys.Contains) && one.ClearedKeys.Contains("Signature"),
            "H&V removes the offsets and, forced, the UD values and deprecated keys.");
        Require(!one.UserTextDeletes.Any(Untouched.Contains), "H&V still keeps identity, outputs and unrelated keys.");
        Console.WriteLine("[OK] H&V clears the offsets together with the UD values");
    }

    private static void VerifyNothingTicked(PanelCladdingClearPlanningService planner)
    {
        PanelCladdingClearPlan plan = RequireData(planner.CreatePlan(
            [PanelOne(), PanelTwo()], new PanelCladdingClearOptions(false, false),
            new PanelCladdingOutputSettings(true, true)), "Empty plan");
        Require(plan.Panels.All(panel => !panel.HasChanges && panel.UserTextDeletes.Count == 0 &&
                    panel.UserTextWrites.Count == 0 && panel.FrameConfiguration.Length == 0) &&
                plan.RemovedKeyCount == 0,
            "Nothing ticked changes nothing, even with both outputs on.");
        Console.WriteLine("[OK] nothing ticked plans no change");
    }

    private static void VerifyOutputsFollowSwitches(PanelCladdingClearPlanningService planner)
    {
        PanelCladdingClearPanelPlan cells = RequireData(planner.CreatePlan(
            [PanelOne()], PanelCladdingClearOptions.Default, new PanelCladdingOutputSettings(false, true)), "CW_4 on").Panels.Single();
        Require(cells.UserTextWrites.Keys.ToHashSet().SetEquals(
                    ["CW_4.00_CLADDING_0A", "CW_4.00_CLADDING_0B", "CW_4.01_CLADDING_1A", "CW_4.01_CLADDING_1B"]) &&
                cells.UserTextWrites.Values.All(value => value == PanelCladdingKeyService.PersistedBlankCellValue),
            "With cladding cell keys on, CW_4 is rewritten blank for every cell of the kept 1H 1V grid.");
        Require(cells.UserTextDeletes.Contains("CW_4.02_CLADDING_2A") &&
                !cells.UserTextDeletes.Contains("CW_4.00_CLADDING_0A") &&
                !cells.UserTextDeletes.Contains(PanelCladdingKeyService.FrameConfigKey) &&
                cells.FrameConfiguration.Length == 0 &&
                cells.ClearedKeys.Count == RequireData(planner.CreatePlan([PanelOne()], PanelCladdingClearOptions.Default,
                    PanelCladdingOutputSettings.Off), "off").Panels.Single().ClearedKeys.Count,
            "Cell keys outside the grid go, CW_1.08 is untouched with naming sync off, and outputs are not counted as cleared.");

        PanelCladdingClearPanelPlan naming = RequireData(planner.CreatePlan(
            [PanelOne()], PanelCladdingClearOptions.Default, new PanelCladdingOutputSettings(true, false)), "naming on").Panels.Single();
        Require(naming.FrameConfiguration == "1H 1V" && naming.UserTextWrites.Count == 0 &&
                !naming.UserTextDeletes.Any(PanelCladdingOutputSettings.IsCladdingCellKey),
            "With naming sync on, CW_1.08 is coded from the full lattice of the kept offsets; CW_4 is untouched.");

        PanelCladdingClearPanelPlan both = RequireData(planner.CreatePlan(
            [PanelOne()], new PanelCladdingClearOptions(true, true), new PanelCladdingOutputSettings(true, true)), "both on").Panels.Single();
        Require(both.FrameConfiguration == "0H 0V" &&
                both.UserTextWrites.Keys.SequenceEqual(["CW_4.00_CLADDING_0A"]) &&
                both.UserTextDeletes.Contains("CW_4.02_CLADDING_2A"),
            "After H&V the outputs describe a single cell.");

        string live = File.ReadAllText(Path.Combine(RegressionPaths.RepositoryRoot, "src", "PanelCladdingEditor",
            "Infrastructure", "Rhino", "Live", "PanelCladding", "LivePanelCladdingClearService.cs"));
        int code = live.IndexOf("LivePanelFrameConfigCodes.WriteCode(document, proposed, panelPlan.FrameConfiguration)", StringComparison.Ordinal);
        int retain = live.IndexOf("LivePanelOutputSettings.Retain(document, original, proposed)", StringComparison.Ordinal);
        Require(code > 0 && retain > code, "The live clear codes CW_1.08 through the registry, then keeps outputs whose switch is off.");
        Console.WriteLine("[OK] CW_4 and CW_1.08 follow the PCauto switches and are refreshed from the cleared state");
    }

    private static void VerifyClearedPanelLoads(PanelCladdingKeyService keys, PanelCladdingClearPlanningService planner)
    {
        foreach (PanelCladdingClearOptions options in new[] { PanelCladdingClearOptions.Default, new PanelCladdingClearOptions(true, true) })
        {
            PanelCladdingClearPanelPlan plan = RequireData(planner.CreatePlan(
                [PanelOne()], options, PanelCladdingOutputSettings.Off), "load plan").Panels.Single();
            var cleared = new Dictionary<string, string>(PanelOne().UserText, StringComparer.Ordinal);
            foreach (string key in plan.UserTextDeletes)
            {
                cleared.Remove(key);
            }
            PanelCladdingKeySet keySet = RequireData(keys.Parse(cleared, 100d, 80d, 0.001d), "Parse cleared panel");
            int cells = options.Offsets ? 1 : 4;
            Require(keySet.Cells.Count == cells && !keySet.CladdingConfigured &&
                    keySet.Topology.MissingSegments.Count == 0 && keySet.Topology.MergeRuns.Count == 0 &&
                    keySet.FrameAssignments.Definitions.Count == 0,
                $"A cleared panel loads as an unconfigured {cells}-cell panel.");
            Require(options.Offsets
                    ? keySet.FrameConfigurationWarning.Length == 0
                    : keySet.FrameConfigurationWarning.StartsWith(PanelCladdingKeyService.FrameConfigMissingCode, StringComparison.Ordinal),
                "Without offsets there is nothing to warn about; with offsets kept, the editor notes the full lattice.");
        }
        Console.WriteLine("[OK] cleared panels load as unconfigured full-lattice panels without errors");
    }

    private static void VerifyDialog()
    {
        var dialog = new ClearOptionsDialog();
        var root = (FrameworkElement)dialog.Content;
        root.Measure(new Size(460, double.PositiveInfinity));
        int height = (int)Math.Ceiling(root.DesiredSize.Height);
        root.Arrange(new Rect(0, 0, 460, height));
        root.UpdateLayout();

        Require(dialog.UserDefinedValuesBox.IsChecked == true && dialog.UserDefinedValuesBox.IsEnabled &&
                dialog.OffsetsBox.IsChecked == false && dialog.LockNote.Visibility == Visibility.Collapsed &&
                dialog.Choice() == PanelCladdingClearOptions.Default,
            "The dialog opens with UD ticked and H&V unticked.");
        Require(Descendants<TextBlock>(root).Any(text => text.Text == PanelCladdingClearOptions.UserDefinedValuesTitle) &&
                Descendants<TextBlock>(root).Any(text => text.Text == PanelCladdingClearOptions.OffsetsTitle),
            "The dialog names both options.");

        dialog.UserDefinedValuesBox.IsChecked = false;
        dialog.OffsetsBox.IsChecked = true;
        Require(dialog.UserDefinedValuesBox.IsChecked == true && !dialog.UserDefinedValuesBox.IsEnabled &&
                dialog.LockNote.Visibility == Visibility.Visible &&
                dialog.LockNote.Text.Contains("PANEL_CLADDING_LOGIC_GRID_MISMATCH", StringComparison.Ordinal) &&
                dialog.Choice() == new PanelCladdingClearOptions(true, true),
            "Ticking H&V ticks and locks UD with an explanation.");
        root.UpdateLayout();
        string output = Path.Combine(RegressionPaths.Output("panel-cladding-clear"), "pcclear-dialog-hv.png");
        Render(root, height, output);

        dialog.OffsetsBox.IsChecked = false;
        Require(dialog.UserDefinedValuesBox.IsEnabled && dialog.UserDefinedValuesBox.IsChecked == true &&
                dialog.LockNote.Visibility == Visibility.Collapsed,
            "Unticking H&V unlocks UD again.");
        dialog.UserDefinedValuesBox.IsChecked = false;
        Require(dialog.Choice().IsEmpty, "Unticking both gives an empty choice.");
        Require(dialog.Options == PanelCladdingClearOptions.Default, "Without Clear the dialog keeps the defaults.");
        Console.WriteLine($"[OK] PCclear dialog: UD on, H&V off, H&V locks UD with a note ({output})");
    }

    private static void Render(FrameworkElement root, int height, string output)
    {
        root.Measure(new Size(460, double.PositiveInfinity));
        int rendered = Math.Max(height, (int)Math.Ceiling(root.DesiredSize.Height));
        root.Arrange(new Rect(0, 0, 460, rendered));
        root.UpdateLayout();
        var bitmap = new RenderTargetBitmap(460, rendered, 96d, 96d, PixelFormats.Pbgra32);
        bitmap.Render(root);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using (FileStream stream = File.Create(output))
        {
            encoder.Save(stream);
        }
        Require(new FileInfo(output).Length > 10_000, $"The off-screen dialog render is unexpectedly empty: {output}");
    }

    private static void VerifyAssemblyContract()
    {
        Assembly assembly = typeof(PanelCladdingClearPlanningService).Assembly;
        Type clearCommand = RequireType(assembly, "PanelCladdingEditor.UI.PanelCladdingClearCommand");
        Type editorCommand = RequireType(assembly, "PanelCladdingEditor.UI.PanelCladdingEditorCommand");
        Type bakeCommand = RequireType(assembly, "PanelCladdingEditor.UI.PanelCladdingBakeCommand");
        Type matchCommand = RequireType(assembly, "PanelCladdingEditor.UI.PanelCladdingMatchCommand");
        Require(clearCommand.GUID != Guid.Empty &&
                new[] { clearCommand.GUID, editorCommand.GUID, bakeCommand.GUID, matchCommand.GUID }.Distinct().Count() == 4,
            "All PanelCladdingEditor Rhino command GUIDs must be explicit and unique.");

        MethodInfo clear = typeof(ILivePanelCladdingClearService)
            .GetMethod(nameof(ILivePanelCladdingClearService.Clear)) ??
            throw new InvalidOperationException("Live clear contract is missing.");
        ParameterInfo[] parameters = clear.GetParameters();
        Require(parameters.Length == 3 &&
                parameters[0].ParameterType == typeof(string) &&
                parameters[1].ParameterType == typeof(IReadOnlyList<Guid>) &&
                parameters[2].ParameterType == typeof(PanelCladdingClearOptions),
            "Live clear takes a document path, the panel ids and the options.");

        string command = File.ReadAllText(Path.Combine(RegressionPaths.RepositoryRoot,
            "src", "PanelCladdingEditor", "UI", "PanelCladdingClearCommand.cs"));
        int selection = command.IndexOf("GetMultiple(", StringComparison.Ordinal);
        int dialog = command.IndexOf("new ClearOptionsDialog(PanelCladdingClearOptions.Default)", StringComparison.Ordinal);
        Require(selection > 0 && dialog > selection &&
                command.Contains("AddOptionToggle(\"UD\"", StringComparison.Ordinal) &&
                command.Contains("AddOptionToggle(\"HV\"", StringComparison.Ordinal) &&
                command.Contains("mode == RunMode.Scripted", StringComparison.Ordinal) &&
                command.Contains("if (options.IsEmpty)", StringComparison.Ordinal) &&
                command.Contains("return Result.Cancel;", StringComparison.Ordinal),
            "PCclear shows the dialog after selection, takes UD/HV options when scripted, and stops on cancel or nothing ticked.");

        string[] forbidden = { "MCP_Rhino", "ModelContextProtocol", "Microsoft.Extensions.Hosting" };
        Require(!assembly.GetReferencedAssemblies().Any(reference => forbidden.Any(token =>
                (reference.Name ?? string.Empty).Contains(token, StringComparison.OrdinalIgnoreCase))),
            "Clear capability introduced an MCP_Rhino or MCP SDK dependency.");
        Console.WriteLine("[OK] command, dialog, scripted options and live contract");
    }

    private static PanelCladdingClearPanelSnapshot PanelOne() => Snapshot(PanelOneId, new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [PanelCladdingKeyService.CladdingLogicKey] = "{\"0A\":\"GLS-001\"}",
        [PanelCladdingKeyService.FrameConfigBackupKey] = "1H 1V | delete H0:0",
        [PanelCladdingKeyService.FrameAssignmentsKey] = "{}",
        ["CW_9.01_CLADDING_LOGIC"] = "old",
        ["CW_2.10_MERGE_MASK"] = "old",
        ["Signature"] = "v1",
        ["Plane"] = "x",
        ["CW_4.00_CLADDING_TYPE"] = "old",
        ["CW_1.10_CLADDING_TYPE"] = "old",
        ["CW_4.00_CLADDING_0A"] = "GLS-001",
        ["CW_4.02_CLADDING_2A"] = "GLS-001",
        [PanelCladdingKeyService.FrameConfigKey] = "AA",
        ["CW_2.03_OFFSET_H0"] = "40.00000",
        ["CW_2.04_OFFSET_V0"] = "30.00000",
        ["CW_1.01_PID"] = "PID-ABC-N1-01-01",
        ["CW_1.02_CID"] = "CID-ABC-N1-01-01",
        ["CW_1.05_LOT"] = "01",
        ["CW_1.07_WALL_TYPE"] = "WT01",
        [PanelCladdingKeyService.UnitWidthKey] = "100.00000",
        [PanelCladdingKeyService.PlaneKey] = "{0,0,0};{1,0,0};{0,0,1}",
        [PanelCladdingKeyService.FrameTypeKey] = "T1",
        ["CW_1.10_CAD_TYPE"] = "keep",
        ["CW_2.10_FOO"] = "keep",
        ["CW_9.01_NOTE"] = "keep",
        ["CW_9.99_OFFSET_CUSTOM"] = "keep",
        ["UD_OFFSET_CUSTOM"] = "keep",
        ["CW_4.00_CLADDING_NOTE"] = "keep",
        ["Signatures"] = "keep",
        ["Custom"] = "keep"
    });

    private static PanelCladdingClearPanelSnapshot PanelTwo() => Snapshot(PanelTwoId, new Dictionary<string, string>
    {
        ["CW_2.03_OFFSET_H0"] = "25",
        ["CW_1.01_PID"] = "PID-ABC-N1-01-02",
        ["CW_4.00_CLADDING_0A"] = "GLS-001"
    });

    private static PanelCladdingClearPanelSnapshot Snapshot(Guid objectId, IReadOnlyDictionary<string, string> userText) =>
        new() { ObjectId = objectId, UserText = userText };

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (int index = 0; index < VisualTreeHelper.GetChildrenCount(root); index++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(root, index);
            if (child is T typed)
            {
                yield return typed;
            }
            foreach (T descendant in Descendants<T>(child))
            {
                yield return descendant;
            }
        }
    }

    private static Type RequireType(Assembly assembly, string name) =>
        assembly.GetType(name) ?? throw new InvalidOperationException($"Type is missing: {name}");

    private static T RequireData<T>(OperationResponse<T> response, string operation) =>
        response.Success && response.Data is not null
            ? response.Data
            : throw new InvalidOperationException($"{operation} failed: {response.Message}");

    private static void RequireFailure<T>(OperationResponse<T> response, string token) =>
        Require(!response.Success && response.Message.Contains(token, StringComparison.Ordinal),
            $"Expected failure containing {token}, got: {response.Message}");

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
