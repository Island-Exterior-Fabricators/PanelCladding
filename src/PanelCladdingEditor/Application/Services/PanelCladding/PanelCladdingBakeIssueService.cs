using PanelCladdingEditor.Domain.Models.PanelCladding;

namespace PanelCladdingEditor.Application.Services.PanelCladding;

public static class PanelCladdingBakeIssueService
{
    public const string MissingPanelStage = PanelCladdingCheckDotService.NotFoundStage;
    public const string PidStage = "No PID";
    public const string NotEditableStage = PanelCladdingCheckDotService.NotEditableStage;
    public const string DuplicateCidStage = "Duplicate CID";
    public const string PointOrderStage = "Point order";
    public const string SurfaceStage = "Surfaces";
    public const string CurveStage = "Curves";

    public static IReadOnlyList<PanelCladdingCheckIssue> Merge(IEnumerable<PanelCladdingCheckIssue> issues) =>
        PanelCladdingCheckDotService.Merge(issues);
}
