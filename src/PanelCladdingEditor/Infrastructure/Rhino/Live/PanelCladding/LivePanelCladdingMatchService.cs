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

public sealed class LivePanelCladdingMatchService : ILivePanelCladdingMatchService
{
    private static readonly PanelCladdingKeyService Keys = new();
    private readonly ILivePanelCladdingRepository _repository;
    private readonly IPanelCladdingMatchPlanningService _planning;
    private readonly string _commandName;

    public LivePanelCladdingMatchService(
        ILivePanelCladdingRepository repository,
        IPanelCladdingMatchPlanningService planning,
        string commandName)
    {
        _repository = repository;
        _planning = planning;
        _commandName = commandName;
    }

    public OperationResponse<PanelCladdingMatchResult> Match(
        string filePath,
        Guid sourceObjectId,
        IReadOnlyList<Guid> targetObjectIds)
    {
        if (sourceObjectId == Guid.Empty)
        {
            return OperationResponse<PanelCladdingMatchResult>.Fail(
                "PANEL_CLADDING_MATCH_SOURCE_REQUIRED");
        }
        Guid[] targetIds = (targetObjectIds ?? Array.Empty<Guid>())
            .Where(objectId => objectId != Guid.Empty)
            .Distinct()
            .ToArray();
        if (targetIds.Length == 0)
        {
            return OperationResponse<PanelCladdingMatchResult>.Fail(
                "PANEL_CLADDING_MATCH_TARGET_REQUIRED");
        }
        targetIds = targetIds.Where(objectId => objectId != sourceObjectId).ToArray();
        if (targetIds.Length == 0)
        {
            return OperationResponse<PanelCladdingMatchResult>.Fail(
                "PANEL_CLADDING_MATCH_SOURCE_IS_TARGET");
        }

        OperationResponse<RhinoDoc> resolved = ResolveDocument(filePath);
        if (!resolved.Success || resolved.Data is null)
        {
            return OperationResponse<PanelCladdingMatchResult>.Fail(resolved.Message);
        }
        RhinoDoc document = resolved.Data;

        OperationResponse<PanelCladdingMatchPanelSnapshot> source =
            _repository.ReadMatchPanel(filePath, sourceObjectId);
        if (!source.Success || source.Data is null)
        {
            return OperationResponse<PanelCladdingMatchResult>.Fail(
                $"PANEL_CLADDING_MATCH_SOURCE_READ_FAILED: {sourceObjectId:D}: {source.Message}");
        }

        LivePanelFrameConfigNotice.Write(_commandName, sourceObjectId, Keys.FrameConfigurationWarning(source.Data.UserText));
        var issues = new List<PanelCladdingCheckIssue>();
        var targets = new List<PanelCladdingMatchPanelSnapshot>(targetIds.Length);
        foreach (Guid targetId in targetIds)
        {
            RhinoObject? targetObject = document.Objects.FindId(targetId);
            if (targetObject?.Geometry is not Brep)
            {
                issues.Add(new PanelCladdingCheckIssue(targetId, PanelCladdingCheckDotService.NotFoundStage,
                    $"PANEL_CLADDING_MATCH_TARGET_READ_FAILED: {targetId:D}: PANEL_CLADDING_BREP_NOT_FOUND"));
                continue;
            }
            if (LivePanelCladdingCheckDots.NotEditable(targetObject, "PANEL_CLADDING_MATCH_TARGET_NOT_EDITABLE")
                is { } notEditable)
            {
                issues.Add(notEditable);
                continue;
            }
            OperationResponse<PanelCladdingMatchPanelSnapshot> target =
                _repository.ReadMatchPanel(filePath, targetId);
            if (!target.Success || target.Data is null)
            {
                issues.Add(new PanelCladdingCheckIssue(targetId, PanelCladdingCheckDotService.UnreadableStage,
                    $"PANEL_CLADDING_MATCH_TARGET_READ_FAILED: {targetId:D}: {target.Message}"));
                continue;
            }
            LivePanelFrameConfigNotice.Write(_commandName, targetId, Keys.FrameConfigurationWarning(target.Data.UserText));
            targets.Add(target.Data);
        }

        IReadOnlyList<PanelCladdingMatchTargetPlan> targetPlans = Array.Empty<PanelCladdingMatchTargetPlan>();
        if (targets.Count > 0)
        {
            OperationResponse<PanelCladdingMatchPlan> planned = _planning.CreatePlan(source.Data, targets);
            if (!planned.Success || planned.Data is null)
            {
                return OperationResponse<PanelCladdingMatchResult>.Fail(planned.Message);
            }
            targetPlans = planned.Data.Targets;
            issues.AddRange(planned.Data.Issues);
        }

        var prepared = new List<PreparedTarget>(targetPlans.Count);
        foreach (PanelCladdingMatchTargetPlan targetPlan in targetPlans)
        {
            RhinoObject? rhinoObject = document.Objects.FindId(targetPlan.ObjectId);
            if (rhinoObject?.Geometry is not Brep)
            {
                issues.Add(new PanelCladdingCheckIssue(targetPlan.ObjectId, PanelCladdingCheckDotService.NotFoundStage,
                    $"PANEL_CLADDING_MATCH_TARGET_READ_FAILED: {targetPlan.ObjectId:D}: PANEL_CLADDING_BREP_NOT_FOUND"));
                continue;
            }

            ObjectAttributes original = rhinoObject.Attributes.Duplicate();
            ObjectAttributes proposed = rhinoObject.Attributes.Duplicate();
            ApplyPlannedUserText(proposed, targetPlan);
            LivePanelCladdingCidService.Normalize(document, original, proposed);
            prepared.Add(new PreparedTarget(rhinoObject, original, proposed, targetPlan));
        }

        uint undoRecord = document.BeginUndoRecord("Match Panel Cladding");
        var modified = new List<PreparedTarget>(prepared.Count);
        try
        {
            foreach (PreparedTarget target in prepared)
            {
                if (!document.Objects.ModifyAttributes(target.Object, target.Proposed, quiet: true))
                {
                    bool rollbackSucceeded = RestoreOriginalAttributes(document, modified);
                    string rollback = rollbackSucceeded ? string.Empty : ": ROLLBACK_FAILED";
                    return OperationResponse<PanelCladdingMatchResult>.Fail(
                        $"PANEL_CLADDING_MATCH_ATTRIBUTE_COMMIT_FAILED: {target.Object.Id:D}{rollback}");
                }
                RhinoObject? committed = document.Objects.FindId(target.Object.Id);
                OperationResponse verified = committed is null
                    ? OperationResponse.Fail("PANEL_CLADDING_MATCH_TARGET_MISSING_AFTER_COMMIT")
                    : PanelCladdingMatchPlanningService.ValidateAppliedUserTextPlan(
                        ReadUserText(committed.Attributes),
                        target.Plan);
                if (!verified.Success)
                {
                    if (!RestoreOriginalAttributes(document, new[] { target }))
                    {
                        bool rollbackSucceeded = RestoreOriginalAttributes(document, modified);
                        string rollback = rollbackSucceeded ? string.Empty : ": ROLLBACK_FAILED";
                        return OperationResponse<PanelCladdingMatchResult>.Fail(
                            $"PANEL_CLADDING_MATCH_ATTRIBUTE_VERIFY_FAILED: {target.Object.Id:D}: " +
                            $"{verified.Message}: TARGET_RESTORE_FAILED{rollback}");
                    }
                    issues.Add(new PanelCladdingCheckIssue(target.Object.Id, "Write check",
                        $"PANEL_CLADDING_MATCH_ATTRIBUTE_VERIFY_FAILED: {target.Object.Id:D}: {verified.Message}"));
                    continue;
                }
                modified.Add(target);
            }

            IReadOnlyList<PanelCladdingCheckIssue> skipped = PanelCladdingCheckDotService.Merge(issues);
            bool dotsChanged = false;
            OperationResponse marked = LivePanelCladdingCheckDots.Mark(
                document, _commandName, targetIds, skipped, ref dotsChanged);
            if (!marked.Success)
            {
                bool rollbackSucceeded = RestoreOriginalAttributes(document, modified);
                string rollback = rollbackSucceeded ? string.Empty : ": ROLLBACK_FAILED";
                return OperationResponse<PanelCladdingMatchResult>.Fail($"{marked.Message}{rollback}");
            }

            document.Views.Redraw();
            LivePanelCladdingCheckDots.SelectOnly(document, skipped.Select(issue => issue.PanelObjectId));
            return OperationResponse<PanelCladdingMatchResult>.Ok(new PanelCladdingMatchResult
            {
                SourceObjectId = sourceObjectId,
                UpdatedTargetIds = modified.Select(target => target.Object.Id).ToArray(),
                Issues = skipped
            });
        }
        catch (Exception ex)
        {
            bool rollbackSucceeded = RestoreOriginalAttributes(document, modified);
            string rollback = rollbackSucceeded ? string.Empty : ": ROLLBACK_FAILED";
            return OperationResponse<PanelCladdingMatchResult>.Fail(
                $"PANEL_CLADDING_MATCH_FAILED: {ex.Message}{rollback}");
        }
        finally
        {
            if (undoRecord != 0U)
            {
                document.EndUndoRecord(undoRecord);
            }
        }
    }

    private static void ApplyPlannedUserText(
        ObjectAttributes attributes,
        PanelCladdingMatchTargetPlan plan)
    {
        string?[] existingKeys = attributes.GetUserStrings()?.AllKeys ?? Array.Empty<string?>();
        IReadOnlyDictionary<string, string> current = ReadUserText(attributes);
        IReadOnlyDictionary<string, string> desired =
            PanelCladdingMatchPlanningService.ApplyUserTextPlan(current, plan);
        foreach (string? key in existingKeys)
        {
            if (key is not null && (!desired.ContainsKey(key) ||
                plan.UserTextDeletes.Contains(key, StringComparer.OrdinalIgnoreCase)))
            {
                attributes.DeleteUserString(key);
            }
        }
        foreach ((string key, string value) in desired)
        {
            attributes.SetUserString(key, value);
        }
    }

    private static IReadOnlyDictionary<string, string> ReadUserText(ObjectAttributes attributes)
    {
        string?[] keys = attributes.GetUserStrings()?.AllKeys ?? Array.Empty<string?>();
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (string? key in keys)
        {
            if (!string.IsNullOrWhiteSpace(key))
            {
                result[key] = attributes.GetUserString(key) ?? string.Empty;
            }
        }
        return result;
    }

    private static bool RestoreOriginalAttributes(
        RhinoDoc document,
        IReadOnlyList<PreparedTarget> modified)
    {
        bool succeeded = true;
        for (int index = modified.Count - 1; index >= 0; index--)
        {
            PreparedTarget target = modified[index];
            RhinoObject? current = document.Objects.FindId(target.Object.Id);
            succeeded &= current is not null &&
                document.Objects.ModifyAttributes(current, target.Original, quiet: true);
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
        catch (Exception ex)
        {
            return OperationResponse<RhinoDoc>.Fail($"DOCUMENT_PATH_INVALID: {ex.Message}");
        }
        return OperationResponse<RhinoDoc>.Ok(document);
    }

    private sealed record PreparedTarget(
        RhinoObject Object,
        ObjectAttributes Original,
        ObjectAttributes Proposed,
        PanelCladdingMatchTargetPlan Plan);
}
