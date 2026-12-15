extern alias rhinocommon;

using PanelCladdingEditor.Application.Services.PanelCladding;
using RhinoDoc = rhinocommon::Rhino.RhinoDoc;

namespace PanelCladdingEditor.Infrastructure.Rhino.Live.PanelCladding;

internal static class LivePanelNamingFormat
{
    public const string DocumentKey = PanelNamingFormat.PropertyName;

    internal static PanelNamingFormat ForDocument(RhinoDoc document) => Recorded(document) ?? PanelNamingFormat.Legacy;

    internal static bool IsRecorded(RhinoDoc document) => Recorded(document) is not null;

    internal static void Record(RhinoDoc document, PanelNamingFormat format)
    {
        if (document.Strings.GetValue(DocumentKey) != format.Serialize())
        {
            document.Strings.SetString(DocumentKey, format.Serialize());
        }
    }

    private static PanelNamingFormat? Recorded(RhinoDoc document)
    {
        string? text = document.Strings.GetValue(DocumentKey);
        return string.IsNullOrWhiteSpace(text) ? null : PanelNamingFormat.Parse(text).Data;
    }
}
