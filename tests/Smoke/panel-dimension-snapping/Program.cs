using PanelCladdingEditor.Application.Services.PanelCladding;
using PanelCladdingEditor.Contracts.Responses;
using PanelCladdingEditor.Domain.Models.PanelCladding;

namespace PanelDimensionSnappingSmoke;

internal static class Program
{
    private const string Width = "CW_2.01_UNIT_WIDTH";
    private const string Height = "CW_2.02_UNIT_HEIGHT";
    private const string Dimension = "CW_2.00_UNIT_DIMENSION";

    private static int Main()
    {
        VerifyConstants();
        VerifyInchValues();
        VerifyMetricValues();
        VerifyRefreshKeepsStoredValue();
        VerifySignatureGroupsNoise();
        VerifyPidWrites();
        Console.WriteLine("PASS: panel dimension snapping regression");
        return 0;
    }

    private static void VerifyConstants()
    {
        Require(PanelDimensionSnapping.StepInches == 1d / 32d && PanelDimensionSnapping.ThresholdInches == 0.001d,
            "The grid is 1/32 inch and the noise threshold is 0.001 inch.");
        Console.WriteLine("[OK] step 1/32 in, threshold 0.001 in");
    }

    private static void VerifyInchValues()
    {
        foreach ((double raw, double expected) in new[]
                 {
                     (106.4998779, 106.5), (120.00002, 120d), (59.99998, 60d), (106.53110, 106.53125),
                     (106.503, 106.503), (171.370370, 171.370370), (192.629630, 192.629630),
                     (93.458333, 93.458333), (291.751878, 291.751878), (106.5, 106.5), (0.0005, 0d)
                 })
        {
            double snapped = PanelDimensionSnapping.Snap(raw, 1d);
            Require(snapped == expected, $"{raw} snaps to {expected} in inches, got {snapped}.");
            Require(PanelDimensionSnapping.Snap(snapped, 1d) == snapped, $"Snapping {raw} twice changes nothing more.");
        }
        Require(PanelDimensionSnapping.Snap(106.4991, 1d) == 106.5 &&
                PanelDimensionSnapping.Snap(106.5009, 1d) == 106.5 &&
                PanelDimensionSnapping.Snap(106.5011, 1d) == 106.5011 &&
                PanelDimensionSnapping.Snap(106.4989, 1d) == 106.4989,
            "The threshold is 0.001 inch either side of the step.");
        Require(double.IsNaN(PanelDimensionSnapping.Snap(double.NaN, 1d)) &&
                PanelDimensionSnapping.Snap(106.4998779, 0d) == 106.4998779 &&
                PanelDimensionSnapping.Snap(106.4998779, double.NaN) == 106.4998779,
            "Values that cannot be converted are returned unchanged.");
        Console.WriteLine("[OK] inch values snap within 0.001 in of a 1/32 in step and nothing else");
    }

    private static void VerifyMetricValues()
    {
        double millimetresPerInch = PanelDimensionSnapping.ModelUnitsPerInch(1d);
        Require(millimetresPerInch == 25.4d, "A millimetre document has 25.4 model units per inch.");
        Require(PanelDimensionSnapping.ModelUnitsPerInch(25.4d) == 1d && PanelDimensionSnapping.ModelUnitsPerInch(0d) == 0d,
            "An inch document has one model unit per inch; an invalid scale gives zero.");
        foreach ((double rawInches, double expectedInches) in new[]
                 {
                     (106.4998779, 106.5), (120.00002, 120d), (59.99998, 60d), (106.53110, 106.53125),
                     (106.503, 106.503), (171.370370, 171.370370), (291.751878, 291.751878)
                 })
        {
            double snapped = PanelDimensionSnapping.Snap(rawInches * millimetresPerInch, millimetresPerInch);
            Require(Math.Abs(snapped - expectedInches * millimetresPerInch) < 1e-9,
                $"{rawInches} in as millimetres snaps to {expectedInches} in, got {snapped / millimetresPerInch} in.");
        }
        Console.WriteLine("[OK] millimetre values convert to inches, snap and convert back");
    }

    private static void VerifyRefreshKeepsStoredValue()
    {
        const double raw = 106.4998779;
        double snapped = PanelDimensionSnapping.Snap(raw, 1d);
        double snappedHeight = PanelDimensionSnapping.Snap(120.00002, 1d);
        var userText = new Dictionary<string, string>
        {
            [Width] = "106.50000", [Height] = "120.00000", [Dimension] = "106.50000x120.00000"
        };
        var desired = PanelCladdingAutoAttributeService.CreateValues(
            snapped, snappedHeight, 106.5 * 120 / 144d, userText);
        var changes = PanelCladdingAutoAttributeService.Changes(desired, userText);
        Require(!changes.ContainsKey(Width) && !changes.ContainsKey(Height) && !changes.ContainsKey(Dimension),
            "A stored 106.50000 x 120.00000 is not rewritten by a refresh that measured 106.4998779 x 120.00002.");

        var unsnapped = PanelCladdingAutoAttributeService.Changes(
            PanelCladdingAutoAttributeService.CreateValues(raw, 120.00002, 106.5 * 120 / 144d, userText), userText);
        Require(unsnapped.ContainsKey(Width), "Without snapping the noisy measurement would be written back.");

        var genuine = PanelCladdingAutoAttributeService.Changes(
            PanelCladdingAutoAttributeService.CreateValues(
                PanelDimensionSnapping.Snap(106.53110, 1d), snappedHeight, 106.53125 * 120 / 144d, userText),
            userText);
        Require(genuine[Width] == "106.53125" && genuine[Dimension] == "106.53125x120.00000",
            "A genuine change from 106 1/2 to 106 17/32 still goes through.");
        Console.WriteLine("[OK] a stored 106.50000 survives a refresh that measured 106.4998779; a real 1/32 in change is written");
    }

    private static void VerifySignatureGroupsNoise()
    {
        var keys = new PanelCladdingKeyService();
        var signatures = new PanelCladdingTypeSignatureService(keys);
        PanelCladdingTypeIdentity clean = Identity(signatures, keys, 120d, 59.99998, 25.4);
        PanelCladdingTypeIdentity noisy = Identity(signatures, keys, 120.00002, 60d, 25.4);
        Require(clean.FullDigest == noisy.FullDigest && clean.CanonicalPayload == noisy.CanonicalPayload &&
                clean.TypeCode == noisy.TypeCode,
            "Panels of 120 x 59.99998 and 120.00002 x 60 get the same type signature.");

        PanelCladdingTypeIdentity real = Identity(signatures, keys, 120.03125, 60d, 25.4);
        Require(real.FullDigest != clean.FullDigest, "A real 1/32 inch difference gives another signature.");
        PanelCladdingTypeIdentity offGrid = Identity(signatures, keys, 120.0015, 60d, 25.4);
        Require(offGrid.FullDigest != clean.FullDigest, "A deliberate off-grid size gives another signature.");

        PanelCladdingTypeIdentity metricClean = Identity(signatures, keys, 120d * 25.4, 60d * 25.4, 1d);
        PanelCladdingTypeIdentity metricNoisy = Identity(signatures, keys, 120.00002 * 25.4, 59.99998 * 25.4, 1d);
        Require(metricClean.FullDigest == metricNoisy.FullDigest, "The same holds in a millimetre document.");
        Console.WriteLine("[OK] panels that differ only by modelling noise share one type signature");
    }

    private static void VerifyPidWrites()
    {
        var setup = new PanelCladdingPidSetupService();
        var planner = new PanelCladdingPidPlanningService();
        PanelCladdingPidPanel panel = Rect(106.4998779, 120.00002);
        PanelCladdingPidAssignment assignment = Required(planner.CreatePlan(
            new("ABC", [panel.ObjectId], panel.ObjectId, panel.ObjectId), [panel], .00001, Math.PI / 180)).Panels.Single();
        IReadOnlyDictionary<string, string> writes = Required(setup.CreateWrites(assignment, panel, 1d));
        Require(writes[Width] == "106.50000" && writes[Height] == "120.00000" &&
                writes[Dimension] == "106.50000x120.00000",
            "PCpid writes the snapped width, height and dimension.");
        Console.WriteLine("[OK] PCpid writes snapped dimensions");
    }

    private static PanelCladdingTypeIdentity Identity(
        PanelCladdingTypeSignatureService signatures, PanelCladdingKeyService keys,
        double width, double height, double scaleToMillimeters)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [PanelCladdingKeyService.GetCellKey(0, "A")] = "GL-01"
        };
        PanelCladdingKeySet keySet = Required(keys.CreateKeySet([], [], values, width, height, 0.001d));
        var layout = new PanelCladdingLayout
        {
            ObjectId = Guid.Parse("A8200000-0000-0000-0000-000000000401"),
            DocumentRuntimeSerialNumber = 1,
            DocumentPath = "C:/test/panel-dimension-snapping.3dm",
            ObjectName = "ABC-SNAP",
            LayerFullPath = "01_CW Panels::WT-01",
            SystemCode = string.Empty,
            GeometryFingerprint = "dimension-snapping-fixture",
            GeometryClass = PanelGeometryClass.Planar,
            GeometryDiagnostic = "Planar fixture.",
            Width = width,
            Height = height,
            ModelTolerance = 0.001d,
            ModelUnitScaleToMillimeters = scaleToMillimeters,
            HorizontalOffsets = keySet.HorizontalOffsets,
            VerticalOffsets = keySet.VerticalOffsets,
            Cells = keySet.Cells,
            Topology = new PanelCladdingTopologyState()
        };
        return Required(signatures.Create(layout, values, "WT-01"));
    }

    private static PanelCladdingPidPanel Rect(double width, double height) =>
        new(Guid.NewGuid(), new PanelPoint3(0, -1, 0),
            [new(0, 0, 0), new(width, 0, 0), new(width, 0, height), new(0, 0, height)],
            new Dictionary<string, string>());

    private static T Required<T>(OperationResponse<T> response) =>
        response.Success && response.Data is not null
            ? response.Data
            : throw new InvalidOperationException(response.Message);

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
