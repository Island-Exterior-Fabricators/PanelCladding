using PanelCladdingEditor.Application.Services.PanelCladding;
using PanelCladdingEditor.Contracts.Responses;
using PanelCladdingEditor.Domain.Models.PanelCladding;

namespace PanelCladdingUdKeysSmoke;

internal static class Program
{
    private const string Config = "1H 1V | delete A1";
    private const string Logic = "{\"0A\":\"AL-01\",\"0B\":\"0A\",\"1A\":\"0A\",\"1B\":\"0A\"}";
    private const string MaskPayload = "AQEBAAEAAgACAAc=";

    private static readonly string[] ExpectedDeprecatedKeys =
    [
        "CW_9.01_CLADDING_LOGIC", "CW_9.02_FRAME_CONFIG", "CW_2.09_FRAME_ASSIGNMENTS",
        "CW_2.10_MERGE_MASK", "CW_2.11_HIDE_MASK", "CW_2.12_DELETE_MASK",
        "CW_2.13_CLADDING_LOGIC", "CW_1.03_CLADDING_CELLS",
        "CW_2.14_CLADDING_TYPE", "CW_2.13_CLADDING_TYPE", "CW_1.10_CLADDING_TYPE", "CW_4.00_CLADDING_TYPE",
        "CW_4.00_CLADDING_SIGNATURE", "Signature", "CW_1.5D_FRAME TYPOLOGY",
        "Plane", "Config", "AUTO_panel"
    ];

    private static void Main()
    {
        VerifyKeyNames();
        VerifyDeprecatedKeyList();
        VerifyDeprecatedOnlyPanelLoadsAsUnconfigured();
        VerifyCodeWithoutConfigurationFallsBack();
        VerifyUnreadableConfigurationFallsBack();
        VerifyCurrentConfigurationIsRead();
        VerifyDeprecatedKeysOutsideTopologyPersistence();
        Console.WriteLine("PASS: panel cladding UD_ key regression");
    }

    private static void VerifyKeyNames()
    {
        Require(PanelCladdingKeyService.CladdingLogicKey == "UD_CLADDING_LOGIC" &&
                PanelCladdingKeyService.FrameConfigBackupKey == "UD_FRAME_CONFIG" &&
                PanelCladdingKeyService.FrameAssignmentsKey == "UD_FRAME_ASSIGNMENTS",
            "The plug-in reads and writes UD_CLADDING_LOGIC, UD_FRAME_CONFIG and UD_FRAME_ASSIGNMENTS.");
        IReadOnlyDictionary<string, string> writes = Required(new PanelCladdingKeyService().EncodeFrameConfigurationUserText(
            new PanelCladdingTopologyState { MissingSegments = [H(0, 1)] }, 1, 1));
        Require(writes.Count == 1 && writes[PanelCladdingKeyService.FrameConfigBackupKey] == Config,
            "Planners write the readable configuration to UD_FRAME_CONFIG only.");
        Console.WriteLine("[OK] UD_ keys are the only managed data keys");
    }

    private static void VerifyDeprecatedKeyList()
    {
        Require(PanelCladdingKeyService.DeprecatedKeys.SequenceEqual(ExpectedDeprecatedKeys, StringComparer.Ordinal),
            "The deprecated key list is the exact-name list of the design document.");
        foreach (string key in ExpectedDeprecatedKeys)
        {
            Require(PanelCladdingKeyService.IsDeprecatedKey(key) &&
                    PanelCladdingKeyService.IsDeprecatedKey(key.ToLowerInvariant()) &&
                    PanelCladdingKeyService.IsDeprecatedKey(key.ToUpperInvariant()),
                $"{key} is deprecated in any case.");
        }
        foreach (string key in new[]
                 {
                     "CW_1.10_CAD_TYPE", "CW_2.10_FOO", "CW_2.11_HIDE", "CW_2.12_DELETE_MASK_OLD", "CW_9.01_CLADDING",
                     "CW_9.03_FRAME_CONFIG", "CW_1.03_ELEVATION", "CW_1.09_FRAME_TYPE", "CW_1.08_FRAME_CONFIG",
                     "CW_4.01_CLADDING_1A", "UD_OFFSET_CUSTOM", "UD_PLANE", "Signatures", "Plane2", " Config", ""
                 })
        {
            Require(!PanelCladdingKeyService.IsDeprecatedKey(key), $"{key} only shares a number or a prefix and is not deprecated.");
        }
        Console.WriteLine("[OK] deprecated keys match by exact full name only, never by number");
    }

    private static void VerifyDeprecatedOnlyPanelLoadsAsUnconfigured()
    {
        var service = new PanelCladdingKeyService();
        var panel = new Dictionary<string, string>
        {
            ["CW_2.03_OFFSET_H0"] = "30", ["CW_2.04_OFFSET_V0"] = "40",
            [PanelCladdingKeyService.FrameConfigKey] = "{\"v\":1,\"delete\":\"x\",\"merge\":\"x\",\"hide\":\"x\"}",
            ["CW_9.02_FRAME_CONFIG"] = Config, ["CW_9.01_CLADDING_LOGIC"] = Logic, ["CW_2.13_CLADDING_LOGIC"] = Logic,
            ["CW_2.12_DELETE_MASK"] = MaskPayload, ["CW_2.10_MERGE_MASK"] = "not base64", ["CW_2.11_HIDE_MASK"] = "x",
            ["CW_2.09_FRAME_ASSIGNMENTS"] = "{\"v\":2,\"f\":{\"FRM-0\":[\"EXT-1\"]}}",
            ["cw_9.02_frame_config"] = "2H 2V", ["CW_4.00_CLADDING_TYPE"] = "T1", ["Signature"] = "S",
            [PanelCladdingKeyService.GetCellKey(0, "A")] = "AL-01"
        };
        PanelCladdingKeySet keys = Required(service.Parse(panel, 80d, 60d, 0.001d));
        Require(IsFullLattice(keys.Topology) && !keys.CladdingConfigured && keys.FrameAssignments.IsEmpty &&
                keys.Cells.All(cell => cell.Value.Length == 0),
            "A panel with only deprecated keys loads as the full lattice, unconfigured cladding and no assignments.");
        Require(keys.FrameConfigurationWarning.StartsWith(PanelCladdingKeyService.FrameConfigMissingCode, StringComparison.Ordinal),
            $"The missing UD_FRAME_CONFIG is reported: '{keys.FrameConfigurationWarning}'.");
        Require(PanelCladdingKeyService.ValidateFrameAttributeNames(panel).Success,
            "Deprecated case variants are not read, so they cannot conflict.");
        Require(PanelCladdingKeyService.ReadUserDefinedValue(panel, PanelCladdingKeyService.FrameConfigBackupKey).Length == 0 &&
                PanelCladdingKeyService.ReadUserDefinedValue(panel, PanelCladdingKeyService.CladdingLogicKey).Length == 0 &&
                Required(service.ReadCanonicalFrameConfiguration(panel)).Length == 0 &&
                Required(service.ReadCladdingCellValues(panel)).Count == 0,
            "UD_ reads never fall back to CW_9.xx, CW_2.xx masks, CW_1.08 or CW_4 values.");
        Console.WriteLine("[OK] a panel with only deprecated keys loads as if they were absent");
    }

    private static void VerifyCodeWithoutConfigurationFallsBack()
    {
        var service = new PanelCladdingKeyService();
        var coded = new Dictionary<string, string>
        {
            ["CW_2.03_OFFSET_H0"] = "30", ["CW_2.04_OFFSET_V0"] = "40", [PanelCladdingKeyService.FrameConfigKey] = "G"
        };
        PanelFrameConfigurationRead read = Required(service.ReadTopology(coded, 1, 1));
        Require(IsFullLattice(read.Topology) &&
                read.Warning.StartsWith(PanelCladdingKeyService.FrameConfigMissingCode, StringComparison.Ordinal) &&
                read.Warning.Contains("'G'", StringComparison.Ordinal) &&
                !read.Warning.Contains("BACKUP_MISSING", StringComparison.Ordinal),
            $"A code without UD_FRAME_CONFIG is the full lattice with a warning: '{read.Warning}'.");
        Require(IsFullLattice(Required(service.DecodeTopology(coded, 1, 1))), "DecodeTopology no longer fails on a bare code.");
        Require(service.FrameConfigurationWarning(coded) == read.Warning, "PCreport and the commands see the same warning.");
        PanelCladdingKeySet keys = Required(service.Parse(coded, 80d, 60d, 0.001d));
        Require(keys.Cells.Count == 4 && keys.FrameConfigurationWarning == read.Warning,
            "The panel opens with its four cells and the warning.");
        Require(service.FrameConfigurationWarning(new Dictionary<string, string> { [PanelCladdingKeyService.FrameConfigKey] = "G" }).Length == 0,
            "A panel without tracks has only one possible configuration and no warning.");
        Console.WriteLine("[OK] a CW_1.08 code without UD_FRAME_CONFIG reads as the full lattice with a warning");
    }

    private static void VerifyUnreadableConfigurationFallsBack()
    {
        var service = new PanelCladdingKeyService();
        foreach ((string text, string reason) in new[]
                 {
                     ("not a configuration", "text that does not parse"),
                     ("2H 1V | delete A1", "a configuration for another grid"),
                     ("1H 1V | delete A1 | hide A1", "a configuration that hides a deleted segment")
                 })
        {
            var panel = new Dictionary<string, string>
            {
                ["CW_2.03_OFFSET_H0"] = "30", ["CW_2.04_OFFSET_V0"] = "40", [PanelCladdingKeyService.FrameConfigBackupKey] = text
            };
            PanelCladdingKeySet keys = Required(service.Parse(panel, 80d, 60d, 0.001d));
            Require(IsFullLattice(keys.Topology) &&
                    keys.FrameConfigurationWarning.StartsWith(PanelCladdingKeyService.FrameConfigUnreadableCode, StringComparison.Ordinal),
                $"{reason} falls back to the full lattice with a warning: '{keys.FrameConfigurationWarning}'.");
            RequireFailure(service.ReadCanonicalFrameConfiguration(panel), PanelCladdingKeyService.FrameConfigUnreadableCode);
        }
        Console.WriteLine("[OK] unreadable or mismatched UD_FRAME_CONFIG falls back to the full lattice with a warning");
    }

    private static void VerifyCurrentConfigurationIsRead()
    {
        var service = new PanelCladdingKeyService();
        var panel = new Dictionary<string, string>
        {
            ["CW_2.03_OFFSET_H0"] = "30", ["CW_2.04_OFFSET_V0"] = "40",
            [PanelCladdingKeyService.FrameConfigBackupKey] = Config, [PanelCladdingKeyService.CladdingLogicKey] = Logic,
            ["CW_9.02_FRAME_CONFIG"] = "1H 1V", ["CW_2.12_DELETE_MASK"] = MaskPayload
        };
        PanelCladdingKeySet keys = Required(service.Parse(panel, 80d, 60d, 0.001d));
        Require(Same(keys.Topology, new PanelCladdingTopologyState { MissingSegments = [H(0, 1)] }) &&
                keys.FrameConfigurationWarning.Length == 0 && keys.CladdingConfigured &&
                keys.Cells.Single(cell => cell.ShortLabel == "0A").Value == "AL-01",
            "A panel with valid UD_ values reads them exactly, without a warning.");
        Require(Required(service.ReadCanonicalFrameConfiguration(panel)) == Config, "The canonical configuration is the UD_ text.");
        RequireFailure(PanelCladdingKeyService.ValidateFrameAttributeNames(new Dictionary<string, string>
        {
            [PanelCladdingKeyService.FrameConfigBackupKey] = Config, ["ud_frame_config"] = "1H 1V"
        }), "PANEL_FRAME_ATTRIBUTE_CONFLICT");
        Console.WriteLine("[OK] valid UD_ values read as before");
    }

    private static void VerifyDeprecatedKeysOutsideTopologyPersistence()
    {
        var writes = new Dictionary<string, string> { [PanelCladdingKeyService.FrameConfigBackupKey] = Config };
        Require(PanelCladdingKeyService.TopologyPersistenceMatches(
                new Dictionary<string, string>(writes) { ["CW_9.02_FRAME_CONFIG"] = "1H 1V", ["CW_2.12_DELETE_MASK"] = MaskPayload },
                writes),
            "Deprecated keys next to the expected configuration do not make PCsyncSrf rewrite the panel.");
        Require(!PanelCladdingKeyService.IsTopologyKey("CW_9.02_FRAME_CONFIG") && !PanelCladdingKeyService.IsTopologyKey("CW_2.10_MERGE_MASK") &&
                PanelCladdingKeyService.IsTopologyKey(PanelCladdingKeyService.FrameConfigBackupKey),
            "Writers only replace current topology keys.");
        Console.WriteLine("[OK] deprecated keys are not topology keys for writers or persistence checks");
    }

    private static bool IsFullLattice(PanelCladdingTopologyState topology) =>
        topology.MissingSegments.Count == 0 && topology.HiddenSegments.Count == 0 && topology.MergeRuns.Count == 0;

    private static PanelCladdingSegmentCoordinate H(int track, int bay) => new(PanelCladdingTopologyAxis.Horizontal, track, bay);

    private static bool Same(PanelCladdingTopologyState actual, PanelCladdingTopologyState expected) =>
        actual.MissingSegments.ToHashSet().SetEquals(expected.MissingSegments) &&
        actual.HiddenSegments.ToHashSet().SetEquals(expected.HiddenSegments) &&
        actual.MergeRuns.ToHashSet().SetEquals(expected.MergeRuns);

    private static T Required<T>(OperationResponse<T> response)
    {
        Require(response.Success && response.Data is not null, response.Message);
        return response.Data!;
    }

    private static void RequireFailure(OperationResponse response, string prefix) =>
        Require(!response.Success && response.Message.StartsWith(prefix, StringComparison.Ordinal),
            $"Expected {prefix}, got '{response.Message}'.");

    private static void RequireFailure<T>(OperationResponse<T> response, string prefix) =>
        Require(!response.Success && response.Message.StartsWith(prefix, StringComparison.Ordinal),
            $"Expected {prefix}, got '{response.Message}'.");

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
