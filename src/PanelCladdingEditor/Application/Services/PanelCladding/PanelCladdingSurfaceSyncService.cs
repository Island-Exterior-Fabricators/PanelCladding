using PanelCladdingEditor.Application.Interfaces;
using PanelCladdingEditor.Contracts.Responses;
using PanelCladdingEditor.Domain.Models.PanelCladding;

namespace PanelCladdingEditor.Application.Services.PanelCladding;

public sealed class PanelCladdingSurfaceSyncService : IPanelCladdingSurfaceSyncService
{
    private readonly ILivePanelCladdingSurfaceSyncRepository _liveRepository;
    private readonly PanelCladdingKeyService _keys = new();
    private readonly PanelCladdingRegionService _regions;
    private readonly PanelCladdingSurfaceSyncPlanningService _planning;

    public PanelCladdingSurfaceSyncService(
        ILivePanelCladdingSurfaceSyncRepository liveRepository,
        PanelCladdingTypeSignatureService signatureService,
        PanelCladdingSurfaceSyncPlanningService planning)
    {
        _liveRepository = liveRepository;
        _ = signatureService;
        _regions = new PanelCladdingRegionService(_keys);
        _planning = planning;
    }

    public PanelCladdingSurfaceSyncService(
        ILivePanelCladdingSurfaceSyncRepository liveRepository,
        IPanelCladdingWorkbookRepository workbookRepository,
        IPanelPreviewRenderer previewRenderer,
        PanelCladdingTypeSignatureService signatureService,
        PanelCladdingSurfaceSyncPlanningService planning)
        : this(liveRepository, signatureService, planning)
    {
        _ = workbookRepository;
        _ = previewRenderer;
    }

    public OperationResponse<PanelCladdingSurfaceSyncResult> Sync(
        string filePath,
        IReadOnlyList<Guid> panelObjectIds,
        string workbookPath,
        bool allowCreateWorkbook,
        PanelCladdingObjectScope scope)
    {
        _ = allowCreateWorkbook;
        OperationResponse<PanelCladdingSurfaceSyncSnapshot> read =
            _liveRepository.Read(filePath, panelObjectIds, scope);
        if (!read.Success || read.Data is null)
        {
            return OperationResponse<PanelCladdingSurfaceSyncResult>.Fail(read.Message);
        }

        OperationResponse<PanelCladdingSurfaceSyncPlan> planned = _planning.CreatePlan(read.Data);
        if (!planned.Success || planned.Data is null)
        {
            return OperationResponse<PanelCladdingSurfaceSyncResult>.Fail(planned.Message);
        }
        PanelCladdingSurfaceSyncPlan plan = planned.Data;
        var issues = plan.Issues.ToList();
        var persistedCellValues = new Dictionary<Guid, IReadOnlyDictionary<string, string>>();
        foreach (PanelCladdingSurfaceSyncPanelPlan panel in plan.Panels
                     .Where(panel => panel.CladdingChanged || panel.NameChanged))
        {
            OperationResponse<IReadOnlyDictionary<string, string>> persisted = PreparePanelWrite(panel);
            if (!persisted.Success || persisted.Data is null)
            {
                issues.Add(new PanelCladdingSurfaceSyncIssue
                {
                    PanelObjectId = panel.ObjectId,
                    PanelId = panel.PanelId,
                    Message = persisted.Message
                });
                continue;
            }
            persistedCellValues[panel.ObjectId] = persisted.Data;
        }

        var skippedIds = issues.Select(issue => issue.PanelObjectId).Where(id => id != Guid.Empty).ToHashSet();
        PanelCladdingSurfaceSyncPanelPlan[] changedPanels = plan.Panels
            .Where(panel => (panel.CladdingChanged || panel.NameChanged) && !skippedIds.Contains(panel.ObjectId))
            .ToArray();
        PanelCladdingSurfaceSyncSurfacePlan[] changedSurfaces = plan.Surfaces
            .Where(surface => surface.MetadataChanged && !skippedIds.Contains(surface.PanelObjectId))
            .ToArray();
        PanelCladdingSurfaceSyncCurvePlan[] changedCurves = plan.Curves
            .Where(curve => curve.MetadataChanged && !skippedIds.Contains(curve.PanelObjectId))
            .ToArray();
        Guid[] skippedPanelIds = issues
            .Select(issue => issue.PanelObjectId)
            .Where(objectId => objectId != Guid.Empty)
            .Distinct()
            .ToArray();

        var panelWrites = new List<PanelCladdingSurfaceSyncPanelWrite>(changedPanels.Length);
        foreach (PanelCladdingSurfaceSyncPanelPlan panel in changedPanels)
        {
            panelWrites.Add(new PanelCladdingSurfaceSyncPanelWrite
            {
                ObjectId = panel.ObjectId,
                ExpectedGeometryFingerprint = panel.Layout.GeometryFingerprint,
                HorizontalOffsets = panel.Layout.HorizontalOffsets,
                VerticalOffsets = panel.Layout.VerticalOffsets,
                Topology = panel.Layout.Topology,
                CellValues = persistedCellValues[panel.ObjectId],
                CladdingLogic = panel.CladdingLogic,
                WritesCladding = panel.WritesCladding,
                UnitWidth = PanelCladdingKeyService.FormatUnitDimension(panel.Layout.Width),
                UnitHeight = PanelCladdingKeyService.FormatUnitDimension(panel.Layout.Height),
                UnitDimension = $"{PanelCladdingKeyService.FormatUnitDimension(panel.Layout.Width)}x{PanelCladdingKeyService.FormatUnitDimension(panel.Layout.Height)}"
            });
        }

        string associatedWorkbook = string.IsNullOrWhiteSpace(read.Data.WorkbookPath)
            ? workbookPath
            : read.Data.WorkbookPath;
        return _liveRepository.Commit(
            new PanelCladdingSurfaceSyncCommitRequest
            {
                Scope = plan.Scope,
                FilePath = filePath,
                WorkbookPath = associatedWorkbook,
                SelectedPanelIds = plan.SelectedPanelIds,
                SkippedPanelIds = skippedPanelIds,
                Issues = issues,
                RemovedWorkbookTypeCodes = Array.Empty<string>(),
                SurfaceWrites = changedSurfaces,
                CurveWrites = changedCurves,
                PanelWrites = panelWrites
            },
            () => OperationResponse.Ok("No workbook type sheets are generated."),
            Array.Empty<PanelCladdingSurfaceSyncTypeResult>(),
            plan.Surfaces.Count,
            plan.Curves.Count);
    }

    private OperationResponse<IReadOnlyDictionary<string, string>> PreparePanelWrite(
        PanelCladdingSurfaceSyncPanelPlan panel)
    {
        if (!panel.Layout.CanSave)
        {
            return OperationResponse<IReadOnlyDictionary<string, string>>.Fail(
                $"PANEL_CLADDING_UNSUPPORTED_PROJECTION: {panel.Layout.GeometryDiagnostic}");
        }
        OperationResponse<PanelCladdingTopologyPayloads> topology = _keys.EncodeTopology(
            panel.Layout.Topology, panel.Layout.HorizontalOffsets.Count, panel.Layout.VerticalOffsets.Count);
        if (!topology.Success)
        {
            return OperationResponse<IReadOnlyDictionary<string, string>>.Fail(topology.Message);
        }
        if (!panel.WritesCladding)
        {
            return OperationResponse<IReadOnlyDictionary<string, string>>.Ok(new Dictionary<string, string>());
        }
        OperationResponse<PanelCladdingRegionSet> regions = _regions.Resolve(panel.Layout.Cells, panel.CellValues);
        if (!regions.Success)
        {
            return OperationResponse<IReadOnlyDictionary<string, string>>.Fail(
                $"PANEL_CLADDING_SURFACE_SYNC_CELL_GRAPH_INVALID: {panel.ObjectId:D}: {regions.Message}");
        }

        OperationResponse<IReadOnlyDictionary<string, string>> persisted =
            BuildPersistedCellValues(panel.Layout, panel.CellValues);
        return persisted.Success && persisted.Data is not null
            ? persisted
            : OperationResponse<IReadOnlyDictionary<string, string>>.Fail(
                $"PANEL_CLADDING_SURFACE_SYNC_CELL_GRAPH_INVALID: {panel.ObjectId:D}: {persisted.Message}");
    }

    public static OperationResponse<IReadOnlyDictionary<string, string>> BuildPersistedCellValues(
        PanelCladdingLayout layout,
        IReadOnlyDictionary<string, string> plannedCellValues)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (PanelCladdingCell cell in layout.Cells
            .OrderBy(item => item.Column)
            .ThenBy(item => item.Row))
        {
            if (plannedCellValues is null ||
                !plannedCellValues.TryGetValue(cell.UserTextKey, out string? value))
            {
                return OperationResponse<IReadOnlyDictionary<string, string>>.Fail(
                    $"PANEL_CLADDING_SURFACE_SYNC_CELL_VALUE_MISSING: {cell.ShortLabel} ({cell.UserTextKey})");
            }
            result[cell.UserTextKey] = PanelCladdingKeyService.EncodeCellValueForStorage(value);
        }
        return OperationResponse<IReadOnlyDictionary<string, string>>.Ok(result);
    }

    public static OperationResponse ValidateAppliedPanelCellValues(
        IReadOnlyDictionary<string, string> current,
        PanelCladdingSurfaceSyncPanelWrite plannedWrite)
    {
        var actual = new Dictionary<string, string>(
            current ?? new Dictionary<string, string>(),
            StringComparer.OrdinalIgnoreCase);
        foreach ((string key, string expected) in plannedWrite.CellValues ??
            new Dictionary<string, string>())
        {
            if (!actual.TryGetValue(key, out string? value) ||
                !string.Equals(value, expected, StringComparison.Ordinal))
            {
                return OperationResponse.Fail(
                    $"PANEL_CLADDING_SURFACE_SYNC_CELL_WRITE_MISMATCH: {key}: " +
                    $"expected '{expected}', actual '{value ?? "<missing>"}'");
            }
        }
        if (!plannedWrite.WritesCladding)
        {
            return OperationResponse.Ok();
        }
        if (!actual.TryGetValue(PanelCladdingKeyService.CladdingLogicKey, out string? logic) ||
            !string.Equals(logic, plannedWrite.CladdingLogic, StringComparison.Ordinal))
        {
            return OperationResponse.Fail(
                $"PANEL_CLADDING_SURFACE_SYNC_LOGIC_WRITE_MISMATCH: " +
                $"expected '{plannedWrite.CladdingLogic}', actual '{logic ?? "<missing>"}'");
        }
        return OperationResponse.Ok();
    }
}
