extern alias rhinocommon;

using PanelCladdingEditor.Application.Interfaces;
using PanelCladdingEditor.Application.Services.PanelCladding;
using PanelCladdingEditor.Contracts.Responses;
using PanelCladdingEditor.Domain.Models.PanelCladding;
using Brep = rhinocommon::Rhino.Geometry.Brep;
using ObjectAttributes = rhinocommon::Rhino.DocObjects.ObjectAttributes;
using ObjectEnumeratorSettings = rhinocommon::Rhino.DocObjects.ObjectEnumeratorSettings;
using ObjectType = rhinocommon::Rhino.DocObjects.ObjectType;
using RhinoApp = rhinocommon::Rhino.RhinoApp;
using RhinoDoc = rhinocommon::Rhino.RhinoDoc;
using RhinoObject = rhinocommon::Rhino.DocObjects.RhinoObject;

namespace PanelCladdingEditor.Infrastructure.Rhino.Live.PanelCladding;

public sealed class LivePanelSameTypeService : ILivePanelSameTypeService
{
    public const string UndoRecordName = "Save Panel Cladding (Same Type)";
    public const string CladdingCommandName = "PCeditor cladding";
    public const string ExtrusionCommandName = "PCeditor extrusions";

    private readonly ILivePanelCladdingRepository _repository;
    private readonly PanelCladdingKeyService _keys;

    public LivePanelSameTypeService(ILivePanelCladdingRepository repository, PanelCladdingKeyService keys)
    {
        _repository = repository;
        _keys = keys;
    }

    public OperationResponse<IReadOnlyList<PanelSameTypeCandidate>> ReadPanels(string filePath)
    {
        OperationResponse<RhinoDoc> resolved = ResolveDocument(filePath);
        if (!resolved.Success || resolved.Data is null)
        {
            return OperationResponse<IReadOnlyList<PanelSameTypeCandidate>>.Fail(resolved.Message);
        }
        RhinoDoc document = resolved.Data;
        string project = PanelCladdingProjectService.CodeFromDocumentPath(document.Path);
        var panels = new List<PanelSameTypeCandidate>();
        foreach (RhinoObject rhinoObject in document.Objects.GetObjectList(new ObjectEnumeratorSettings
                 {
                     NormalObjects = true,
                     LockedObjects = true,
                     HiddenObjects = true,
                     ActiveObjects = true,
                     ReferenceObjects = true,
                     ObjectTypeFilter = ObjectType.Surface | ObjectType.Brep
                 }))
        {
            if (rhinoObject.IsDeleted || rhinoObject.Geometry is not Brep) continue;
            int layerIndex = rhinoObject.Attributes.LayerIndex;
            string layerPath = layerIndex >= 0 ? document.Layers[layerIndex]?.FullPath ?? string.Empty : string.Empty;
            if (!PanelCladdingExtrusionPlanningService.IsPanelLayerPath(layerPath, project)) continue;
            panels.Add(new PanelSameTypeCandidate
            {
                ObjectId = rhinoObject.Id,
                UserText = ReadUserText(rhinoObject.Attributes),
                Editable = LivePanelCladdingCheckDots.NotEditable(rhinoObject, string.Empty) is null
            });
        }
        return OperationResponse<IReadOnlyList<PanelSameTypeCandidate>>.Ok(panels);
    }

    public OperationResponse<PanelSameTypeApplyResult> SaveAndApply(
        string filePath,
        Guid sourceObjectId,
        PanelSameTypeApplyPlan plan,
        Func<OperationResponse<PanelCladdingSaveResult>> saveSource)
    {
        if (plan.Blocked)
        {
            return OperationResponse<PanelSameTypeApplyResult>.Fail(
                "PANEL_CLADDING_SAME_TYPE_GRID_CHANGED: the H/V counts changed, so the panels of the same type " +
                "cannot take this configuration.");
        }
        OperationResponse<RhinoDoc> resolved = ResolveDocument(filePath);
        if (!resolved.Success || resolved.Data is null)
        {
            return OperationResponse<PanelSameTypeApplyResult>.Fail(resolved.Message);
        }
        RhinoDoc document = resolved.Data;
        ObjectAttributes? sourceOriginal = document.Objects.FindId(sourceObjectId)?.Attributes.Duplicate();
        Guid[] claddingTargets = Targets(plan.CladdingTargets, sourceObjectId);
        Guid[] extrusionTargets = Targets(plan.ExtrusionTargets, sourceObjectId);

        uint undoRecord = document.BeginUndoRecord(UndoRecordName);
        var restore = new List<(Guid Id, ObjectAttributes Original)>();
        try
        {
            OperationResponse<PanelCladdingSaveResult> saved = saveSource();
            if (!saved.Success || saved.Data is null)
            {
                return OperationResponse<PanelSameTypeApplyResult>.Fail(saved.Message);
            }
            if (sourceOriginal is not null) restore.Add((sourceObjectId, sourceOriginal));

            var issues = new List<PanelCladdingCheckIssue>();
            IReadOnlyList<Guid> updatedCladding = Array.Empty<Guid>();
            IReadOnlyList<Guid> updatedExtrusion = Array.Empty<Guid>();
            if (claddingTargets.Length > 0)
            {
                Dictionary<Guid, ObjectAttributes> originals = Capture(document, claddingTargets);
                OperationResponse<PanelCladdingMatchResult> cladding = new LivePanelCladdingMatchService(
                        _repository, new PanelCladdingMatchPlanningService(_keys), CladdingCommandName)
                    .Match(filePath, sourceObjectId, claddingTargets);
                if (!cladding.Success || cladding.Data is null)
                {
                    return Rollback(document, restore, cladding.Message);
                }
                updatedCladding = cladding.Data.UpdatedTargetIds;
                restore.AddRange(updatedCladding
                    .Where(originals.ContainsKey)
                    .Select(id => (id, originals[id])));
                issues.AddRange(cladding.Data.Issues);
            }
            if (extrusionTargets.Length > 0)
            {
                OperationResponse<PanelCladdingMatchResult> extrusion = new LivePanelCladdingMatchService(
                        _repository, new PanelCladdingCurveMatchPlanningService(_keys), ExtrusionCommandName)
                    .Match(filePath, sourceObjectId, extrusionTargets);
                if (!extrusion.Success || extrusion.Data is null)
                {
                    return Rollback(document, restore, extrusion.Message);
                }
                updatedExtrusion = extrusion.Data.UpdatedTargetIds;
                issues.AddRange(extrusion.Data.Issues);
            }

            Guid[] written = new[] { sourceObjectId }.Concat(updatedCladding).Concat(updatedExtrusion).Distinct().ToArray();
            LivePanelCladdingCheckDots.SelectOnly(document, written);
            var result = new PanelSameTypeApplyResult
            {
                UpdatedCladdingTargets = updatedCladding,
                UpdatedExtrusionTargets = updatedExtrusion,
                Issues = issues,
                Saved = saved.Data
            };
            Report(plan, result);
            return OperationResponse<PanelSameTypeApplyResult>.Ok(result, saved.Message);
        }
        catch (Exception exception)
        {
            return Rollback(document, restore, $"PANEL_CLADDING_SAME_TYPE_APPLY_FAILED: {exception.Message}");
        }
        finally
        {
            if (undoRecord != 0U)
            {
                document.EndUndoRecord(undoRecord);
            }
        }
    }

    private static Guid[] Targets(IReadOnlyList<Guid> ids, Guid sourceObjectId) =>
        (ids ?? Array.Empty<Guid>()).Where(id => id != Guid.Empty && id != sourceObjectId).Distinct().ToArray();

    private static Dictionary<Guid, ObjectAttributes> Capture(RhinoDoc document, IEnumerable<Guid> ids)
    {
        var originals = new Dictionary<Guid, ObjectAttributes>();
        foreach (Guid id in ids)
        {
            if (document.Objects.FindId(id) is { } rhinoObject)
            {
                originals[id] = rhinoObject.Attributes.Duplicate();
            }
        }
        return originals;
    }

    private static OperationResponse<PanelSameTypeApplyResult> Rollback(
        RhinoDoc document,
        IReadOnlyList<(Guid Id, ObjectAttributes Original)> restore,
        string message)
    {
        bool restored = true;
        for (int index = restore.Count - 1; index >= 0; index--)
        {
            RhinoObject? current = document.Objects.FindId(restore[index].Id);
            restored &= current is not null &&
                document.Objects.ModifyAttributes(current, restore[index].Original, quiet: true);
        }
        document.Views.Redraw();
        return OperationResponse<PanelSameTypeApplyResult>.Fail(
            $"{message}{(restored ? ": nothing was saved" : ": ROLLBACK_FAILED")}");
    }

    private static void Report(PanelSameTypeApplyPlan plan, PanelSameTypeApplyResult result)
    {
        if (plan.CladdingTargets.Count > 0)
        {
            RhinoApp.WriteLine(
                $"PCeditor applied the cladding to {result.UpdatedCladdingTargets.Count} of " +
                $"{plan.CladdingTargets.Count} panel(s) with the same cladding.");
        }
        if (plan.ExtrusionTargets.Count > 0)
        {
            RhinoApp.WriteLine(
                $"PCeditor applied the extrusions to {result.UpdatedExtrusionTargets.Count} of " +
                $"{plan.ExtrusionTargets.Count} panel(s) with the same extrusion.");
        }
        foreach (PanelCladdingCheckIssue issue in result.Issues)
        {
            RhinoApp.WriteLine($"Skipped panel {issue.PanelObjectId:D}: {issue.Stage}: {issue.Detail}");
        }
        if (result.Issues.Count > 0)
        {
            RhinoApp.WriteLine(
                $"{result.Issues.Count} skipped panel(s) are unchanged and marked with " +
                $"\"{PanelCladdingCheckDotService.DotText}\" dots on layer \"{PanelCladdingCheckDotService.LayerPath}\".");
        }
        RhinoApp.WriteLine("The written panels are selected; run PCbake to bake them. One Undo reverts the whole save.");
    }

    private static IReadOnlyDictionary<string, string> ReadUserText(ObjectAttributes attributes)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var strings = attributes.GetUserStrings();
        foreach (string? key in strings?.AllKeys ?? Array.Empty<string?>())
        {
            if (!string.IsNullOrWhiteSpace(key))
            {
                result[key] = strings![key] ?? string.Empty;
            }
        }
        return result;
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
}
