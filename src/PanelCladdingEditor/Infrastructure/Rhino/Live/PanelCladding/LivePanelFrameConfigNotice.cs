extern alias rhinocommon;

using RhinoApp = rhinocommon::Rhino.RhinoApp;

namespace PanelCladdingEditor.Infrastructure.Rhino.Live.PanelCladding;

internal static class LivePanelFrameConfigNotice
{
    internal static void Write(string command, Guid panelObjectId, string warning)
    {
        if (!string.IsNullOrWhiteSpace(warning))
        {
            RhinoApp.WriteLine($"{command} warning: panel {panelObjectId:D}: {warning}");
        }
    }
}
