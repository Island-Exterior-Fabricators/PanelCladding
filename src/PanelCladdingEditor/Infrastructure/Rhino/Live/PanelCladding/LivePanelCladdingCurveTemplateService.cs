extern alias rhinocommon;

using PanelCladdingEditor.Application.Interfaces;
using PanelCladdingEditor.Application.Services.PanelCladding;
using PanelCladdingEditor.Contracts.Responses;
using PanelCladdingEditor.Domain.Models.PanelCladding;
using Brep = rhinocommon::Rhino.Geometry.Brep;
using ObjectAttributes = rhinocommon::Rhino.DocObjects.ObjectAttributes;
using RhinoDoc = rhinocommon::Rhino.RhinoDoc;
using RhinoObject = rhinocommon::Rhino.DocObjects.RhinoObject;

namespace PanelCladdingEditor.Infrastructure.Rhino.Live.PanelCladding;

public sealed class LivePanelCladdingCurveTemplateService : ILivePanelCladdingCurveTemplateService
{
    public const string CommandName = "PCcrvTemplate";
    private const string FrameAssignmentStage = "Frame assignments";

    private readonly ILivePanelCladdingRepository _repository;
    private readonly PanelCladdingCurveTemplatePlanningService _planning;

    public LivePanelCladdingCurveTemplateService(
        ILivePanelCladdingRepository repository,
        PanelCladdingCurveTemplatePlanningService planning)
    {
        _repository = repository;
        _planning = planning;
    }

    public OperationResponse<PanelCladdingCurveTemplateResult> Apply(
        string filePath,
        IReadOnlyList<Guid> panelObjectIds,
        PanelCladdingCurveTemplatePriority priority)
    {
        Guid[] selectedIds = (panelObjectIds ?? Array.Empty<Guid>())
            .Where(objectId => objectId != Guid.Empty)
            .Distinct()
            .ToArray();
        if (selectedIds.Length == 0)
        {
            return OperationResponse<PanelCladdingCurveTemplateResult>.Fail(
                "PANEL_CLADDING_CURVE_TEMPLATE_SELECTION_REQUIRED");
        }

        OperationResponse<RhinoDoc> resolved = ResolveDocument(filePath);
        if (!resolved.Success || resolved.Data is null)
        {
            return OperationResponse<PanelCladdingCurveTemplateResult>.Fail(resolved.Message);
        }
        RhinoDoc document = resolved.Data;

        var issues = new List<PanelCladdingCheckIssue>();
        var snapshots = new List<PanelCladdingCurveTemplatePanelSnapshot>(selectedIds.Length);
        foreach (Guid objectId in selectedIds)
        {
            RhinoObject? panelObject = document.Objects.FindId(objectId);
            if (panelObject?.Geometry is not Brep)
            {
                issues.Add(new PanelCladdingCheckIssue(objectId, PanelCladdingCheckDotService.NotFoundStage,
                    $"PANEL_CLADDING_CURVE_TEMPLATE_BREP_NOT_FOUND: {objectId:D}"));
                continue;
            }
            if (LivePanelCladdingCheckDots.NotEditable(panelObject, "PANEL_CLADDING_CURVE_TEMPLATE_PANEL_NOT_EDITABLE")
                is { } notEditable)
            {
                issues.Add(notEditable);
                continue;
            }
            OperationResponse<PanelCladdingLayout> layout = _repository.ReadLayout(filePath, objectId);
            if (!layout.Success || layout.Data is null)
            {
                issues.Add(new PanelCladdingCheckIssue(objectId, PanelCladdingCheckDotService.UnreadableStage,
                    $"PANEL_CLADDING_CURVE_TEMPLATE_PANEL_INVALID: {objectId:D}: {layout.Message}"));
                continue;
            }
            snapshots.Add(new PanelCladdingCurveTemplatePanelSnapshot
            {
                ObjectId = objectId,
                HorizontalTrackCount = layout.Data.HorizontalOffsets.Count,
                VerticalTrackCount = layout.Data.VerticalOffsets.Count,
                HasMergeMask = layout.Data.Topology.MergeRuns.Count > 0 ||
                    (!layout.Data.SourceUserText.Any(item =>
                        (string.Equals(item.Key, PanelCladdingKeyService.FrameConfigKey, StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(item.Key, PanelCladdingKeyService.FrameConfigBackupKey, StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(item.Key, PanelCladdingKeyService.LegacyUserDefinedFrameConfigKey, StringComparison.OrdinalIgnoreCase)) &&
                        !string.IsNullOrWhiteSpace(item.Value)) &&
                     PanelCladdingKeyService.HasNonblankMergeMask(layout.Data.SourceUserText)),
                Topology = layout.Data.Topology
            });
        }

        PanelCladdingCurveTemplatePlan plan = new() { Priority = priority };
        if (snapshots.Count > 0)
        {
            OperationResponse<PanelCladdingCurveTemplatePlan> planned = _planning.CreatePlan(snapshots, priority);
            if (!planned.Success || planned.Data is null)
            {
                return OperationResponse<PanelCladdingCurveTemplateResult>.Fail(planned.Message);
            }
            plan = planned.Data;
            issues.AddRange(plan.Issues);
        }

        var prepared = new List<PreparedPanelMutation>(plan.Panels.Count);
        foreach (PanelCladdingCurveTemplatePanelPlan panelPlan in plan.Panels)
        {
            if (string.IsNullOrWhiteSpace(panelPlan.MergeMask))
            {
                continue;
            }
            RhinoObject? panelObject = document.Objects.FindId(panelPlan.ObjectId);
            if (panelObject?.Geometry is not Brep)
            {
                issues.Add(new PanelCladdingCheckIssue(panelPlan.ObjectId, PanelCladdingCheckDotService.NotFoundStage,
                    $"PANEL_CLADDING_CURVE_TEMPLATE_BREP_NOT_FOUND: {panelPlan.ObjectId:D}"));
                continue;
            }

            ObjectAttributes original = panelObject.Attributes.Duplicate();
            ObjectAttributes proposed = panelObject.Attributes.Duplicate();
            PanelCladdingCurveTemplatePanelSnapshot snapshot = snapshots.Single(item => item.ObjectId == panelPlan.ObjectId);
            var proposedTopology = new PanelCladdingTopologyState
            {
                MissingSegments = snapshot.Topology.MissingSegments,
                HiddenSegments = snapshot.Topology.HiddenSegments,
                MergeRuns = panelPlan.MergeRuns
            };
            OperationResponse<PanelFrameAssignmentState> assignments = new PanelFrameAssignmentService().Decode(
                ReadUserText(original), snapshot.HorizontalTrackCount, snapshot.VerticalTrackCount, proposedTopology);
            if (!assignments.Success || assignments.Data is null)
            {
                issues.Add(new PanelCladdingCheckIssue(panelPlan.ObjectId, FrameAssignmentStage, assignments.Message));
                continue;
            }
            OperationResponse<string> frameType = new PanelFrameAssignmentService().Encode(
                assignments.Data, snapshot.HorizontalTrackCount, snapshot.VerticalTrackCount, proposedTopology);
            if (!frameType.Success || frameType.Data is null)
            {
                issues.Add(new PanelCladdingCheckIssue(panelPlan.ObjectId, FrameAssignmentStage, frameType.Message));
                continue;
            }
            foreach (string key in ReadUserText(original).Keys.Where(key =>
                         PanelCladdingKeyService.IsRetiredFrameKey(key) ||
                         string.Equals(key, PanelCladdingKeyService.FrameAssignmentsKey, StringComparison.OrdinalIgnoreCase) ||
                         PanelCladdingKeyService.IsTopologyKey(key)))
            {
                DeleteUserTextCaseInsensitive(proposed, key);
            }
            proposed.SetUserString(PanelCladdingKeyService.FrameConfigBackupKey, panelPlan.FrameConfig);
            LivePanelCladdingCidService.MigrateUserDefinedKeys(proposed);
            LivePanelFrameConfigCodes.Normalize(document, proposed);
            if (!string.IsNullOrWhiteSpace(frameType.Data))
            {
                proposed.SetUserString(PanelCladdingKeyService.FrameAssignmentsKey, frameType.Data);
            }
            if (UserTextEquals(original, proposed))
            {
                continue;
            }
            foreach (string key in panelPlan.UserTextDeletes)
            {
                DeleteUserTextCaseInsensitive(proposed, key);
            }
            prepared.Add(new PreparedPanelMutation(panelObject, original, proposed));
        }

        IReadOnlyList<PanelCladdingCheckIssue> skipped = PanelCladdingCheckDotService.Merge(issues);
        uint undoRecord = document.BeginUndoRecord("Apply Panel Curve Template");
        var modified = new List<PreparedPanelMutation>(prepared.Count);
        try
        {
            foreach (PreparedPanelMutation mutation in prepared)
            {
                if (!document.Objects.ModifyAttributes(mutation.Object, mutation.Proposed, quiet: true))
                {
                    bool rollbackSucceeded = RestoreCommitted(document, modified);
                    string rollback = rollbackSucceeded ? string.Empty : ": ROLLBACK_FAILED";
                    return OperationResponse<PanelCladdingCurveTemplateResult>.Fail(
                        $"PANEL_CLADDING_CURVE_TEMPLATE_ATTRIBUTE_COMMIT_FAILED: " +
                        $"{mutation.Object.Id:D}{rollback}");
                }
                modified.Add(mutation);
            }
            bool dotsChanged = false;
            OperationResponse marked = LivePanelCladdingCheckDots.Mark(
                document, CommandName, selectedIds, skipped, ref dotsChanged);
            if (!marked.Success)
            {
                bool rollbackSucceeded = RestoreCommitted(document, modified);
                string rollback = rollbackSucceeded ? string.Empty : ": ROLLBACK_FAILED";
                return OperationResponse<PanelCladdingCurveTemplateResult>.Fail($"{marked.Message}{rollback}");
            }
            document.Views.Redraw();
            LivePanelCladdingCheckDots.SelectOnly(document, skipped.Select(issue => issue.PanelObjectId));
            return Success(plan, selectedIds, modified.Select(item => item.Object.Id).ToArray(), skipped);
        }
        catch (Exception exception)
        {
            bool rollbackSucceeded = RestoreCommitted(document, modified);
            string rollback = rollbackSucceeded ? string.Empty : ": ROLLBACK_FAILED";
            return OperationResponse<PanelCladdingCurveTemplateResult>.Fail(
                $"PANEL_CLADDING_CURVE_TEMPLATE_FAILED: {exception.Message}{rollback}");
        }
        finally
        {
            if (undoRecord != 0U)
            {
                document.EndUndoRecord(undoRecord);
            }
        }
    }

    private static OperationResponse<PanelCladdingCurveTemplateResult> Success(
        PanelCladdingCurveTemplatePlan plan,
        IReadOnlyList<Guid> selectedIds,
        IReadOnlyList<Guid> updatedIds,
        IReadOnlyList<PanelCladdingCheckIssue> skipped)
    {
        var skippedIds = skipped.Select(issue => issue.PanelObjectId).ToHashSet();
        return OperationResponse<PanelCladdingCurveTemplateResult>.Ok(new PanelCladdingCurveTemplateResult
        {
            Priority = plan.Priority,
            SelectedPanelIds = selectedIds,
            UpdatedPanelIds = updatedIds,
            SkippedPanelIds = selectedIds.Where(skippedIds.Contains).ToArray(),
            Issues = skipped,
            MergeRunCount = plan.Panels.Where(panel => !skippedIds.Contains(panel.ObjectId))
                .Sum(panel => panel.MergeRuns.Count)
        });
    }

    private static void DeleteUserTextCaseInsensitive(ObjectAttributes attributes, string requestedKey)
    {
        string?[] keys = attributes.GetUserStrings()?.AllKeys ?? Array.Empty<string?>();
        foreach (string? key in keys)
        {
            if (key is not null && string.Equals(key, requestedKey, StringComparison.OrdinalIgnoreCase))
            {
                attributes.DeleteUserString(key);
            }
        }
    }

    private static bool UserTextEquals(ObjectAttributes first, ObjectAttributes second)
    {
        IReadOnlyDictionary<string, string> firstText = ReadUserText(first);
        IReadOnlyDictionary<string, string> secondText = ReadUserText(second);
        return firstText.Count == secondText.Count && firstText.All(pair =>
            secondText.TryGetValue(pair.Key, out string? value) &&
            string.Equals(pair.Value, value, StringComparison.Ordinal));
    }

    private static IReadOnlyDictionary<string, string> ReadUserText(ObjectAttributes attributes)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var values = attributes.GetUserStrings();
        if (values?.AllKeys is null)
        {
            return result;
        }
        foreach (string? key in values.AllKeys)
        {
            if (!string.IsNullOrWhiteSpace(key))
            {
                result[key] = values[key] ?? string.Empty;
            }
        }
        return result;
    }

    private static bool RestoreCommitted(
        RhinoDoc document,
        IReadOnlyList<PreparedPanelMutation> modified)
    {
        bool succeeded = true;
        for (int index = modified.Count - 1; index >= 0; index--)
        {
            PreparedPanelMutation mutation = modified[index];
            RhinoObject? current = document.Objects.FindId(mutation.Object.Id);
            if (current is null ||
                !document.Objects.ModifyAttributes(current, mutation.Original, quiet: true))
            {
                succeeded = false;
            }
        }
        return succeeded;
    }

    private static OperationResponse<RhinoDoc> ResolveDocument(string filePath)
    {
        RhinoDoc? document = RhinoDoc.ActiveDoc;
        if (document is null)
        {
            return OperationResponse<RhinoDoc>.Fail("NO_ACTIVE_DOCUMENT");
        }
        if (string.IsNullOrWhiteSpace(document.Path))
        {
            return OperationResponse<RhinoDoc>.Fail("ACTIVE_DOC_UNSAVED");
        }
        try
        {
            if (!string.Equals(
                    Path.GetFullPath(document.Path).TrimEnd(Path.DirectorySeparatorChar),
                    Path.GetFullPath(filePath).TrimEnd(Path.DirectorySeparatorChar),
                    StringComparison.OrdinalIgnoreCase))
            {
                return OperationResponse<RhinoDoc>.Fail("FILE_NOT_ACTIVE");
            }
        }
        catch (Exception exception)
        {
            return OperationResponse<RhinoDoc>.Fail($"DOCUMENT_PATH_INVALID: {exception.Message}");
        }
        return OperationResponse<RhinoDoc>.Ok(document);
    }

    private sealed record PreparedPanelMutation(
        RhinoObject Object,
        ObjectAttributes Original,
        ObjectAttributes Proposed);
}
