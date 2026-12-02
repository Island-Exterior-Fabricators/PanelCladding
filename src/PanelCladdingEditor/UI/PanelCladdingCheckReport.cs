extern alias rhinocommon;

using PanelCladdingEditor.Application.Services.PanelCladding;
using PanelCladdingEditor.Domain.Models.PanelCladding;
using RhinoApp = rhinocommon::Rhino.RhinoApp;

namespace PanelCladdingEditor.UI;

internal static class PanelCladdingCheckReport
{
    internal static void Write(IReadOnlyList<PanelCladdingCheckIssue> issues)
    {
        if (issues.Count == 0)
        {
            return;
        }
        RhinoApp.WriteLine(
            $"Skipped {issues.Count} panel(s) with issues; they are unchanged, marked with " +
            $"\"{PanelCladdingCheckDotService.DotText}\" dots on layer \"{PanelCladdingCheckDotService.LayerPath}\" " +
            "and left selected.");
        foreach (PanelCladdingCheckIssue issue in issues)
        {
            RhinoApp.WriteLine($"Skipped panel {issue.PanelObjectId:D}: {issue.Stage}: {issue.Detail}");
        }
    }
}
