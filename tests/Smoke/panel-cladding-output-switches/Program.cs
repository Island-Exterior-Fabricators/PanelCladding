using System.IO;
using System.Windows;
using System.Windows.Controls;
using PanelCladdingEditor.Application.Services.PanelCladding;
using PanelCladdingEditor.UI;

namespace PanelCladdingOutputSwitchesSmoke;

internal static class Program
{
    private const string Code = "CW_1.08_FRAME_CONFIG";
    private const string Cell = "CW_4.00_CLADDING_0A";
    private const string OtherCell = "CW_4.01_CLADDING_1B";

    [STAThread]
    private static void Main()
    {
        VerifyDefaultsAndKeys();
        VerifyRetention();
        VerifyIndependentSwitches();
        VerifyDialog();
        VerifyLiveContracts();
        Console.WriteLine("PASS: panel cladding output switches regression");
    }

    private static void VerifyDefaultsAndKeys()
    {
        PanelCladdingOutputSettings absent = PanelCladdingOutputSettings.Parse(null, null);
        Require(absent == PanelCladdingOutputSettings.Off && !absent.NamingConventionSync && !absent.CladdingCellKeys,
            "A model without a saved choice has both output switches off.");
        Require(PanelCladdingOutputSettings.Parse(" ON ", "on") == new PanelCladdingOutputSettings(true, true) &&
                PanelCladdingOutputSettings.Parse("off", "yes") == PanelCladdingOutputSettings.Off,
            "Only the value 'on' turns a switch on.");
        Require(PanelCladdingOutputSettings.Serialize(true) == "on" && PanelCladdingOutputSettings.Serialize(false) == "off",
            "Switches are stored as on/off.");
        Require(PanelCladdingOutputSettings.NamingConventionSyncDocumentKey == "PanelCladdingEditor.NamingConventionSync" &&
                PanelCladdingOutputSettings.CladdingCellKeysDocumentKey == "PanelCladdingEditor.CladdingCellKeys" &&
                PanelCladdingOutputSettings.NamingConventionSyncDocumentKey != PanelCladdingAutoAttributeSettings.DocumentKey,
            "The switches are separate document strings, not tokens of the auto-attribute setting.");
        foreach (string key in new[] { Code, "cw_1.08_frame_config", Cell, OtherCell, "cw_4.12_cladding_12AB" })
        {
            Require(!PanelCladdingOutputSettings.Off.Allows(key), $"{key} is written while its switch is off.");
        }
        foreach (string key in new[]
                 {
                     PanelCladdingKeyService.FrameConfigBackupKey, PanelCladdingKeyService.CladdingLogicKey,
                     PanelCladdingKeyService.FrameAssignmentsKey, "CW_1.02_CID", "CW_2.03_OFFSET_H0", "CW_1.09_FRAME_TYPE",
                     "CW_4.00_CLADDING_TYPE", "CW_4.00_CLADDING_SIGNATURE", "CW_2.00_CLADDING_0A", "CW_1.08_FRAME_CONFIG_NOTE"
                 })
        {
            Require(PanelCladdingOutputSettings.Off.Allows(key), $"{key} is not an output key but was blocked.");
        }
        Console.WriteLine("[OK] both output switches are off without a saved choice and gate only CW_1.08 and CW_4.<cc>_CLADDING_<c><R>");
    }

    private static void VerifyRetention()
    {
        var original = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [Code] = "G",
            [Cell] = "OLD-MAT",
            [OtherCell] = "KEEP",
            ["CW_2.03_OFFSET_H0"] = "40"
        };
        var proposed = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [Code] = "B",
            [Cell] = "NEW-MAT",
            ["CW_4.02_CLADDING_2A"] = "ADDED",
            ["CW_2.03_OFFSET_H0"] = "45",
            [PanelCladdingKeyService.CladdingLogicKey] = "{\"0A\":\"NEW-MAT\"}"
        };
        PanelOutputKeyRetention off = PanelCladdingOutputSettings.Off.Retain(original, proposed);
        Dictionary<string, string> applied = Apply(proposed, off);
        Require(applied[Code] == "G" && applied[Cell] == "OLD-MAT" && applied[OtherCell] == "KEEP" &&
                !applied.ContainsKey("CW_4.02_CLADDING_2A"),
            "With both switches off, existing output values must stay exactly as they were and none may be added or deleted.");
        Require(applied["CW_2.03_OFFSET_H0"] == "45" && applied[PanelCladdingKeyService.CladdingLogicKey] == "{\"0A\":\"NEW-MAT\"}",
            "Retention must leave every other write alone.");

        PanelOutputKeyRetention on = new PanelCladdingOutputSettings(true, true).Retain(original, proposed);
        Require(on.IsEmpty, "With both switches on, writers write the output keys as before.");

        PanelOutputKeyRetention unchanged = PanelCladdingOutputSettings.Off.Retain(original, original);
        Require(unchanged.IsEmpty, "An unchanged panel needs no retention.");
        Console.WriteLine("[OK] switches off: CW_1.08 and CW_4 values are neither written, added nor deleted; other keys pass through");
    }

    private static void VerifyIndependentSwitches()
    {
        var original = new Dictionary<string, string>(StringComparer.Ordinal) { [Code] = "G", [Cell] = "OLD" };
        var proposed = new Dictionary<string, string>(StringComparer.Ordinal) { [Code] = "B", [Cell] = "NEW" };

        Dictionary<string, string> cellsOnly = Apply(proposed, new PanelCladdingOutputSettings(false, true).Retain(original, proposed));
        Require(cellsOnly[Code] == "G" && cellsOnly[Cell] == "NEW",
            "Cladding cell keys on with naming off writes CW_4 only.");

        Dictionary<string, string> namingOnly = Apply(proposed, new PanelCladdingOutputSettings(true, false).Retain(original, proposed));
        Require(namingOnly[Code] == "B" && namingOnly[Cell] == "OLD",
            "Naming on with cladding cell keys off writes CW_1.08 only.");
        Console.WriteLine("[OK] the two switches are independent");
    }

    private static void VerifyDialog()
    {
        var fresh = new AutoAttributesDialog(PanelCladdingAutoAttributeSettings.Default, PanelCladdingOutputSettings.Off);
        Require(fresh.NamingConventionSyncBox.IsChecked == false && fresh.CladdingCellKeysBox.IsChecked == false &&
                fresh.OutputChoice() == PanelCladdingOutputSettings.Off && fresh.Outputs == PanelCladdingOutputSettings.Off,
            "PCauto shows both output switches unticked in a model without a saved choice.");

        var prompts = new List<(string Title, string Warning)>();
        bool answer = false;
        fresh.ConfirmTakeOver = (title, warning) =>
        {
            prompts.Add((title, warning));
            return answer;
        };
        fresh.NamingConventionSyncBox.IsChecked = true;
        Require(prompts.Count == 1 && fresh.NamingConventionSyncBox.IsChecked == false,
            "Cancelling the take-over warning leaves naming convention sync off.");
        Require(prompts[0].Title == PanelCladdingOutputSettings.NamingConventionSyncTitle &&
                prompts[0].Warning.Contains(Code, StringComparison.Ordinal) &&
                prompts[0].Warning.Contains("Naming Convention.xlsx", StringComparison.Ordinal),
            "The naming warning names CW_1.08_FRAME_CONFIG and the naming convention sheet.");

        answer = true;
        fresh.CladdingCellKeysBox.IsChecked = true;
        Require(prompts.Count == 2 && fresh.CladdingCellKeysBox.IsChecked == true &&
                prompts[1].Title == PanelCladdingOutputSettings.CladdingCellKeysTitle &&
                prompts[1].Warning.Contains("CW_4.<cc>_CLADDING_<c><R>", StringComparison.Ordinal) &&
                prompts[1].Warning.Contains(PanelCladdingKeyService.CladdingLogicKey, StringComparison.Ordinal),
            "Confirming the cladding cell keys warning turns that switch on.");
        Require(fresh.OutputChoice() == new PanelCladdingOutputSettings(false, true),
            "The choice reflects only the confirmed switch.");

        var stored = new AutoAttributesDialog(PanelCladdingAutoAttributeSettings.Default, new PanelCladdingOutputSettings(true, false));
        var storedPrompts = 0;
        stored.ConfirmTakeOver = (_, _) =>
        {
            storedPrompts++;
            return false;
        };
        Require(stored.NamingConventionSyncBox.IsChecked == true, "A saved on switch opens ticked.");
        stored.NamingConventionSyncBox.IsChecked = false;
        stored.NamingConventionSyncBox.IsChecked = true;
        Require(storedPrompts == 0 && stored.NamingConventionSyncBox.IsChecked == true,
            "A switch that was already on is not confirmed again.");

        var root = (FrameworkElement)fresh.Content;
        root.Measure(new Size(460, double.PositiveInfinity));
        root.Arrange(new Rect(0, 0, 460, root.DesiredSize.Height));
        Require(Descendants<CheckBox>(root).Count() == 8,
            "PCauto lists the six auto keys and the two output switches.");
        Console.WriteLine("[OK] PCauto shows both switches off by default and turns one on only after its warning is confirmed");
    }

    private static void VerifyLiveContracts()
    {
        string live = Path.Combine(RegressionPaths.RepositoryRoot, "src", "PanelCladdingEditor", "Infrastructure", "Rhino", "Live", "PanelCladding");
        string format = File.ReadAllText(Path.Combine(live, "LivePanelNamingFormat.cs"));
        string codes = File.ReadAllText(Path.Combine(live, "LivePanelFrameConfigCodes.cs"));
        string sync = File.ReadAllText(Path.Combine(live, "LivePanelNamingConventionSync.cs"));
        string identity = File.ReadAllText(Path.Combine(live, "LivePanelCladdingCidService.cs"));
        string clear = File.ReadAllText(Path.Combine(live, "LivePanelCladdingClearService.cs"));
        Require(!format.Contains("Workbook", StringComparison.Ordinal) && !format.Contains("File.", StringComparison.Ordinal),
            "The PNL format must come from the document mirror, never from the sheet.");
        Require(!codes.Contains("Sheet", StringComparison.Ordinal) && !codes.Contains("Workbook", StringComparison.Ordinal),
            "The frame-config code registry must be built from the model only.");
        Require(codes.Contains("LivePanelOutputSettings.Read(document).NamingConventionSync", StringComparison.Ordinal),
            "CW_1.08 is written only with naming convention sync on.");
        int gate = sync.IndexOf("LivePanelOutputSettings.Read(document).NamingConventionSync", StringComparison.Ordinal);
        int firstRead = sync.IndexOf("Workbook.Read(", StringComparison.Ordinal);
        int mainModel = sync.IndexOf("IsMainModelPath(modelPath)", StringComparison.Ordinal);
        Require(gate >= 0 && firstRead > gate && mainModel >= 0 && mainModel < firstRead,
            "The sheet is read and written only with the switch on and only for the main model.");
        Require(!sync.Contains("registry.Register(", StringComparison.Ordinal),
            "Sheet rows must never change the model's codes.");
        Require(identity.Contains("LivePanelOutputSettings.Retain(document, original, attributes)", StringComparison.Ordinal) &&
                clear.Contains("LivePanelOutputSettings.Retain(document, original, proposed)", StringComparison.Ordinal),
            "Every panel write keeps output keys as they were while their switch is off.");
        Console.WriteLine("[OK] no sheet reads for format or codes; sync gated to the switch and the main model; panel writes retain output keys");
    }

    private static Dictionary<string, string> Apply(IReadOnlyDictionary<string, string> proposed, PanelOutputKeyRetention retention)
    {
        var result = new Dictionary<string, string>(proposed, StringComparer.Ordinal);
        foreach (string key in retention.Deletes) result.Remove(key);
        foreach ((string key, string value) in retention.Writes) result[key] = value;
        return result;
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (int index = 0; index < System.Windows.Media.VisualTreeHelper.GetChildrenCount(root); index++)
        {
            DependencyObject child = System.Windows.Media.VisualTreeHelper.GetChild(root, index);
            if (child is T typed) yield return typed;
            foreach (T descendant in Descendants<T>(child)) yield return descendant;
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
