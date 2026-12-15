using PanelCladdingEditor.Contracts.Responses;
using PanelCladdingEditor.Domain.Models.PanelCladding;

namespace PanelCladdingEditor.Application.Services.PanelCladding;

public sealed class PanelCladdingClearPlanningService
{
    private readonly PanelCladdingKeyService _keys;

    public PanelCladdingClearPlanningService(PanelCladdingKeyService keys)
    {
        _keys = keys;
    }

    public OperationResponse<PanelCladdingClearPlan> CreatePlan(
        IReadOnlyList<PanelCladdingClearPanelSnapshot> panels,
        PanelCladdingClearOptions options,
        PanelCladdingOutputSettings outputs)
    {
        PanelCladdingClearPanelSnapshot[] distinctPanels = (panels ??
                Array.Empty<PanelCladdingClearPanelSnapshot>())
            .Where(panel => panel.ObjectId != Guid.Empty)
            .GroupBy(panel => panel.ObjectId)
            .Select(group => group.First())
            .ToArray();
        if (distinctPanels.Length == 0)
        {
            return OperationResponse<PanelCladdingClearPlan>.Fail(
                "PANEL_CLADDING_CLEAR_SELECTION_REQUIRED");
        }

        PanelCladdingClearOptions effective = (options ?? PanelCladdingClearOptions.Default).Effective;
        PanelCladdingOutputSettings switches = outputs ?? PanelCladdingOutputSettings.Off;
        var panelPlans = new List<PanelCladdingClearPanelPlan>(distinctPanels.Length);
        foreach (PanelCladdingClearPanelSnapshot panel in distinctPanels)
        {
            string[] cleared = panel.UserText.Keys
                .Where(key => (effective.UserDefinedValues && PanelCladdingKeyService.IsClearableUserDefinedKey(key)) ||
                    (effective.Offsets && _keys.IsOffsetKey(key)))
                .OrderBy(key => key, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (cleared.Length == 0)
            {
                panelPlans.Add(new PanelCladdingClearPanelPlan { ObjectId = panel.ObjectId });
                continue;
            }

            string[] remaining = panel.UserText.Keys.Except(cleared, StringComparer.Ordinal).ToArray();
            int horizontal = remaining.Count(key => PanelCladdingKeyService.IsHorizontalOffsetKey(key));
            int vertical = remaining.Count(key => _keys.IsOffsetKey(key) && !PanelCladdingKeyService.IsHorizontalOffsetKey(key));
            var writes = new Dictionary<string, string>(StringComparer.Ordinal);
            var outputDeletes = new List<string>();
            if (switches.CladdingCellKeys)
            {
                for (int column = 0; column <= vertical; column++)
                {
                    for (int row = 0; row <= horizontal; row++)
                    {
                        writes[PanelCladdingKeyService.GetCellKey(column, PanelCladdingKeyService.GetRowLabel(row))] =
                            PanelCladdingKeyService.PersistedBlankCellValue;
                    }
                }
                outputDeletes.AddRange(remaining.Where(key =>
                    PanelCladdingOutputSettings.IsCladdingCellKey(key) && !writes.ContainsKey(key)));
            }

            panelPlans.Add(new PanelCladdingClearPanelPlan
            {
                ObjectId = panel.ObjectId,
                ClearedKeys = cleared,
                UserTextDeletes = cleared.Concat(outputDeletes).ToArray(),
                UserTextWrites = writes,
                FrameConfiguration = switches.NamingConventionSync
                    ? PanelFrameConfigFormat.Format(new PanelCladdingTopologyState(), horizontal, vertical)
                    : string.Empty
            });
        }

        return OperationResponse<PanelCladdingClearPlan>.Ok(new PanelCladdingClearPlan
        {
            Panels = panelPlans
        });
    }
}
