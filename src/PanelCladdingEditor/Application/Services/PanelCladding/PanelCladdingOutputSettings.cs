using System.Text.RegularExpressions;

namespace PanelCladdingEditor.Application.Services.PanelCladding;

public sealed partial record PanelCladdingOutputSettings(bool NamingConventionSync, bool CladdingCellKeys)
{
    public const string NamingConventionSyncDocumentKey = "PanelCladdingEditor.NamingConventionSync";
    public const string CladdingCellKeysDocumentKey = "PanelCladdingEditor.CladdingCellKeys";
    public const string OnValue = "on";
    public const string OffValue = "off";

    public const string NamingConventionSyncTitle = "Naming convention sync";
    public const string CladdingCellKeysTitle = "Cladding cell keys (CW_4.xx_CLADDING)";

    public const string NamingConventionSyncWarning =
        "The plug-in will take over CW_1.08_FRAME_CONFIG: every panel it writes gets the frame-config code of its " +
        "UD_FRAME_CONFIG, replacing the value on the panel, and every real save of the main model " +
        "<CODE> - Wireframe.3dm writes sheet PNL of <CODE> - Naming Convention.xlsx.\n\n" +
        "Existing panels are updated on their next write; run PCbake on them to bring them up to date.";

    public const string CladdingCellKeysWarning =
        "The plug-in will take over the CW_4.<cc>_CLADDING_<c><R> keys: every panel whose cladding it writes gets them from " +
        "UD_CLADDING_LOGIC, replacing the values on the panel. They are never read back.\n\n" +
        "Existing panels are updated the next time their cladding is written: Save Cladding in PCeditor, " +
        "PCmatchSrf or PCsyncSrf.";

    public static PanelCladdingOutputSettings Off { get; } = new(false, false);

    public static PanelCladdingOutputSettings Parse(string? namingConventionSync, string? claddingCellKeys) =>
        new(IsOn(namingConventionSync), IsOn(claddingCellKeys));

    public static bool IsOn(string? value) =>
        string.Equals(value?.Trim(), OnValue, StringComparison.OrdinalIgnoreCase);

    public static string Serialize(bool on) => on ? OnValue : OffValue;

    public static bool IsFrameConfigCodeKey(string? key) =>
        string.Equals(key?.Trim(), PanelCladdingKeyService.FrameConfigKey, StringComparison.OrdinalIgnoreCase);

    public static bool IsCladdingCellKey(string? key) =>
        key is not null && CladdingCellKeyRegex().IsMatch(key.Trim());

    public bool Allows(string? key) =>
        (NamingConventionSync || !IsFrameConfigCodeKey(key)) &&
        (CladdingCellKeys || !IsCladdingCellKey(key));

    public PanelOutputKeyRetention Retain(
        IReadOnlyDictionary<string, string> original,
        IReadOnlyDictionary<string, string> proposed)
    {
        var writes = new Dictionary<string, string>(StringComparer.Ordinal);
        var deletes = new List<string>();
        foreach ((string key, string value) in proposed)
        {
            if (Allows(key)) continue;
            if (!original.TryGetValue(key, out string? kept))
            {
                deletes.Add(key);
            }
            else if (!string.Equals(kept, value, StringComparison.Ordinal))
            {
                writes[key] = kept;
            }
        }
        foreach ((string key, string value) in original)
        {
            if (!Allows(key) && !proposed.ContainsKey(key))
            {
                writes[key] = value;
            }
        }
        return new PanelOutputKeyRetention(writes, deletes);
    }

    public string Describe() =>
        $"naming convention sync {Serialize(NamingConventionSync)}, cladding cell keys {Serialize(CladdingCellKeys)}";

    [GeneratedRegex(@"^CW_4\.\d{2}_CLADDING_\d+[A-Z]+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CladdingCellKeyRegex();
}

public sealed record PanelOutputKeyRetention(
    IReadOnlyDictionary<string, string> Writes,
    IReadOnlyList<string> Deletes)
{
    public bool IsEmpty => Writes.Count == 0 && Deletes.Count == 0;
}
