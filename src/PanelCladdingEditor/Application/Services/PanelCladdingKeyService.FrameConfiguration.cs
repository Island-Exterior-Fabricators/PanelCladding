using PanelCladdingEditor.Contracts.Responses;
using PanelCladdingEditor.Domain.Models.PanelCladding;

namespace PanelCladdingEditor.Application.Services.PanelCladding;

public sealed partial class PanelCladdingKeyService
{
    public const string FrameConfigMissingCode = "PANEL_FRAME_CONFIG_MISSING";
    public const string FrameConfigUnreadableCode = "PANEL_FRAME_CONFIG_UNREADABLE";

    public static IReadOnlyList<string> DeprecatedKeys { get; } = Array.AsReadOnly(new[]
    {
        "CW_9.01_CLADDING_LOGIC",
        "CW_9.02_FRAME_CONFIG",
        "CW_2.09_FRAME_ASSIGNMENTS",
        "CW_2.10_MERGE_MASK",
        "CW_2.11_HIDE_MASK",
        "CW_2.12_DELETE_MASK",
        "CW_2.13_CLADDING_LOGIC",
        "CW_1.03_CLADDING_CELLS",
        "CW_2.14_CLADDING_TYPE",
        "CW_2.13_CLADDING_TYPE",
        "CW_1.10_CLADDING_TYPE",
        "CW_4.00_CLADDING_TYPE",
        "CW_4.00_CLADDING_SIGNATURE",
        "Signature",
        "CW_1.5D_FRAME TYPOLOGY",
        "Plane",
        "Config",
        "AUTO_panel"
    });

    public static bool IsDeprecatedKey(string? key) =>
        key is not null && DeprecatedKeys.Contains(key, StringComparer.OrdinalIgnoreCase);

    public OperationResponse<string> EncodeFrameConfiguration(
        PanelCladdingTopologyState topology, int horizontalTrackCount, int verticalTrackCount)
    {
        OperationResponse<PanelCladdingTopologyPayloads> validated = EncodeTopology(
            topology, horizontalTrackCount, verticalTrackCount);
        return !validated.Success
            ? OperationResponse<string>.Fail(validated.Message)
            : OperationResponse<string>.Ok(PanelFrameConfigFormat.Format(topology, horizontalTrackCount, verticalTrackCount));
    }

    public OperationResponse<IReadOnlyDictionary<string, string>> EncodeFrameConfigurationUserText(
        PanelCladdingTopologyState topology, int horizontalTrackCount, int verticalTrackCount)
    {
        OperationResponse<string> encoded = EncodeFrameConfiguration(topology, horizontalTrackCount, verticalTrackCount);
        return !encoded.Success || encoded.Data is null
            ? OperationResponse<IReadOnlyDictionary<string, string>>.Fail(encoded.Message)
            : OperationResponse<IReadOnlyDictionary<string, string>>.Ok(
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [FrameConfigBackupKey] = encoded.Data });
    }

    public OperationResponse<string> ReadCanonicalFrameConfiguration(IReadOnlyDictionary<string, string> userText)
    {
        if (ReadUserDefinedValue(userText, FrameConfigBackupKey).Length == 0)
        {
            return OperationResponse<string>.Ok(string.Empty);
        }
        (int horizontal, int vertical) = CountTracks(userText);
        OperationResponse<PanelFrameConfigurationRead> topology = ReadTopology(userText, horizontal, vertical);
        if (!topology.Success || topology.Data is null)
        {
            return OperationResponse<string>.Fail(topology.Message);
        }
        return topology.Data.Warning.Length > 0
            ? OperationResponse<string>.Fail(topology.Data.Warning)
            : EncodeFrameConfiguration(topology.Data.Topology, horizontal, vertical);
    }

    public string FrameConfigurationWarning(IReadOnlyDictionary<string, string> userText)
    {
        (int horizontal, int vertical) = CountTracks(userText);
        OperationResponse<PanelFrameConfigurationRead> read = ReadTopology(userText, horizontal, vertical);
        return !read.Success || read.Data is null ? read.Message : read.Data.Warning;
    }

    public static string ReadUserDefinedValue(IReadOnlyDictionary<string, string> userText, string key) =>
        userText.FirstOrDefault(item =>
            string.Equals(item.Key, key, StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(item.Value)).Value ?? string.Empty;

    internal static OperationResponse<string> ReadFrameAttribute(
        IReadOnlyDictionary<string, string> userText, string key)
    {
        string[] values = userText.Where(item => string.Equals(item.Key, key, StringComparison.OrdinalIgnoreCase))
            .Select(item => item.Value ?? string.Empty).Distinct(StringComparer.Ordinal).ToArray();
        return values.Length > 1
            ? OperationResponse<string>.Fail($"PANEL_FRAME_ATTRIBUTE_CONFLICT: {key}")
            : OperationResponse<string>.Ok(values.FirstOrDefault() ?? string.Empty);
    }

    public static OperationResponse ValidateFrameAttributeNames(IReadOnlyDictionary<string, string> userText)
    {
        foreach (string key in new[] { FrameConfigBackupKey, FrameAssignmentsKey })
        {
            OperationResponse<string> value = ReadFrameAttribute(userText, key);
            if (!value.Success) return OperationResponse.Fail(value.Message);
        }
        return OperationResponse.Ok();
    }

    public OperationResponse<PanelCladdingTopologyState> DecodeTopology(
        IReadOnlyDictionary<string, string> userText,
        int horizontalTrackCount,
        int verticalTrackCount)
    {
        OperationResponse<PanelFrameConfigurationRead> read = ReadTopology(userText, horizontalTrackCount, verticalTrackCount);
        return read.Success && read.Data is not null
            ? OperationResponse<PanelCladdingTopologyState>.Ok(read.Data.Topology)
            : OperationResponse<PanelCladdingTopologyState>.Fail(read.Message);
    }

    public OperationResponse<PanelFrameConfigurationRead> ReadTopology(
        IReadOnlyDictionary<string, string> userText,
        int horizontalTrackCount,
        int verticalTrackCount)
    {
        OperationResponse dimensions = ValidateTopologyDimensions(horizontalTrackCount, verticalTrackCount);
        if (!dimensions.Success)
        {
            return OperationResponse<PanelFrameConfigurationRead>.Fail(dimensions.Message);
        }
        OperationResponse<string> stored = ReadFrameAttribute(userText, FrameConfigBackupKey);
        if (!stored.Success)
        {
            return OperationResponse<PanelFrameConfigurationRead>.Fail(stored.Message);
        }
        string text = stored.Data?.Trim() ?? string.Empty;
        string lattice = $"the full {horizontalTrackCount}H {verticalTrackCount}V lattice from the panel's H/V offsets is used";
        if (text.Length == 0)
        {
            if (horizontalTrackCount + verticalTrackCount == 0)
            {
                return FullLattice(string.Empty);
            }
            string code = ReadUserDefinedValue(userText, FrameConfigKey).Trim();
            string codeNote = code.Length > 0 ? $" ({FrameConfigKey} '{code}' is not read)" : string.Empty;
            return FullLattice($"{FrameConfigMissingCode}: {FrameConfigBackupKey} is missing{codeNote}; {lattice}.");
        }
        OperationResponse<PanelFrameConfigFormat.Parsed> parsed = PanelFrameConfigFormat.Parse(text);
        if (!parsed.Success || parsed.Data is null)
        {
            return FullLattice($"{FrameConfigUnreadableCode}: {FrameConfigBackupKey} '{text}' cannot be read ({parsed.Message}); {lattice}.");
        }
        if (parsed.Data.HorizontalTrackCount != horizontalTrackCount ||
            parsed.Data.VerticalTrackCount != verticalTrackCount)
        {
            return FullLattice(
                $"{FrameConfigUnreadableCode}: {FrameConfigBackupKey} is {parsed.Data.HorizontalTrackCount}H " +
                $"{parsed.Data.VerticalTrackCount}V but the panel has {horizontalTrackCount}H {verticalTrackCount}V; {lattice}.");
        }
        OperationResponse<PanelCladdingTopologyPayloads> validated = EncodeTopology(
            parsed.Data.Topology, horizontalTrackCount, verticalTrackCount);
        return validated.Success
            ? OperationResponse<PanelFrameConfigurationRead>.Ok(new PanelFrameConfigurationRead(parsed.Data.Topology, string.Empty))
            : FullLattice($"{FrameConfigUnreadableCode}: {FrameConfigBackupKey} '{text}' is not valid ({validated.Message}); {lattice}.");
    }

    private static OperationResponse<PanelFrameConfigurationRead> FullLattice(string warning) =>
        OperationResponse<PanelFrameConfigurationRead>.Ok(new PanelFrameConfigurationRead(new PanelCladdingTopologyState(), warning));

    private static (int Horizontal, int Vertical) CountTracks(IReadOnlyDictionary<string, string> userText) =>
        (userText.Keys.Count(key => HorizontalOffsetRegex().IsMatch(key)),
            userText.Keys.Count(key => VerticalOffsetRegex().IsMatch(key)));
}
