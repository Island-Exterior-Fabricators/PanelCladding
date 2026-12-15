extern alias rhinocommon;

using System.Runtime.InteropServices;
using System.Windows.Interop;
using PanelCladdingEditor.Application.Interfaces;
using PanelCladdingEditor.Application.Services.PanelCladding;
using PanelCladdingEditor.Contracts.Responses;
using PanelCladdingEditor.Domain.Models.PanelCladding;
using PanelCladdingEditor.Infrastructure.Rhino.Live.PanelCladding;
using Brep = rhinocommon::Rhino.Geometry.Brep;
using GetObject = rhinocommon::Rhino.Input.Custom.GetObject;
using GetResult = rhinocommon::Rhino.Input.GetResult;
using ObjectType = rhinocommon::Rhino.DocObjects.ObjectType;
using OptionToggle = rhinocommon::Rhino.Input.Custom.OptionToggle;
using Result = rhinocommon::Rhino.Commands.Result;
using RhinoApp = rhinocommon::Rhino.RhinoApp;
using RhinoCommand = rhinocommon::Rhino.Commands.Command;
using RhinoDoc = rhinocommon::Rhino.RhinoDoc;
using RunMode = rhinocommon::Rhino.Commands.RunMode;

namespace PanelCladdingEditor.UI;

[Guid("1BE39D1F-FE6E-4E82-8A2C-00E91485B71C")]
public sealed class PanelCladdingClearCommand : RhinoCommand
{
    public override string EnglishName => "PCclear";

    protected override Result RunCommand(RhinoDoc doc, RunMode mode)
    {
        if (doc is null || string.IsNullOrWhiteSpace(doc.Path))
        {
            RhinoApp.WriteLine("PCclear requires a saved active document.");
            return Result.Failure;
        }

        using var getter = new GetObject();
        getter.SetCommandPrompt("Select panel Breps to clear cladding assignments");
        getter.EnablePreSelect(enable: true, ignoreUnacceptablePreselectedObjects: true);
        getter.GeometryFilter = ObjectType.Brep;
        getter.GroupSelect = true;
        getter.SubObjectSelect = false;
        bool scripted = mode == RunMode.Scripted;
        var userDefinedValues = new OptionToggle(PanelCladdingClearOptions.Default.UserDefinedValues, "No", "Yes");
        var offsets = new OptionToggle(PanelCladdingClearOptions.Default.Offsets, "No", "Yes");
        if (scripted)
        {
            getter.AddOptionToggle("UD", ref userDefinedValues);
            getter.AddOptionToggle("HV", ref offsets);
        }
        GetResult selection;
        while ((selection = getter.GetMultiple(minimumNumber: 1, maximumNumber: 0)) == GetResult.Option)
        {
            getter.EnablePreSelect(enable: false, ignoreUnacceptablePreselectedObjects: true);
        }
        if (selection != GetResult.Object)
        {
            RhinoApp.WriteLine("Panel cladding clear selection cancelled.");
            return selection == GetResult.Cancel ? Result.Cancel : Result.Failure;
        }

        Guid[] objectIds = Enumerable.Range(0, getter.ObjectCount)
            .Select(index => getter.Object(index))
            .Where(reference => reference?.Object()?.Geometry is Brep)
            .Select(reference => reference!.ObjectId)
            .Distinct()
            .ToArray();
        if (objectIds.Length == 0)
        {
            RhinoApp.WriteLine("No panel Breps were selected.");
            return Result.Failure;
        }

        PanelCladdingClearOptions options;
        if (scripted)
        {
            options = new PanelCladdingClearOptions(userDefinedValues.CurrentValue, offsets.CurrentValue).Effective;
        }
        else
        {
            var dialog = new ClearOptionsDialog(PanelCladdingClearOptions.Default);
            new WindowInteropHelper(dialog) { Owner = RhinoApp.MainWindowHandle() };
            if (dialog.ShowDialog() != true)
            {
                RhinoApp.WriteLine("PCclear cancelled; no panel changed.");
                return Result.Cancel;
            }
            options = dialog.Options;
        }
        if (options.IsEmpty)
        {
            RhinoApp.WriteLine("PCclear: nothing ticked; no panel changed.");
            return Result.Nothing;
        }

        var keys = new PanelCladdingKeyService();
        var planning = new PanelCladdingClearPlanningService(keys);
        ILivePanelCladdingClearService clear = new LivePanelCladdingClearService(planning);
        OperationResponse<PanelCladdingClearResult> response = clear.Clear(doc.Path, objectIds, options);
        if (!response.Success || response.Data is null)
        {
            RhinoApp.WriteLine(response.Message);
            return Result.Failure;
        }

        RhinoApp.WriteLine(
            $"PCclear cleared {options.Describe()}: removed {response.Data.RemovedKeyCount} key(s) " +
            $"from {response.Data.UpdatedObjectIds.Count} of {response.Data.SelectedObjectIds.Count} selected panel(s).");
        PanelCladdingCheckReport.Write(response.Data.Issues);
        return Result.Success;
    }
}
