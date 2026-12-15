extern alias rhinocommon;

using System.Runtime.InteropServices;
using System.Windows.Interop;
using PanelCladdingEditor.Application.Services.PanelCladding;
using PanelCladdingEditor.Infrastructure.Rhino.Live.PanelCladding;
using Result = rhinocommon::Rhino.Commands.Result;
using RhinoApp = rhinocommon::Rhino.RhinoApp;
using RhinoCommand = rhinocommon::Rhino.Commands.Command;
using RhinoDoc = rhinocommon::Rhino.RhinoDoc;
using RunMode = rhinocommon::Rhino.Commands.RunMode;

namespace PanelCladdingEditor.UI;

[Guid("4E0B7C52-9A1D-4F36-B8E2-6D3A5C19F087")]
public sealed class PanelCladdingAutoCommand : RhinoCommand
{
    public override string EnglishName => "PCauto";

    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        if (doc is null)
        {
            RhinoApp.WriteLine("PCauto requires an active document.");
            return Result.Failure;
        }

        PanelCladdingAutoAttributeSettings current = LivePanelAutoAttributes.ReadSettings(doc);
        PanelCladdingOutputSettings currentOutputs = LivePanelOutputSettings.Read(doc);
        var dialog = new AutoAttributesDialog(current, currentOutputs);
        new WindowInteropHelper(dialog) { Owner = RhinoApp.MainWindowHandle() };
        if (dialog.ShowDialog() != true)
        {
            RhinoApp.WriteLine("PCauto cancelled.");
            return Result.Cancel;
        }

        PanelCladdingAutoAttributeSettings chosen = dialog.Settings;
        PanelCladdingOutputSettings chosenOutputs = dialog.Outputs;
        bool attributesChanged = !string.Equals(chosen.Serialize(), current.Serialize(), StringComparison.Ordinal);
        bool outputsChanged = chosenOutputs != currentOutputs;
        if (!attributesChanged && !outputsChanged)
        {
            RhinoApp.WriteLine($"PCauto: unchanged, {chosen.Describe()}; {chosenOutputs.Describe()}.");
            return Result.Nothing;
        }

        if (attributesChanged)
        {
            LivePanelAutoAttributes.WriteSettings(doc, chosen);
            RhinoApp.WriteLine($"PCauto: {chosen.Describe()}; panels refresh when the command ends.");
        }
        if (outputsChanged)
        {
            LivePanelOutputSettings.Write(doc, chosenOutputs);
            RhinoApp.WriteLine($"PCauto: {chosenOutputs.Describe()}; nothing is written now: panels get the keys on their next write " +
                "and the naming convention sheet is written on the next save of the main model.");
        }
        return Result.Success;
    }
}
