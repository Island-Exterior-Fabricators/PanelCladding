extern alias rhinocommon;

using System.Drawing;
using PanelCladdingEditor.Application.Interfaces;
using Brep = rhinocommon::Rhino.Geometry.Brep;
using DisplayConduit = rhinocommon::Rhino.Display.DisplayConduit;
using DrawEventArgs = rhinocommon::Rhino.Display.DrawEventArgs;
using RhinoDoc = rhinocommon::Rhino.RhinoDoc;
using RhinoObject = rhinocommon::Rhino.DocObjects.RhinoObject;
using RhinoViewport = rhinocommon::Rhino.Display.RhinoViewport;

namespace PanelCladdingEditor.Infrastructure.Rhino;

public sealed class LivePanelViewportHighlight : DisplayConduit, IPanelViewportHighlight
{
    public const int PrimaryUnderlayThickness = 6;
    public const int PrimaryThickness = 3;
    public const int CompanionThickness = 2;
    private static readonly Color PrimaryUnderlayColor = Color.FromArgb(25, 55, 65);
    private static readonly Color PrimaryColor = Color.FromArgb(255, 0, 0);
    private static readonly Color CompanionColor = Color.FromArgb(0, 230, 255);

    private uint _documentSerial;
    private Guid _objectId;
    private Guid[] _companions = Array.Empty<Guid>();
    private bool _visible;
    private bool _disposed;

    public void SetTarget(uint documentRuntimeSerialNumber, Guid objectId)
    {
        if (_disposed) return;
        uint previousDocument = _documentSerial;
        _documentSerial = documentRuntimeSerialNumber;
        _objectId = objectId;
        if (previousDocument != _documentSerial) _companions = Array.Empty<Guid>();
        UpdateEnabled();
        Redraw(previousDocument);
        if (previousDocument != _documentSerial) Redraw(_documentSerial);
    }

    public void SetCompanions(uint documentRuntimeSerialNumber, IReadOnlyCollection<Guid> objectIds)
    {
        if (_disposed) return;
        Guid[] companions = documentRuntimeSerialNumber == _documentSerial
            ? (objectIds ?? Array.Empty<Guid>()).Where(id => id != Guid.Empty).Distinct().ToArray()
            : Array.Empty<Guid>();
        if (companions.SequenceEqual(_companions)) return;
        _companions = companions;
        Redraw(_documentSerial);
    }

    public void SetVisible(bool visible)
    {
        if (_disposed || _visible == visible) return;
        _visible = visible;
        UpdateEnabled();
        Redraw(_documentSerial);
    }

    protected override void DrawForeground(DrawEventArgs e)
    {
        if (_disposed || !_visible || e.RhinoDoc is not { } doc ||
            doc.RuntimeSerialNumber != _documentSerial) return;

        foreach (Guid companionId in _companions)
        {
            if (companionId == _objectId || Drawable(doc, companionId, e.Viewport) is not { } companion) continue;
            foreach (var edge in companion.Edges)
            {
                e.Display.DrawCurve(edge, CompanionColor, CompanionThickness);
            }
        }

        if (Drawable(doc, _objectId, e.Viewport) is not { } brep) return;
        foreach (var edge in brep.Edges)
        {
            e.Display.DrawCurve(edge, PrimaryUnderlayColor, PrimaryUnderlayThickness);
        }
        foreach (var edge in brep.Edges)
        {
            e.Display.DrawCurve(edge, PrimaryColor, PrimaryThickness);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Enabled = false;
        Redraw(_documentSerial);
        _documentSerial = 0;
        _objectId = Guid.Empty;
        _companions = Array.Empty<Guid>();
    }

    private static Brep? Drawable(RhinoDoc doc, Guid objectId, RhinoViewport viewport)
    {
        RhinoObject? panel = doc.Objects.FindId(objectId);
        return panel is null || panel.IsDeleted || !panel.Visible ||
            !panel.IsActiveInViewport(viewport) || panel.Geometry is not Brep brep
            ? null
            : brep;
    }

    private void UpdateEnabled() =>
        Enabled = _visible && _documentSerial != 0 && _objectId != Guid.Empty;

    private static void Redraw(uint serial)
    {
        if (serial != 0) RhinoDoc.FromRuntimeSerialNumber(serial)?.Views.Redraw();
    }
}
