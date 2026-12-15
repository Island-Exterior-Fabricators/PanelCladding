namespace PanelCladdingEditor.Domain.Models.PanelCladding;

public enum PanelSameTypeKind
{
    Cladding,
    Extrusion
}

public sealed class PanelSameTypeCandidate
{
    public Guid ObjectId { get; init; }
    public IReadOnlyDictionary<string, string> UserText { get; init; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    public bool Editable { get; init; } = true;
}

public sealed class PanelSameTypeGroups
{
    public static PanelSameTypeGroups Empty { get; } = new();

    public Guid PanelObjectId { get; init; }
    public string CladdingSignature { get; init; } = string.Empty;
    public string FrameConfigSignature { get; init; } = string.Empty;
    public IReadOnlyList<Guid> SameCladding { get; init; } = Array.Empty<Guid>();
    public IReadOnlyList<Guid> SameExtrusion { get; init; } = Array.Empty<Guid>();
    public int SameCladdingNotEditable { get; init; }
    public int SameExtrusionNotEditable { get; init; }

    public IReadOnlyList<Guid> For(PanelSameTypeKind kind) =>
        kind == PanelSameTypeKind.Cladding ? SameCladding : SameExtrusion;
}

public sealed class PanelSameTypeApplyPlan
{
    public PanelCladdingSaveScope Scope { get; init; }
    public IReadOnlyList<Guid> CladdingTargets { get; init; } = Array.Empty<Guid>();
    public IReadOnlyList<Guid> ExtrusionTargets { get; init; } = Array.Empty<Guid>();
    public int CladdingNotEditable { get; init; }
    public int ExtrusionNotEditable { get; init; }
    public bool GridCountChanged { get; init; }

    public bool HasTargets => CladdingTargets.Count > 0 || ExtrusionTargets.Count > 0;
    public bool Blocked => HasTargets && GridCountChanged;
}

public enum PanelSameTypeApplyChoice
{
    Cancel,
    SaveAndApply,
    SaveThisPanelOnly
}

public sealed class PanelSameTypeApplyResult
{
    public IReadOnlyList<Guid> UpdatedCladdingTargets { get; init; } = Array.Empty<Guid>();
    public IReadOnlyList<Guid> UpdatedExtrusionTargets { get; init; } = Array.Empty<Guid>();
    public IReadOnlyList<PanelCladdingCheckIssue> Issues { get; init; } = Array.Empty<PanelCladdingCheckIssue>();
    public PanelCladdingSaveResult? Saved { get; init; }
}
