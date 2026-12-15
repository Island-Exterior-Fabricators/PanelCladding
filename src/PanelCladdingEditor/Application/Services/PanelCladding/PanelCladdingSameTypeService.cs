using PanelCladdingEditor.Contracts.Responses;
using PanelCladdingEditor.Domain.Models.PanelCladding;

namespace PanelCladdingEditor.Application.Services.PanelCladding;

public sealed class PanelCladdingSameTypeService
{
    private readonly PanelCladdingKeyService _keys = new();

    public string CladdingSignature(IReadOnlyDictionary<string, string> userText)
    {
        if (userText is null || !PanelCladdingKeyService.IsCladdingConfigured(userText))
        {
            return string.Empty;
        }
        var values = _keys.ReadCladdingCellValues(userText);
        if (!values.Success || values.Data is null || values.Data.Count == 0)
        {
            return string.Empty;
        }

        var valueByLabel = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach ((string key, string value) in values.Data)
        {
            string label = CellLabel(key);
            if (label.Length == 0 || !valueByLabel.TryAdd(label, _keys.NormalizeCladdingValue(value)))
            {
                return string.Empty;
            }
        }

        var rootByLabel = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string label in valueByLabel.Keys)
        {
            string? root = ResolveRoot(label, valueByLabel);
            if (root is null)
            {
                return string.Empty;
            }
            rootByLabel[label] = root;
        }
        var regionNameByRoot = rootByLabel
            .GroupBy(item => item.Value, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group.Select(item => item.Key).Min(StringComparer.Ordinal)!,
                StringComparer.Ordinal);

        return string.Join(";", rootByLabel
            .OrderBy(item => item.Key, StringComparer.Ordinal)
            .Select(item =>
            {
                string material = valueByLabel[item.Value];
                return material.Length == 0
                    ? $"{item.Key}="
                    : $"{item.Key}={material}@{regionNameByRoot[item.Value]}";
            }));
    }

    public string FrameConfigSignature(IReadOnlyDictionary<string, string> userText)
    {
        if (userText is null)
        {
            return string.Empty;
        }
        OperationResponse<string> canonical = _keys.ReadCanonicalFrameConfiguration(userText);
        return canonical.Success ? canonical.Data ?? string.Empty : string.Empty;
    }

    public PanelSameTypeGroups Find(
        Guid panelObjectId,
        IReadOnlyDictionary<string, string> panelUserText,
        IEnumerable<PanelSameTypeCandidate> candidates)
    {
        string cladding = CladdingSignature(panelUserText);
        string frameConfig = FrameConfigSignature(panelUserText);
        var sameCladding = new List<Guid>();
        var sameExtrusion = new List<Guid>();
        int claddingNotEditable = 0;
        int extrusionNotEditable = 0;
        var seen = new HashSet<Guid> { panelObjectId, Guid.Empty };
        foreach (PanelSameTypeCandidate candidate in candidates ?? Array.Empty<PanelSameTypeCandidate>())
        {
            if (!seen.Add(candidate.ObjectId))
            {
                continue;
            }
            if (cladding.Length > 0 &&
                string.Equals(CladdingSignature(candidate.UserText), cladding, StringComparison.Ordinal))
            {
                sameCladding.Add(candidate.ObjectId);
                if (!candidate.Editable) claddingNotEditable++;
            }
            if (frameConfig.Length > 0 &&
                string.Equals(FrameConfigSignature(candidate.UserText), frameConfig, StringComparison.Ordinal))
            {
                sameExtrusion.Add(candidate.ObjectId);
                if (!candidate.Editable) extrusionNotEditable++;
            }
        }
        return new PanelSameTypeGroups
        {
            PanelObjectId = panelObjectId,
            CladdingSignature = cladding,
            FrameConfigSignature = frameConfig,
            SameCladding = sameCladding,
            SameExtrusion = sameExtrusion,
            SameCladdingNotEditable = claddingNotEditable,
            SameExtrusionNotEditable = extrusionNotEditable
        };
    }

    public static PanelSameTypeApplyPlan PlanApply(
        PanelCladdingSaveScope scope,
        PanelSameTypeGroups groups,
        bool gridCountChanged)
    {
        bool cladding = scope is PanelCladdingSaveScope.Cladding or PanelCladdingSaveScope.Both;
        bool extrusion = scope is PanelCladdingSaveScope.Extrusions or PanelCladdingSaveScope.Both;
        groups ??= PanelSameTypeGroups.Empty;
        return new PanelSameTypeApplyPlan
        {
            Scope = scope,
            CladdingTargets = cladding ? groups.SameCladding : Array.Empty<Guid>(),
            ExtrusionTargets = extrusion ? groups.SameExtrusion : Array.Empty<Guid>(),
            CladdingNotEditable = cladding ? groups.SameCladdingNotEditable : 0,
            ExtrusionNotEditable = extrusion ? groups.SameExtrusionNotEditable : 0,
            GridCountChanged = gridCountChanged
        };
    }

    public static string ConfirmationMessage(PanelSameTypeApplyPlan plan)
    {
        if (plan.Blocked)
        {
            return "The H/V counts of this panel changed, so its configuration no longer fits the grids of the " +
                "panels of the same type, which keep their own offsets.\n\n" +
                "Batch apply is not possible for this change. Save this panel only, or cancel.";
        }
        var lines = new List<string>();
        if (plan.CladdingTargets.Count > 0)
        {
            lines.Add($"Also apply the cladding to {Count(plan.CladdingTargets.Count)} with the same cladding" +
                Skipped(plan.CladdingNotEditable) + ".");
        }
        if (plan.ExtrusionTargets.Count > 0)
        {
            lines.Add($"Also apply the extrusions to {Count(plan.ExtrusionTargets.Count)} with the same extrusion" +
                Skipped(plan.ExtrusionNotEditable) + ".");
        }
        lines.Add(string.Empty);
        lines.Add("The other panels keep their own dimensions and offsets. One Undo reverts the whole save.");
        return string.Join("\n", lines);
    }

    public static string CountLabel(PanelSameTypeGroups groups, PanelSameTypeKind kind)
    {
        int count = (groups ?? PanelSameTypeGroups.Empty).For(kind).Count;
        return kind == PanelSameTypeKind.Cladding
            ? $"{count} same cladding"
            : $"{count} same extrusion";
    }

    private static string Count(int count) => count == 1 ? "1 panel" : $"{count} panels";

    private static string Skipped(int notEditable) => notEditable switch
    {
        0 => string.Empty,
        1 => " (1 locked or hidden panel will be skipped)",
        _ => $" ({notEditable} locked or hidden panels will be skipped)"
    };

    private static string? ResolveRoot(string label, IReadOnlyDictionary<string, string> valueByLabel)
    {
        var visited = new HashSet<string>(StringComparer.Ordinal);
        string current = label;
        while (PanelCladdingKeyService.IsCellLabelToken(valueByLabel[current]))
        {
            if (!visited.Add(current))
            {
                return null;
            }
            string parent = valueByLabel[current];
            if (!valueByLabel.ContainsKey(parent))
            {
                return null;
            }
            current = parent;
        }
        return current;
    }

    private static string CellLabel(string cellKey)
    {
        int separator = cellKey.LastIndexOf('_');
        return separator < 0 ? string.Empty : cellKey[(separator + 1)..].Trim().ToUpperInvariant();
    }
}
