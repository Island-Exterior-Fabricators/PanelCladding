using System.Globalization;
using System.Text.RegularExpressions;
using PanelCladdingEditor.Domain.Models.PanelCladding;

namespace PanelCladdingEditor.Application.Services.PanelCladding;

public static partial class PanelCladdingCheckDotService
{
    public const string ParentLayerName = "Reference";
    public const string LayerName = "Dots - PanelCladding";
    public const string LayerPath = ParentLayerName + "::" + LayerName;
    public const string DotText = "check!";
    public static readonly PanelColorRgb LayerColor = new(255, 0, 0);

    public const string PanelUserTextKey = "PC_Check_Panel";
    public const string PidUserTextKey = "PC_Check_PID";
    public const string CommandUserTextKey = "PC_Check_Command";
    public const string StageUserTextKey = "PC_Check_Stage";
    public const string DetailUserTextKey = "PC_Check_Detail";
    public const string DateUserTextKey = "PC_Check_Date";

    public const string LegacyBakePanelUserTextKey = "PCbake_Panel";
    public const string LegacyBakeLayerPath = "PCbake Issues";

    public const string NotFoundStage = "Panel not found";
    public const string NotEditableStage = "Locked, hidden or reference";
    public const string UnreadableStage = "Panel data unreadable";

    private const int MaxDetailLength = 160;

    public static string ObjectName(string command) => $"{command} check";

    public static string SecondaryText(string command, PanelCladdingCheckIssue issue)
    {
        string detail = ShortDetail(issue.Detail);
        string reason = detail.Length == 0 ? issue.Stage : $"{issue.Stage}: {detail}";
        return $"{command} skipped this panel and left it unchanged.\n{reason}";
    }

    public static string FormatDate(DateTime value) =>
        value.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    public static string ShortDetail(string detail)
    {
        string text = GuidPattern().Replace(detail ?? string.Empty, string.Empty);
        text = text.Replace("PANEL_CLADDING_", string.Empty, StringComparison.Ordinal);
        text = SeparatorRunPattern().Replace(text, string.Empty).Trim().Trim(':').Trim();
        return text.Length <= MaxDetailLength ? text : text[..(MaxDetailLength - 1)].TrimEnd() + "…";
    }

    public static string StageFromMessage(string message)
    {
        string code = (message ?? string.Empty).Split(':', 2)[0].Trim();
        if (!CodePattern().IsMatch(code))
        {
            return "Panel problem";
        }
        string words = code.Replace("PANEL_CLADDING_", string.Empty, StringComparison.Ordinal)
            .Replace('_', ' ')
            .ToLowerInvariant();
        return words.Length == 0 ? "Panel problem" : char.ToUpperInvariant(words[0]) + words[1..];
    }

    public static IReadOnlyList<PanelCladdingCheckIssue> Merge(IEnumerable<PanelCladdingCheckIssue> issues) =>
        issues.Where(issue => issue.PanelObjectId != Guid.Empty)
            .GroupBy(issue => issue.PanelObjectId)
            .Select(group => group.First())
            .ToArray();

    public static bool IsDotOf(
        string command,
        string? dotPanel,
        string? dotCommand,
        IReadOnlySet<Guid> panelObjectIds) =>
        string.Equals(dotCommand?.Trim(), command, StringComparison.OrdinalIgnoreCase) &&
        IsPanelOf(dotPanel, panelObjectIds);

    public static bool IsLegacyBakeDotOf(string command, string? legacyPanel, IReadOnlySet<Guid> panelObjectIds) =>
        string.Equals(command, "PCbake", StringComparison.OrdinalIgnoreCase) &&
        IsPanelOf(legacyPanel, panelObjectIds);

    private static bool IsPanelOf(string? panelUserText, IReadOnlySet<Guid> panelObjectIds) =>
        Guid.TryParse(panelUserText?.Trim(), out Guid panel) && panelObjectIds.Contains(panel);

    [GeneratedRegex(@"\{?[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\}?")]
    private static partial Regex GuidPattern();

    [GeneratedRegex(@":\s+(?=:)")]
    private static partial Regex SeparatorRunPattern();

    [GeneratedRegex(@"^[A-Z][A-Z0-9_]+$")]
    private static partial Regex CodePattern();
}
