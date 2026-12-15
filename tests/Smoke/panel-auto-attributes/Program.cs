using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PanelCladdingEditor.Application.Services.PanelCladding;
using PanelCladdingEditor.UI;

namespace PanelAutoAttributesSmoke;

internal static class Program
{
    private const double SquareInchesPerSquareFoot = 144d;
    private const double SquareMillimetresPerSquareFoot = 304.8d * 304.8d;
    private const string Width = "CW_2.01_UNIT_WIDTH";
    private const string Area = "CW_2.07_UNIT_AREA";
    private const string Weight = "CW_6.02_UNIT_WEIGHT";
    private const string Plane = "UD_PLANE";

    [STAThread]
    private static void Main()
    {
        VerifyUserExample();
        VerifyPsf();
        VerifyChanges();
        VerifyInputKeys();
        VerifySettings();
        VerifySettingsFilter();
        VerifyDialog();
        Console.WriteLine("PASS: panel auto attribute regression");
    }

    private static void VerifySettings()
    {
        Require(PanelCladdingAutoAttributeSettings.DocumentKey == "PanelCladdingEditor.AutoAttributesOff",
            "The settings live in the document string PanelCladdingEditor.AutoAttributesOff.");
        Require(PanelCladdingAutoAttributeSettings.ToggleableKeys.SequenceEqual(new[]
                {
                    "CW_2.00_UNIT_DIMENSION", Width, "CW_2.02_UNIT_HEIGHT", Area, Weight
                }) &&
                PanelCladdingAutoAttributeSettings.AlwaysOnKeys.SequenceEqual(new[] { Plane }),
            "The five size, area and weight keys can be switched off; UD_PLANE cannot.");

        string[] toggleable = PanelCladdingAutoAttributeSettings.ToggleableKeys.ToArray();
        foreach (string? text in new[] { null, "", " " })
        {
            var settings = PanelCladdingAutoAttributeSettings.Parse(text);
            Require(!settings.AllEnabled && settings.DisabledKeys.SequenceEqual(toggleable) &&
                    toggleable.All(key => !settings.IsEnabled(key)) && settings.IsEnabled(Plane) &&
                    settings.Serialize() == string.Join("; ", toggleable),
                $"'{text}' means no saved choice: every switchable key is off and UD_PLANE stays on.");
        }
        Require(PanelCladdingAutoAttributeSettings.Default.Serialize() == string.Join("; ", toggleable) &&
                PanelCladdingAutoAttributeSettings.Default.Describe() == "off: " + string.Join(", ", toggleable),
            "The default settings switch off every switchable key.");
        var defaultValues = PanelCladdingAutoAttributeService.CreateValues(
            90, 305, 190.625, new Dictionary<string, string> { ["CW_6.01_PSF"] = "85" });
        var defaultFiltered = PanelCladdingAutoAttributeSettings.Default.Filter(
            new Dictionary<string, string>(defaultValues) { [Plane] = "{0,0,0};{1,0,0};{0,0,1}" });
        Require(defaultFiltered.Keys.SequenceEqual(new[] { Plane }),
            "Without a saved choice the refresh writes only UD_PLANE: " + string.Join(", ", defaultFiltered.Keys));
        Require(PanelCladdingAutoAttributeSettings.Parse(PanelCladdingAutoAttributeSettings.Default.Serialize()).Serialize() ==
                PanelCladdingAutoAttributeSettings.Default.Serialize() &&
                PanelCladdingAutoAttributeSettings.FromEnabled(Array.Empty<string>()).Serialize() ==
                PanelCladdingAutoAttributeSettings.Default.Serialize(),
            "Choosing nothing in PCauto serializes like the default, so the command writes nothing.");

        foreach (string text in new[] { "none", " NONE ", "UD_PLANE", "AUTO_panel; CW_1.01_PID" })
        {
            var settings = PanelCladdingAutoAttributeSettings.Parse(text);
            Require(settings.AllEnabled && settings.Serialize() == "none" &&
                    PanelCladdingAutoAttributeService.Keys.All(settings.IsEnabled),
                $"'{text}' is a saved choice with every auto attribute on.");
        }
        Require(PanelCladdingAutoAttributeSettings.AllOn.Serialize() == "none" &&
                PanelCladdingAutoAttributeSettings.Parse(PanelCladdingAutoAttributeSettings.AllOn.Serialize()).AllEnabled,
            "Every key on is saved as 'none' so it does not fall back to the default.");

        var parsed = PanelCladdingAutoAttributeSettings.Parse(" cw_6.02_unit_weight ;UD_PLANE, CW_2.07_UNIT_AREA;Unknown ");
        Require(parsed.DisabledKeys.SequenceEqual(new[] { Area, Weight }) &&
                parsed.Serialize() == "CW_2.07_UNIT_AREA; CW_6.02_UNIT_WEIGHT" &&
                !parsed.IsEnabled(Area) && !parsed.IsEnabled("cw_6.02_unit_weight") &&
                parsed.IsEnabled(Width) && parsed.IsEnabled(Plane) && parsed.IsAlwaysOn("ud_plane"),
            "Parsing ignores case, unknown keys and UD_PLANE, and serializes in key order: " + parsed.Serialize());
        Require(PanelCladdingAutoAttributeSettings.Parse(Weight).Serialize() == Weight &&
                PanelCladdingAutoAttributeSettings.Parse(Weight).IsEnabled(Width),
            "A stored partial list is honoured, not replaced by the default.");
        Require(PanelCladdingAutoAttributeSettings.Parse(parsed.Serialize()).Serialize() == parsed.Serialize(),
            "Serialized settings parse back unchanged.");

        var fromEnabled = PanelCladdingAutoAttributeSettings.FromEnabled(new[] { "CW_2.00_UNIT_DIMENSION", "cw_2.01_unit_width", "CW_2.02_UNIT_HEIGHT", Plane });
        Require(fromEnabled.Serialize() == "CW_2.07_UNIT_AREA; CW_6.02_UNIT_WEIGHT" &&
                fromEnabled.Describe() == "off: CW_2.07_UNIT_AREA, CW_6.02_UNIT_WEIGHT" &&
                PanelCladdingAutoAttributeSettings.AllOn.Describe() == "all auto attributes are on",
            "Keys left out of the enabled list are switched off.");
        Console.WriteLine("[OK] PanelCladdingEditor.AutoAttributesOff lists switched-off keys; absent means every switchable key is off; 'none' means all on; UD_PLANE stays on");
    }

    private static void VerifySettingsFilter()
    {
        var desired = PanelCladdingAutoAttributeService.CreateValues(
            90, 305, 190.625, new Dictionary<string, string> { ["CW_6.01_PSF"] = "85" });
        var withPlane = new Dictionary<string, string>(desired) { [Plane] = "{0,0,0};{1,0,0};{0,0,1}" };
        var settings = PanelCladdingAutoAttributeSettings.Parse("CW_2.07_UNIT_AREA; CW_6.02_UNIT_WEIGHT");
        var filtered = settings.Filter(withPlane);
        Require(filtered.Count == 4 && !filtered.ContainsKey(Area) && !filtered.ContainsKey(Weight) &&
                filtered.ContainsKey(Plane) && filtered[Width] == "90.00000",
            "The filter drops switched-off keys and keeps UD_PLANE.");

        var handFilled = new Dictionary<string, string>(withPlane)
        {
            [Width] = "89.00000", [Area] = "200 sqf", [Weight] = "by hand"
        };
        var changes = PanelCladdingAutoAttributeService.Changes(filtered, handFilled);
        Require(changes.Keys.SequenceEqual(new[] { Width }),
            "Switched-off keys keep their stored text while the others still refresh: " + string.Join(", ", changes.Keys));
        Require(PanelCladdingAutoAttributeSettings.AllOn.Filter(withPlane).Count == withPlane.Count,
            "With every key on the filter keeps all six values.");
        Console.WriteLine("[OK] switched-off keys are never written; the other keys and UD_PLANE still refresh");
    }

    private static void VerifyDialog()
    {
        var dialog = new AutoAttributesDialog(PanelCladdingAutoAttributeSettings.Parse(Weight));
        var root = (FrameworkElement)dialog.Content;
        root.Measure(new Size(460, double.PositiveInfinity));
        int height = (int)Math.Ceiling(root.DesiredSize.Height);
        root.Arrange(new Rect(0, 0, 460, height));
        root.UpdateLayout();

        CheckBox[] boxes = Descendants<CheckBox>(root).Where(box => dialog.KeyBoxes.Values.Contains(box) || !box.IsEnabled).ToArray();
        Require(boxes.Length == 6, $"The dialog lists the six auto keys ({boxes.Length}).");
        CheckBox plane = boxes.Single(box => !box.IsEnabled);
        Require(plane.IsChecked == true && Descendants<TextBlock>(plane).Any(text => text.Text == Plane),
            "UD_PLANE is shown ticked and cannot be changed.");
        Require(dialog.KeyBoxes.Count == 5 && dialog.KeyBoxes[Weight].IsChecked == false &&
                dialog.KeyBoxes.Where(item => item.Key != Weight).All(item => item.Value.IsChecked == true),
            "The boxes show the stored settings.");
        Require(dialog.Settings.Serialize() == Weight, "Without Save the dialog keeps the stored settings.");

        dialog.KeyBoxes[Weight].IsChecked = true;
        dialog.KeyBoxes[Area].IsChecked = false;
        Require(dialog.Choice().Serialize() == Area, "Ticking weight and unticking area gives: " + dialog.Choice().Serialize());
        dialog.KeyBoxes[Area].IsChecked = true;
        Require(dialog.Choice().Serialize() == "none", "Ticking every box gives: " + dialog.Choice().Serialize());

        var fresh = new AutoAttributesDialog(PanelCladdingAutoAttributeSettings.Parse(null));
        Require(fresh.KeyBoxes.Count == 5 && fresh.KeyBoxes.All(item => item.Value.IsChecked == false) &&
                fresh.Choice().Serialize() == PanelCladdingAutoAttributeSettings.Default.Serialize(),
            "A model without a saved choice opens with every switch unticked, and confirming changes nothing.");

        string output = Path.Combine(RegressionPaths.Output("panel-auto-attributes"), "pcauto-dialog.png");
        var bitmap = new RenderTargetBitmap(460, height, 96d, 96d, PixelFormats.Pbgra32);
        bitmap.Render(root);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using (FileStream stream = File.Create(output))
        {
            encoder.Save(stream);
        }
        Require(new FileInfo(output).Length > 10_000, $"The off-screen dialog render is unexpectedly empty: {output}");
        Console.WriteLine($"[OK] PCauto dialog lists five switches and a locked UD_PLANE ({460}x{height} render)");
    }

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

    private static void VerifyUserExample()
    {
        var values = PanelCladdingAutoAttributeService.CreateValues(
            90, 305, 90 * 305 / SquareInchesPerSquareFoot, new Dictionary<string, string> { ["CW_6.01_PSF"] = "85" });
        Require(values.Count == 5 &&
                values["CW_2.00_UNIT_DIMENSION"] == "90.00000x305.00000" &&
                values["CW_2.01_UNIT_WIDTH"] == "90.00000" &&
                values["CW_2.02_UNIT_HEIGHT"] == "305.00000" &&
                values["CW_2.07_UNIT_AREA"] == "190.625 sqf" &&
                values["CW_6.02_UNIT_WEIGHT"] == "16203.125",
            "The 90 x 305 in, PSF 85 panel gives the user's five values: " + string.Join("; ", values));

        var metric = PanelCladdingAutoAttributeService.CreateValues(
            2286, 7747, 2286d * 7747d / SquareMillimetresPerSquareFoot, new Dictionary<string, string> { ["cw_6.01_psf"] = "85 psf" });
        Require(metric["CW_2.00_UNIT_DIMENSION"] == "2286.00000x7747.00000" &&
                metric["CW_2.07_UNIT_AREA"] == "190.625 sqf" && metric["CW_6.02_UNIT_WEIGHT"] == "16203.125",
            "Millimetre dimensions stay in model units; area converts to square feet.");

        var rounded = PanelCladdingAutoAttributeService.CreateValues(
            90, 305, 190.6254, new Dictionary<string, string> { ["CW_6.01_PSF"] = "12.5" });
        Require(rounded["CW_2.07_UNIT_AREA"] == "190.625 sqf" && rounded["CW_6.02_UNIT_WEIGHT"] == "2382.818",
            "Area and weight use three decimals; weight multiplies the unrounded area.");
        Console.WriteLine("[OK] 90x305 in, PSF 85 -> 90.00000x305.00000, 190.625 sqf, 16203.125 (mm models convert the area)");
    }

    private static void VerifyPsf()
    {
        foreach ((string text, double expected) in new[] { ("85", 85d), (" 85 psf", 85d), ("12.5PSF", 12.5d), (".5", 0.5d), ("0", 0d) })
        {
            Require(PanelCladdingAutoAttributeService.TryParsePsf(text, out double psf) && psf == expected, $"PSF '{text}' parses as {expected}.");
        }
        foreach (string? text in new[] { null, "", " ", "TBD", "psf 85", "-" })
        {
            Require(!PanelCladdingAutoAttributeService.TryParsePsf(text, out _), $"PSF '{text}' is not available.");
        }
        foreach (var userText in new[]
                 {
                     new Dictionary<string, string>(),
                     new Dictionary<string, string> { ["CW_6.01_PSF"] = " " },
                     new Dictionary<string, string> { ["CW_6.01_PSF"] = "TBD" }
                 })
        {
            Require(PanelCladdingAutoAttributeService.CreateValues(90, 305, 190.625, userText)["CW_6.02_UNIT_WEIGHT"] == " ",
                "Without a numeric CW_6.01 the weight is the persisted blank.");
        }
        Console.WriteLine("[OK] PSF is the leading number of CW_6.01; otherwise the weight is blank");
    }

    private static void VerifyChanges()
    {
        var desired = PanelCladdingAutoAttributeService.CreateValues(
            90, 305, 190.625, new Dictionary<string, string> { ["CW_6.01_PSF"] = "85" });
        var current = new Dictionary<string, string>(desired) { ["CW_6.01_PSF"] = "85", ["AUTO_panel"] = "1" };
        Require(PanelCladdingAutoAttributeService.Changes(desired, current).Count == 0, "An up-to-date panel is not modified.");

        var stale = new Dictionary<string, string>(current)
        {
            ["CW_2.01_UNIT_WIDTH"] = "89.00000", ["CW_6.02_UNIT_WEIGHT"] = " "
        };
        stale.Remove("CW_2.07_UNIT_AREA");
        var changes = PanelCladdingAutoAttributeService.Changes(desired, stale);
        Require(changes.Count == 3 && changes["CW_2.01_UNIT_WIDTH"] == "90.00000" &&
                changes["CW_2.07_UNIT_AREA"] == "190.625 sqf" && changes["CW_6.02_UNIT_WEIGHT"] == "16203.125",
            "Only stale or missing values change.");

        var variant = new Dictionary<string, string>(current);
        variant.Remove("CW_2.02_UNIT_HEIGHT");
        variant["cw_2.02_unit_height"] = "305.00000";
        Require(PanelCladdingAutoAttributeService.Changes(desired, variant).Keys.SequenceEqual(new[] { "CW_2.02_UNIT_HEIGHT" }),
            "A case variant is rewritten under the canonical key.");

        var blank = PanelCladdingAutoAttributeService.CreateValues(90, 305, 190.625, new Dictionary<string, string>());
        var noWeight = new Dictionary<string, string>(blank);
        noWeight.Remove("CW_6.02_UNIT_WEIGHT");
        Require(PanelCladdingAutoAttributeService.Changes(blank, noWeight).Count == 0 &&
                PanelCladdingAutoAttributeService.Changes(blank, new Dictionary<string, string>(blank) { ["CW_6.02_UNIT_WEIGHT"] = "" }).Count == 0,
            "A missing or blank weight already satisfies a blank weight.");
        Require(PanelCladdingAutoAttributeService.Changes(blank, new Dictionary<string, string>(blank) { ["CW_6.02_UNIT_WEIGHT"] = "16203.125" })
                    ["CW_6.02_UNIT_WEIGHT"] == " ",
            "Removing the PSF blanks a stale weight.");
        Console.WriteLine("[OK] only stale values are written; case variants collapse; blank weight is not re-written");
    }

    private static void VerifyInputKeys()
    {
        Require(new[] { "CW_6.01_PSF", "cw_6.02_unit_weight", "CW_2.00_UNIT_DIMENSION", "CW_2.07_UNIT_AREA" }
                    .All(PanelCladdingAutoAttributeService.IsInputKey) &&
                !new[] { "AUTO_panel", "CW_1.01_PID", "CW_2.03_OFFSET_H0" }.Any(PanelCladdingAutoAttributeService.IsInputKey),
            "PSF and the refreshed keys re-queue a panel; other keys do not.");
        Console.WriteLine("[OK] attribute edits re-queue a panel only for CW_6.01 and the refreshed keys");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
