namespace PanelCladdingEditor.Application.Services.PanelCladding;

public sealed class PanelCladdingAutoAttributeSettings
{
    public const string DocumentKey = "PanelCladdingEditor.AutoAttributesOff";
    public const string Separator = "; ";
    public const string NoneOff = "none";

    private readonly HashSet<string> _disabled;

    private PanelCladdingAutoAttributeSettings(IEnumerable<string> disabled)
    {
        _disabled = new HashSet<string>(disabled, StringComparer.OrdinalIgnoreCase);
    }

    public static PanelCladdingAutoAttributeSettings AllOn { get; } = new(Array.Empty<string>());

    public static IReadOnlyList<string> AlwaysOnKeys { get; } = Array.AsReadOnly(new[]
    {
        PanelCladdingKeyService.PlaneKey
    });

    public static IReadOnlyList<string> DefaultOffKeys { get; } = Array.AsReadOnly(new[]
    {
        PanelCladdingKeyService.UnitWeightKey
    });

    public static PanelCladdingAutoAttributeSettings Default { get; } = new(DefaultOffKeys);

    public static IReadOnlyList<string> ToggleableKeys { get; } = Array.AsReadOnly(
        PanelCladdingAutoAttributeService.Keys
            .Where(key => !AlwaysOnKeys.Contains(key, StringComparer.OrdinalIgnoreCase))
            .ToArray());

    public IReadOnlyList<string> DisabledKeys =>
        ToggleableKeys.Where(key => _disabled.Contains(key)).ToArray();

    public bool AllEnabled => DisabledKeys.Count == 0;

    public static PanelCladdingAutoAttributeSettings Parse(string? text) =>
        string.IsNullOrWhiteSpace(text)
            ? Default
            : new(text
                .Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(token => ToggleableKeys.FirstOrDefault(key => string.Equals(key, token, StringComparison.OrdinalIgnoreCase)))
                .OfType<string>());

    public static PanelCladdingAutoAttributeSettings FromEnabled(IEnumerable<string> enabled)
    {
        var on = new HashSet<string>(enabled, StringComparer.OrdinalIgnoreCase);
        return new(ToggleableKeys.Where(key => !on.Contains(key)));
    }

    public bool IsEnabled(string key) =>
        AlwaysOnKeys.Contains(key, StringComparer.OrdinalIgnoreCase) || !_disabled.Contains(key);

    public bool IsAlwaysOn(string key) => AlwaysOnKeys.Contains(key, StringComparer.OrdinalIgnoreCase);

    public string Serialize() => AllEnabled ? NoneOff : string.Join(Separator, DisabledKeys);

    public IReadOnlyDictionary<string, string> Filter(IReadOnlyDictionary<string, string> values) =>
        values.Where(item => IsEnabled(item.Key)).ToDictionary(item => item.Key, item => item.Value, StringComparer.Ordinal);

    public string Describe() => AllEnabled
        ? "all auto attributes are on"
        : "off: " + string.Join(", ", DisabledKeys);
}
