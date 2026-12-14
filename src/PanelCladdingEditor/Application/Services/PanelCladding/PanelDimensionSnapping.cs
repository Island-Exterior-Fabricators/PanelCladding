namespace PanelCladdingEditor.Application.Services.PanelCladding;

public static class PanelDimensionSnapping
{
    public const double StepInches = 1d / 32d;
    public const double ThresholdInches = 0.001d;
    public const double MillimetresPerInch = 25.4d;

    public static double ModelUnitsPerInch(double modelUnitScaleToMillimeters) =>
        double.IsFinite(modelUnitScaleToMillimeters) && modelUnitScaleToMillimeters > 0d
            ? MillimetresPerInch / modelUnitScaleToMillimeters
            : 0d;

    public static double SnapInches(double inches)
    {
        if (!double.IsFinite(inches)) return inches;
        double nearest = Math.Round(inches / StepInches, MidpointRounding.AwayFromZero) * StepInches;
        return Math.Abs(inches - nearest) <= ThresholdInches ? nearest : inches;
    }

    public static double Snap(double value, double modelUnitsPerInch)
    {
        if (!double.IsFinite(value) || !double.IsFinite(modelUnitsPerInch) || modelUnitsPerInch <= 0d) return value;
        double inches = value / modelUnitsPerInch;
        double snapped = SnapInches(inches);
        return snapped == inches ? value : snapped * modelUnitsPerInch;
    }
}
