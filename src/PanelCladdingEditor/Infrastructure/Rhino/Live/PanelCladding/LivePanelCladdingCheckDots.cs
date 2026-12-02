extern alias rhinocommon;

using PanelCladdingEditor.Application.Services.PanelCladding;
using PanelCladdingEditor.Contracts.Responses;
using PanelCladdingEditor.Domain.Models.PanelCladding;
using Layer = rhinocommon::Rhino.DocObjects.Layer;
using ObjectAttributes = rhinocommon::Rhino.DocObjects.ObjectAttributes;
using ObjectEnumeratorSettings = rhinocommon::Rhino.DocObjects.ObjectEnumeratorSettings;
using ObjectType = rhinocommon::Rhino.DocObjects.ObjectType;
using RhinoDoc = rhinocommon::Rhino.RhinoDoc;
using RhinoObject = rhinocommon::Rhino.DocObjects.RhinoObject;
using TextDot = rhinocommon::Rhino.Geometry.TextDot;

namespace PanelCladdingEditor.Infrastructure.Rhino.Live.PanelCladding;

internal static class LivePanelCladdingCheckDots
{
    internal static OperationResponse Mark(
        RhinoDoc document,
        string command,
        IEnumerable<Guid> panelObjectIds,
        IEnumerable<PanelCladdingCheckIssue> issues,
        ref bool documentMutationOccurred)
    {
        var panels = panelObjectIds.ToHashSet();
        RhinoObject[] stale = document.Objects.GetObjectList(new ObjectEnumeratorSettings
            {
                NormalObjects = true,
                LockedObjects = true,
                HiddenObjects = true,
                ActiveObjects = true,
                ReferenceObjects = false,
                ObjectTypeFilter = ObjectType.TextDot
            })
            .Where(dot =>
                PanelCladdingCheckDotService.IsDotOf(
                    command,
                    dot.Attributes.GetUserString(PanelCladdingCheckDotService.PanelUserTextKey),
                    dot.Attributes.GetUserString(PanelCladdingCheckDotService.CommandUserTextKey),
                    panels) ||
                PanelCladdingCheckDotService.IsLegacyBakeDotOf(
                    command,
                    dot.Attributes.GetUserString(PanelCladdingCheckDotService.LegacyBakePanelUserTextKey),
                    panels))
            .ToArray();
        foreach (RhinoObject dot in stale)
        {
            if (!document.Objects.Delete(dot, quiet: true, ignoreModes: true))
            {
                return OperationResponse.Fail($"PANEL_CLADDING_CHECK_DOT_DELETE_FAILED: {dot.Id:D}");
            }
            documentMutationOccurred = true;
        }

        var located = PanelCladdingCheckDotService.Merge(issues)
            .Select(issue => (Issue: issue, Panel: document.Objects.FindId(issue.PanelObjectId)))
            .Where(item => item.Panel?.Geometry is not null)
            .ToArray();
        if (located.Length == 0)
        {
            return OperationResponse.Ok();
        }
        int layerIndex = EnsureLayer(document, ref documentMutationOccurred);
        if (layerIndex < 0)
        {
            return OperationResponse.Fail(
                $"PANEL_CLADDING_LAYER_CREATE_FAILED: {PanelCladdingCheckDotService.LayerPath}");
        }
        string date = PanelCladdingCheckDotService.FormatDate(DateTime.Now);
        foreach ((PanelCladdingCheckIssue issue, RhinoObject? panel) in located)
        {
            var attributes = new ObjectAttributes
            {
                LayerIndex = layerIndex,
                Name = PanelCladdingCheckDotService.ObjectName(command)
            };
            attributes.SetUserString(PanelCladdingCheckDotService.PanelUserTextKey, issue.PanelObjectId.ToString("D"));
            attributes.SetUserString(PanelCladdingCheckDotService.PidUserTextKey, ReadPid(panel!.Attributes));
            attributes.SetUserString(PanelCladdingCheckDotService.CommandUserTextKey, command);
            attributes.SetUserString(PanelCladdingCheckDotService.StageUserTextKey, issue.Stage);
            attributes.SetUserString(PanelCladdingCheckDotService.DetailUserTextKey, issue.Detail);
            attributes.SetUserString(PanelCladdingCheckDotService.DateUserTextKey, date);
            using var dot = new TextDot(
                PanelCladdingCheckDotService.DotText,
                panel.Geometry.GetBoundingBox(accurate: true).Center)
            {
                SecondaryText = PanelCladdingCheckDotService.SecondaryText(command, issue)
            };
            if (document.Objects.AddTextDot(dot, attributes) == Guid.Empty)
            {
                return OperationResponse.Fail($"PANEL_CLADDING_CHECK_DOT_FAILED: {issue.PanelObjectId:D}");
            }
            documentMutationOccurred = true;
        }
        return OperationResponse.Ok();
    }

    internal static OperationResponse MarkWithUndo(
        RhinoDoc document,
        string command,
        IEnumerable<Guid> panelObjectIds,
        IEnumerable<PanelCladdingCheckIssue> issues)
    {
        bool ownsUndoRecord = document.CurrentUndoRecordSerialNumber == 0U;
        uint undoRecord = ownsUndoRecord ? document.BeginUndoRecord($"{command} check dots") : 0U;
        try
        {
            bool mutated = false;
            OperationResponse marked = Mark(document, command, panelObjectIds, issues, ref mutated);
            if (mutated)
            {
                document.Views.Redraw();
            }
            return marked;
        }
        finally
        {
            if (ownsUndoRecord && undoRecord != 0U)
            {
                document.EndUndoRecord(undoRecord);
            }
        }
    }

    internal static PanelCladdingCheckIssue? NotEditable(RhinoObject panel, string code) =>
        panel.IsReference || panel.IsLocked || panel.IsHidden
            ? new PanelCladdingCheckIssue(
                panel.Id,
                PanelCladdingCheckDotService.NotEditableStage,
                $"{code}: the panel is {Describe(panel)}, so it cannot be changed")
            : null;

    internal static void SelectOnly(RhinoDoc document, IEnumerable<Guid> panelObjectIds)
    {
        Guid[] ids = panelObjectIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (ids.Length == 0)
        {
            return;
        }
        document.Objects.UnselectAll();
        foreach (Guid id in ids)
        {
            document.Objects.FindId(id)?.Select(true);
        }
        document.Views.Redraw();
    }

    private static string Describe(RhinoObject panel) =>
        string.Join(" and ", new[]
        {
            panel.IsReference ? "a worksession reference object" : null,
            panel.IsLocked ? "locked" : null,
            panel.IsHidden ? "hidden" : null
        }.Where(text => text is not null));

    private static string ReadPid(ObjectAttributes attributes)
    {
        foreach (string? key in attributes.GetUserStrings()?.AllKeys ?? Array.Empty<string?>())
        {
            if (string.Equals(key, PanelCladdingSpawnPlanningService.PanelIdUserTextKey, StringComparison.OrdinalIgnoreCase))
            {
                return attributes.GetUserString(key)?.Trim() ?? string.Empty;
            }
        }
        return string.Empty;
    }

    private static int EnsureLayer(RhinoDoc document, ref bool documentMutationOccurred)
    {
        int index = document.Layers.FindByFullPath(PanelCladdingCheckDotService.LayerPath, -1);
        if (index >= 0)
        {
            return index;
        }
        int parentIndex = document.Layers.FindByFullPath(PanelCladdingCheckDotService.ParentLayerName, -1);
        if (parentIndex < 0)
        {
            parentIndex = document.Layers.Add(new Layer { Name = PanelCladdingCheckDotService.ParentLayerName });
            if (parentIndex < 0)
            {
                return -1;
            }
            documentMutationOccurred = true;
        }
        PanelColorRgb color = PanelCladdingCheckDotService.LayerColor;
        index = document.Layers.Add(new Layer
        {
            Name = PanelCladdingCheckDotService.LayerName,
            ParentLayerId = document.Layers[parentIndex].Id,
            Color = System.Drawing.Color.FromArgb(color.Red, color.Green, color.Blue)
        });
        documentMutationOccurred |= index >= 0;
        return index;
    }
}
