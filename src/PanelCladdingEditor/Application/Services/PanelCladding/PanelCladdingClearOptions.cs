namespace PanelCladdingEditor.Application.Services.PanelCladding;

public sealed record PanelCladdingClearOptions(bool UserDefinedValues, bool Offsets)
{
    public const string UserDefinedValuesTitle = "Clear all other values (UD)";
    public const string UserDefinedValuesDescription =
        "UD_CLADDING_LOGIC, UD_FRAME_CONFIG, UD_FRAME_ASSIGNMENTS and the deprecated keys";
    public const string OffsetsTitle = "Clear H&V";
    public const string OffsetsDescription = "The horizontal and vertical offsets CW_2.03_OFFSET_H<i> and CW_2.04_OFFSET_V<i>";
    public const string LockNote =
        "Clearing H&V also clears the UD values: cladding, frame configuration and assignments no longer fit the grid " +
        "once the offsets are gone (the cladding logic would fail with PANEL_CLADDING_LOGIC_GRID_MISMATCH).";

    public static PanelCladdingClearOptions Default { get; } = new(true, false);

    public PanelCladdingClearOptions Effective => new(UserDefinedValues || Offsets, Offsets);

    public bool IsEmpty => !UserDefinedValues && !Offsets;

    public string Describe()
    {
        PanelCladdingClearOptions effective = Effective;
        if (effective.IsEmpty)
        {
            return "nothing";
        }
        return effective.Offsets
            ? "the UD values, the deprecated keys and the H&V offsets"
            : "the UD values and the deprecated keys";
    }
}
