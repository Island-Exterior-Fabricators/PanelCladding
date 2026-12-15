extern alias rhinocommon;

using PanelCladdingEditor.Application.Services.PanelCladding;
using ObjectAttributes = rhinocommon::Rhino.DocObjects.ObjectAttributes;
using RhinoDoc = rhinocommon::Rhino.RhinoDoc;

namespace PanelCladdingEditor.Infrastructure.Rhino.Live.PanelCladding;

internal static class LivePanelOutputSettings
{
    internal static PanelCladdingOutputSettings Read(RhinoDoc document) =>
        PanelCladdingOutputSettings.Parse(
            document.Strings.GetValue(PanelCladdingOutputSettings.NamingConventionSyncDocumentKey),
            document.Strings.GetValue(PanelCladdingOutputSettings.CladdingCellKeysDocumentKey));

    internal static void Write(RhinoDoc document, PanelCladdingOutputSettings settings)
    {
        document.Strings.SetString(
            PanelCladdingOutputSettings.NamingConventionSyncDocumentKey,
            PanelCladdingOutputSettings.Serialize(settings.NamingConventionSync));
        document.Strings.SetString(
            PanelCladdingOutputSettings.CladdingCellKeysDocumentKey,
            PanelCladdingOutputSettings.Serialize(settings.CladdingCellKeys));
    }

    internal static bool Retain(RhinoDoc document, ObjectAttributes original, ObjectAttributes proposed)
    {
        PanelOutputKeyRetention retention = Read(document).Retain(
            LivePanelCladdingCidService.Read(original),
            LivePanelCladdingCidService.Read(proposed));
        foreach (string key in retention.Deletes)
        {
            proposed.DeleteUserString(key);
        }
        foreach ((string key, string value) in retention.Writes)
        {
            proposed.SetUserString(key, value);
        }
        return !retention.IsEmpty;
    }
}
