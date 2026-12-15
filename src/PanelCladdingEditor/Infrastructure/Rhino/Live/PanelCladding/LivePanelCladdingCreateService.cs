extern alias rhinocommon;

using PanelCladdingEditor.Application.Interfaces;
using PanelCladdingEditor.Application.Services.PanelCladding;
using PanelCladdingEditor.Contracts.Responses;
using PanelCladdingEditor.Domain.Models.PanelCladding;
using Brep = rhinocommon::Rhino.Geometry.Brep;
using Curve = rhinocommon::Rhino.Geometry.Curve;
using ObjectAttributes = rhinocommon::Rhino.DocObjects.ObjectAttributes;
using RhinoDoc = rhinocommon::Rhino.RhinoDoc;
using RhinoObject = rhinocommon::Rhino.DocObjects.RhinoObject;

namespace PanelCladdingEditor.Infrastructure.Rhino.Live.PanelCladding;

public sealed class LivePanelCladdingCreateService : ILivePanelCladdingCreateService
{
    public const string CommandName = "PCcreate";

    private readonly PanelCladdingCreatePlanningService _planning;

    public LivePanelCladdingCreateService(PanelCladdingCreatePlanningService planning)
    {
        _planning = planning;
    }

    public OperationResponse<PanelCladdingCreateResult> Create(
        string filePath,
        IReadOnlyList<Guid> panelObjectIds,
        IReadOnlyList<Guid> guideCurveObjectIds)
    {
        OperationResponse<RhinoDoc> resolved = ResolveDocument(filePath);
        if (!resolved.Success || resolved.Data is null)
        {
            return OperationResponse<PanelCladdingCreateResult>.Fail(resolved.Message);
        }
        RhinoDoc document = resolved.Data;
        Guid[] panelIds = (panelObjectIds ?? Array.Empty<Guid>())
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();
        Guid[] guideIds = (guideCurveObjectIds ?? Array.Empty<Guid>())
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();
        if (panelIds.Length == 0)
        {
            return OperationResponse<PanelCladdingCreateResult>.Fail(
                "PANEL_CLADDING_CREATE_PANEL_SELECTION_REQUIRED");
        }
        if (guideIds.Length == 0)
        {
            return OperationResponse<PanelCladdingCreateResult>.Fail(
                "PANEL_CLADDING_CREATE_GUIDE_SELECTION_REQUIRED");
        }

        var guides = new List<LivePanelCladdingGuideCurve>(guideIds.Length);
        foreach (Guid guideId in guideIds)
        {
            RhinoObject? guideObject = document.Objects.FindId(guideId);
            if (guideObject?.Geometry is not Curve curve)
            {
                return OperationResponse<PanelCladdingCreateResult>.Fail(
                    $"PANEL_CLADDING_CREATE_CURVE_NOT_FOUND: {guideId:D}");
            }
            guides.Add(new LivePanelCladdingGuideCurve(guideId, curve));
        }

        var snapshots = new List<PanelCladdingCreatePanelSnapshot>(panelIds.Length);
        var issuesByPanel = new Dictionary<Guid, PanelCladdingCheckIssue>();
        foreach (Guid panelId in panelIds)
        {
            RhinoObject? panelObject = document.Objects.FindId(panelId);
            if (panelObject?.Geometry is not Brep brep)
            {
                issuesByPanel[panelId] = new PanelCladdingCheckIssue(panelId, PanelCladdingCheckDotService.NotFoundStage,
                    $"PANEL_CLADDING_CREATE_BREP_NOT_FOUND: {panelId:D}");
                continue;
            }
            if (LivePanelCladdingCheckDots.NotEditable(panelObject, "PANEL_CLADDING_CREATE_PANEL_NOT_EDITABLE")
                is { } notEditable)
            {
                issuesByPanel[panelId] = notEditable;
                continue;
            }
            OperationResponse<PanelCladdingCreatePanelSnapshot> snapshot =
                LivePanelCladdingGeometryPartitionService.BuildCreateSnapshot(
                    panelId,
                    brep,
                    guides,
                    ReadUserText(panelObject.Attributes),
                    document.ModelAbsoluteTolerance);
            if (!snapshot.Success || snapshot.Data is null)
            {
                issuesByPanel[panelId] = new PanelCladdingCheckIssue(panelId, "Panel geometry",
                    $"PANEL_CLADDING_CREATE_PANEL_INVALID: {panelId:D}: {snapshot.Message}");
                continue;
            }
            snapshots.Add(snapshot.Data);
        }

        PanelCladdingCreatePlan plan = new();
        if (snapshots.Count > 0)
        {
            OperationResponse<PanelCladdingCreatePlan> planned = _planning.CreatePlan(snapshots);
            if (!planned.Success || planned.Data is null)
            {
                return OperationResponse<PanelCladdingCreateResult>.Fail(planned.Message);
            }
            plan = planned.Data;
            foreach ((Guid panelId, string issue) in plan.SkippedPanelIds.Zip(plan.Issues))
            {
                issuesByPanel[panelId] = new PanelCladdingCheckIssue(
                    panelId, PanelCladdingCheckDotService.StageFromMessage(issue), issue);
            }
        }
        Guid[] skippedPanelIds = panelIds.Where(issuesByPanel.ContainsKey).ToArray();
        PanelCladdingCheckIssue[] issues = skippedPanelIds.Select(panelId => issuesByPanel[panelId]).ToArray();

        var prepared = new List<PreparedPanelMutation>();
        foreach (PanelCladdingCreatePanelPlan panelPlan in plan.Panels)
        {
            RhinoObject? panelObject = document.Objects.FindId(panelPlan.ObjectId);
            if (panelObject?.Geometry is not Brep)
            {
                return OperationResponse<PanelCladdingCreateResult>.Fail(
                    $"PANEL_CLADDING_CREATE_BREP_NOT_FOUND: {panelPlan.ObjectId:D}");
            }
            ObjectAttributes original = panelObject.Attributes.Duplicate();
            ObjectAttributes proposed = panelObject.Attributes.Duplicate();
            foreach (string key in panelPlan.UserTextDeletes)
            {
                proposed.DeleteUserString(key);
            }
            foreach ((string key, string value) in panelPlan.UserTextWrites)
            {
                proposed.SetUserString(key, value);
            }
            bool identityChanged = LivePanelCladdingCidService.Normalize(document, original, proposed);
            if (identityChanged || !UserTextEquals(original, proposed))
            {
                prepared.Add(new PreparedPanelMutation(panelObject, original, proposed));
            }
        }

        var modified = new List<PreparedPanelMutation>(prepared.Count);
        uint undoRecord = document.BeginUndoRecord("Create Panel Cladding Grid");
        try
        {
            foreach (PreparedPanelMutation mutation in prepared)
            {
                if (!document.Objects.ModifyAttributes(
                        mutation.Object,
                        mutation.Proposed,
                        quiet: true))
                {
                    bool rollbackSucceeded = RestoreCommitted(document, modified);
                    string rollback = rollbackSucceeded ? string.Empty : ": ROLLBACK_FAILED";
                    return OperationResponse<PanelCladdingCreateResult>.Fail(
                        $"PANEL_CLADDING_CREATE_ATTRIBUTE_COMMIT_FAILED: {mutation.Object.Id:D}{rollback}");
                }
                modified.Add(mutation);
            }
            bool dotsChanged = false;
            OperationResponse marked = LivePanelCladdingCheckDots.Mark(
                document, CommandName, panelIds, issues, ref dotsChanged);
            if (!marked.Success)
            {
                bool rollbackSucceeded = RestoreCommitted(document, modified);
                string rollback = rollbackSucceeded ? string.Empty : ": ROLLBACK_FAILED";
                return OperationResponse<PanelCladdingCreateResult>.Fail($"{marked.Message}{rollback}");
            }
        }
        catch (Exception exception)
        {
            bool rollbackSucceeded = RestoreCommitted(document, modified);
            string rollback = rollbackSucceeded ? string.Empty : ": ROLLBACK_FAILED";
            return OperationResponse<PanelCladdingCreateResult>.Fail(
                $"PANEL_CLADDING_CREATE_FAILED: {exception.Message}{rollback}");
        }
        finally
        {
            if (undoRecord != 0U)
            {
                document.EndUndoRecord(undoRecord);
            }
        }
        document.Views.Redraw();
        LivePanelCladdingCheckDots.SelectOnly(document, skippedPanelIds);

        return OperationResponse<PanelCladdingCreateResult>.Ok(new PanelCladdingCreateResult
        {
            SelectedPanelIds = panelIds,
            UpdatedPanelIds = modified.Select(mutation => mutation.Object.Id).ToArray(),
            SkippedPanelIds = skippedPanelIds,
            Issues = issues,
            HorizontalOffsetCount = plan.Panels.Sum(panel => panel.HorizontalOffsets.Count),
            VerticalOffsetCount = plan.Panels.Sum(panel => panel.VerticalOffsets.Count),
            CellCount = plan.Panels.Sum(panel => panel.CellCount),
            Warnings = plan.Panels.SelectMany(panel => panel.Warnings).ToArray()
        });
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
            return OperationResponse<RhinoDoc>.Fail(
                $"DOCUMENT_PATH_INVALID: {exception.Message}");
        }
        return OperationResponse<RhinoDoc>.Ok(document);
    }

    private static IReadOnlyDictionary<string, string> ReadUserText(ObjectAttributes attributes)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var strings = attributes.GetUserStrings();
        if (strings?.AllKeys is null)
        {
            return result;
        }
        foreach (string? key in strings.AllKeys)
        {
            if (!string.IsNullOrWhiteSpace(key))
            {
                result[key] = strings[key] ?? string.Empty;
            }
        }
        return result;
    }

    private static bool UserTextEquals(ObjectAttributes first, ObjectAttributes second)
    {
        IReadOnlyDictionary<string, string> firstText = ReadUserText(first);
        IReadOnlyDictionary<string, string> secondText = ReadUserText(second);
        return firstText.Count == secondText.Count && firstText.All(pair =>
            secondText.TryGetValue(pair.Key, out string? value) &&
            string.Equals(pair.Value, value, StringComparison.Ordinal));
    }

    private static bool RestoreCommitted(
        RhinoDoc document,
        IReadOnlyList<PreparedPanelMutation> modified)
    {
        bool succeeded = true;
        foreach (PreparedPanelMutation mutation in modified.Reverse())
        {
            RhinoObject? current = document.Objects.FindId(mutation.Object.Id);
            if (current is null ||
                !document.Objects.ModifyAttributes(current, mutation.Original, quiet: true))
            {
                succeeded = false;
            }
        }
        return succeeded;
    }

    private sealed record PreparedPanelMutation(
        RhinoObject Object,
        ObjectAttributes Original,
        ObjectAttributes Proposed);
}
