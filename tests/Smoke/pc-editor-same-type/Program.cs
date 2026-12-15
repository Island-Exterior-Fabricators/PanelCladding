using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PanelCladdingEditor.Application.Interfaces;
using PanelCladdingEditor.Application.Services.PanelCladding;
using PanelCladdingEditor.Contracts.Responses;
using PanelCladdingEditor.Domain.Models.PanelCladding;
using PanelCladdingEditor.Infrastructure.PanelCladding;
using PanelCladdingEditor.UI;

namespace PcEditorSameTypeSmoke;

internal static class Program
{
    private const string Logic = "{\"0A\":\"AL-01\",\"0B\":\"0A\",\"1A\":\"GL-02\",\"1B\":\"\"}";
    private static readonly Guid Source = Guid.Parse("5A3E0000-0000-0000-0000-000000000001");
    private static readonly Guid BothGroups = Guid.Parse("5A3E0000-0000-0000-0000-000000000002");
    private static readonly Guid LegacyCladding = Guid.Parse("5A3E0000-0000-0000-0000-000000000003");
    private static readonly Guid SameCodeOnly = Guid.Parse("5A3E0000-0000-0000-0000-000000000004");
    private static readonly Guid LockedCladding = Guid.Parse("5A3E0000-0000-0000-0000-000000000005");
    private static readonly Guid Unconfigured = Guid.Parse("5A3E0000-0000-0000-0000-000000000006");
    private static readonly Guid OtherPartition = Guid.Parse("5A3E0000-0000-0000-0000-000000000007");

    [STAThread]
    private static void Main()
    {
        VerifySignatures();
        VerifyGroups();
        VerifyPlans();
        VerifyWindow();
        VerifyLiveSourceContract();
        Console.WriteLine("[OK] Same cladding compares the parsed cell map and regions, not the JSON text; deprecated CW_9.01 logic is ignored.");
        Console.WriteLine("[OK] Same extrusion compares the UD_FRAME_CONFIG configuration, written CW_1.08 codes or not; panels without logic or configuration have no group.");
        Console.WriteLine("[OK] The scope of a save selects the groups; a changed H/V count blocks batch apply.");
        Console.WriteLine("[OK] PCeditor outlines the edited panel and sends the current view's group as companions; switching views swaps the group.");
        Console.WriteLine("[OK] The Apply to same type switch is off on open, confirms before saving, cancel writes nothing, and offers this panel only on a grid change.");
        Console.WriteLine("[OK] The live service saves and matches in one Undo record and selects the written panels.");
        Console.WriteLine("[LIMIT] The batch write inside Rhino and the viewport colours need live Rhino verification.");
    }

    private static void VerifySignatures()
    {
        var service = new PanelCladdingSameTypeService();
        string reference = service.CladdingSignature(Text((PanelCladdingKeyService.CladdingLogicKey, Logic)));
        Require(reference.Length > 0, "A configured panel has no cladding signature.");
        Require(service.CladdingSignature(Text((PanelCladdingKeyService.CladdingLogicKey,
                "{ \"1B\" : \" \", \"1a\":\"gl-02\",\n \"0B\":\"0a\", \"0A\":\"AL-01\" }"))) == reference,
            "Key order, whitespace or case split the same cladding.");
        Require(service.CladdingSignature(Text((PanelCladdingKeyService.CladdingLogicKey,
                "{\"0A\":\"0B\",\"0B\":\"AL-01\",\"1A\":\"GL-02\",\"1B\":\"\"}"))) == reference,
            "The owner chosen inside one region split the same cladding.");
        Require(service.CladdingSignature(Text(("CW_9.01_CLADDING_LOGIC", Logic))) == string.Empty,
            "Deprecated CW_9.01 logic is read.");
        Require(service.CladdingSignature(Text((PanelCladdingKeyService.CladdingLogicKey,
                "{\"0A\":\"AL-01\",\"0B\":\"AL-01\",\"1A\":\"GL-02\",\"1B\":\"\"}"))) != reference,
            "Two regions with one material compare equal to one merged region.");
        Require(service.CladdingSignature(Text((PanelCladdingKeyService.CladdingLogicKey,
                "{\"0A\":\"AL-01\",\"0B\":\"0A\",\"1A\":\"GL-03\",\"1B\":\"\"}"))) != reference,
            "A different material compares equal.");
        Require(service.CladdingSignature(Text()) == string.Empty &&
                service.CladdingSignature(Text((PanelCladdingKeyService.CladdingLogicKey, " "))) == string.Empty &&
                service.CladdingSignature(Text((PanelCladdingKeyService.CladdingLogicKey, "{not json"))) == string.Empty,
            "An unconfigured or unreadable panel has a cladding signature.");
        Require(service.FrameConfigSignature(Framed(FrameConfig)) == FrameConfig &&
                service.FrameConfigSignature(Framed(FrameConfig, (PanelCladdingKeyService.FrameConfigKey, "AA"))) ==
                service.FrameConfigSignature(Framed(FrameConfig, (PanelCladdingKeyService.FrameConfigKey, "ZZ"))) &&
                service.FrameConfigSignature(Text((PanelCladdingKeyService.FrameConfigKey, "AA"))) == string.Empty &&
                service.FrameConfigSignature(Framed("not a configuration")) == string.Empty,
            "Same extrusion must compare the UD_FRAME_CONFIG configuration whatever CW_1.08 holds.");
    }

    private static void VerifyGroups()
    {
        PanelSameTypeGroups groups = new PanelCladdingSameTypeService().Find(Source, SourceUserText(), Candidates());
        Require(groups.SameCladding.SequenceEqual(new[] { BothGroups, LegacyCladding, LockedCladding }),
            $"Same cladding group is wrong: {string.Join(", ", groups.SameCladding)}");
        Require(groups.SameExtrusion.SequenceEqual(new[] { BothGroups, SameCodeOnly }),
            $"Same extrusion group is wrong: {string.Join(", ", groups.SameExtrusion)}");
        Require(groups.SameCladdingNotEditable == 1 && groups.SameExtrusionNotEditable == 0,
            "Locked or hidden members are not counted.");
        Require(PanelCladdingSameTypeService.CountLabel(groups, PanelSameTypeKind.Cladding) == "3 same cladding" &&
                PanelCladdingSameTypeService.CountLabel(groups, PanelSameTypeKind.Extrusion) == "2 same extrusion",
            "Count labels are wrong.");

        PanelSameTypeGroups none = new PanelCladdingSameTypeService().Find(Unconfigured, Text(), Candidates());
        Require(none.SameCladding.Count == 0 && none.SameExtrusion.Count == 0,
            "A panel without logic or code has companions.");
    }

    private static void VerifyPlans()
    {
        PanelSameTypeGroups groups = new PanelCladdingSameTypeService().Find(Source, SourceUserText(), Candidates());
        PanelSameTypeApplyPlan cladding = PanelCladdingSameTypeService.PlanApply(PanelCladdingSaveScope.Cladding, groups, false);
        PanelSameTypeApplyPlan extrusions = PanelCladdingSameTypeService.PlanApply(PanelCladdingSaveScope.Extrusions, groups, false);
        PanelSameTypeApplyPlan both = PanelCladdingSameTypeService.PlanApply(PanelCladdingSaveScope.Both, groups, false);
        PanelSameTypeApplyPlan changed = PanelCladdingSameTypeService.PlanApply(PanelCladdingSaveScope.Both, groups, true);
        Require(cladding.CladdingTargets.Count == 3 && cladding.ExtrusionTargets.Count == 0 && !cladding.Blocked,
            "Save Cladding must target the same-cladding panels only.");
        Require(extrusions.CladdingTargets.Count == 0 && extrusions.ExtrusionTargets.Count == 2,
            "Save Extrusions must target the same-extrusion panels only.");
        Require(both.CladdingTargets.Count == 3 && both.ExtrusionTargets.Count == 2, "Save Both must target both groups.");
        Require(changed.Blocked, "A changed H/V count must block batch apply.");
        Require(!PanelCladdingSameTypeService.PlanApply(PanelCladdingSaveScope.Both, PanelSameTypeGroups.Empty, true).Blocked,
            "A grid change with no other panels must not ask anything.");

        string message = PanelCladdingSameTypeService.ConfirmationMessage(both);
        Require(message.Contains("cladding to 3 panels with the same cladding (1 locked or hidden panel will be skipped)",
                    StringComparison.Ordinal) &&
                message.Contains("extrusions to 2 panels with the same extrusion.", StringComparison.Ordinal) &&
                message.Contains("keep their own dimensions and offsets", StringComparison.Ordinal),
            $"Save Both confirmation does not list both groups: {message}");
        Require(PanelCladdingSameTypeService.ConfirmationMessage(changed).Contains("not possible", StringComparison.Ordinal),
            "The grid-change message does not say that batch apply is not possible.");
    }

    private static void VerifyWindow()
    {
        PanelCladdingLayout layout = BuildLayout();
        var repository = new FixtureRepository(layout);
        var sameType = new FakeSameTypeService(Candidates());
        var highlight = new RecordingHighlight();
        var prompt = new ScriptedPrompt();
        var keys = new PanelCladdingKeyService();
        var signature = new PanelCladdingTypeSignatureService(keys);
        var save = new PanelCladdingSaveService(repository, signature);
        var controller = new PanelCladdingEditorController(
            repository, save, new PanelPreviewRenderer(), signature, sameTypeService: sameType);
        var window = new PanelCladdingEditorWindow(controller, highlight, prompt)
        {
            Width = 1380,
            Height = 860,
            WindowStyle = WindowStyle.None,
            ShowInTaskbar = false
        };
        Require(window.LoadPanel(layout.DocumentPath, layout.ObjectId).Success, "Fixture failed to load.");
        CheckBox toggle = Named<CheckBox>(window, "ApplyToSameTypeToggle");
        TextBlock count = Named<TextBlock>(window, "SameTypeCountText");
        Require(toggle.IsChecked == false, "Apply to same type is not off when the editor opens.");
        Require(highlight.Target == Source && highlight.Companions.SequenceEqual(new[] { BothGroups, LegacyCladding, LockedCladding }),
            "Cladding view does not send the same-cladding panels as companions.");
        Require(count.Text == "3 same cladding", $"Cladding count label is {count.Text}.");
        Render(window, "pc-editor-same-type-cladding-1380x860.png");

        Named<Button>(window, "ExtrusionViewButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Require(highlight.Companions.SequenceEqual(new[] { BothGroups, SameCodeOnly }) && count.Text == "2 same extrusion",
            "Extrusion view does not switch the companions to the same-extrusion panels.");
        Named<Button>(window, "CladdingViewButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Require(highlight.Companions.SequenceEqual(new[] { BothGroups, LegacyCladding, LockedCladding }),
            "Switching back does not restore the same-cladding companions.");

        Invoke(window, "SavePanel", PanelCladdingSaveScope.Cladding);
        Require(prompt.Calls.Count == 0 && sameType.Applied.Count == 0 && repository.Commits == 1,
            "With the switch off a save must behave as before, with no dialog.");

        toggle.IsChecked = true;
        prompt.Next = PanelSameTypeApplyChoice.Cancel;
        Invoke(window, "SavePanel", PanelCladdingSaveScope.Cladding);
        Require(prompt.Calls.Count == 1 && prompt.Calls[0].CladdingTargets.Count == 3 && prompt.Calls[0].ExtrusionTargets.Count == 0,
            "Save Cladding did not confirm with the same-cladding group.");
        Require(sameType.Applied.Count == 0 && repository.Commits == 1, "Cancel wrote something.");

        prompt.Next = PanelSameTypeApplyChoice.SaveAndApply;
        Invoke(window, "SavePanel", PanelCladdingSaveScope.Cladding);
        Require(sameType.Applied.Count == 1 && sameType.Applied[0].CladdingTargets.SequenceEqual(new[] { BothGroups, LegacyCladding, LockedCladding }) &&
                sameType.Applied[0].ExtrusionTargets.Count == 0 && repository.Commits == 2,
            "Confirmed Save Cladding did not save the panel and apply to the same-cladding group.");

        Invoke(window, "SavePanel", PanelCladdingSaveScope.Extrusions);
        Require(sameType.Applied.Count == 2 && sameType.Applied[1].CladdingTargets.Count == 0 &&
                sameType.Applied[1].ExtrusionTargets.SequenceEqual(new[] { BothGroups, SameCodeOnly }),
            "Confirmed Save Extrusions did not apply to the same-extrusion group.");

        Invoke(window, "SavePanel", PanelCladdingSaveScope.Both);
        Require(sameType.Applied.Count == 3 && sameType.Applied[2].CladdingTargets.Count == 3 &&
                sameType.Applied[2].ExtrusionTargets.Count == 2 && prompt.Calls[^1].Scope == PanelCladdingSaveScope.Both,
            "Confirmed Save Both did not apply to both groups.");
        Require(toggle.IsChecked == true, "Save Both reloaded the panel and turned the switch off.");

        Field<List<double>>(window, "_horizontalOffsets").Add(75d);
        prompt.Next = PanelSameTypeApplyChoice.SaveThisPanelOnly;
        int commits = repository.Commits;
        Invoke(window, "SavePanel", PanelCladdingSaveScope.Both);
        Require(prompt.Calls[^1].Blocked && sameType.Applied.Count == 3 && repository.Commits == commits + 1,
            "A changed H/V count must offer this panel only and must not batch-apply.");

        Require(window.LoadPanel(layout.DocumentPath, layout.ObjectId).Success, "Reopen failed.");
        Require(toggle.IsChecked == false, "Apply to same type is not off again when the editor is reopened.");

        window.Close();
        Require(highlight.Disposed, "Closing the editor did not remove the highlights.");
    }

    private static void VerifyLiveSourceContract()
    {
        string root = RegressionPaths.RepositoryRoot;
        string live = File.ReadAllText(Path.Combine(root, "src", "PanelCladdingEditor", "Infrastructure", "Rhino", "Live",
            "PanelCladding", "LivePanelSameTypeService.cs"));
        string[] required =
        {
            "document.BeginUndoRecord(UndoRecordName)",
            "OperationResponse<PanelCladdingSaveResult> saved = saveSource();",
            "new PanelCladdingMatchPlanningService(_keys), CladdingCommandName",
            "new PanelCladdingCurveMatchPlanningService(_keys), ExtrusionCommandName",
            "LivePanelCladdingCheckDots.SelectOnly(document, written);",
            "PanelCladdingExtrusionPlanningService.IsPanelLayerPath(layerPath, project)",
            "run PCbake to bake them"
        };
        foreach (string token in required)
        {
            Require(live.Contains(token, StringComparison.Ordinal), $"Live same-type contract is missing: {token}");
        }
        int begin = live.IndexOf("document.BeginUndoRecord(UndoRecordName)", StringComparison.Ordinal);
        int save = live.IndexOf("saveSource();", StringComparison.Ordinal);
        int match = live.IndexOf(".Match(filePath, sourceObjectId, claddingTargets)", StringComparison.Ordinal);
        int end = live.IndexOf("document.EndUndoRecord(undoRecord);", StringComparison.Ordinal);
        Require(begin < save && save < match && match < end,
            "The panel save and the batch match must run inside the one Undo record.");

        foreach (string nested in new[]
                 {
                     Path.Combine("Infrastructure", "Rhino", "LivePanelCladdingRepository.cs"),
                     Path.Combine("Infrastructure", "Rhino", "Live", "PanelCladding", "LivePanelCladdingMatchService.cs")
                 })
        {
            string source = File.ReadAllText(Path.Combine(root, "src", "PanelCladdingEditor", nested));
            Require(source.Contains("if (undoRecord != 0U)", StringComparison.Ordinal),
                $"{nested} must not end an Undo record it did not start, so the batch stays one Undo step.");
        }
    }

    private const string FrameConfig = "1H 1V";

    private static readonly (string Key, string Value)[] Offsets =
    [
        (PanelCladdingKeyService.GetHorizontalOffsetKey(0), "50"),
        (PanelCladdingKeyService.GetVerticalOffsetKey(0), "40")
    ];

    private static Dictionary<string, string> Framed(string frameConfig, params (string Key, string Value)[] entries) =>
        Text(Offsets.Append((PanelCladdingKeyService.FrameConfigBackupKey, frameConfig)).Concat(entries).ToArray());

    private static Dictionary<string, string> SourceUserText() => Framed(
        FrameConfig,
        (PanelCladdingKeyService.CladdingLogicKey, Logic));

    private static IReadOnlyList<PanelSameTypeCandidate> Candidates() =>
    [
        Candidate(Source, SourceUserText()),
        Candidate(BothGroups, Framed(
            FrameConfig,
            (PanelCladdingKeyService.CladdingLogicKey, "{\"1B\":\"\",\"1A\":\"GL-02\",\"0B\":\"0A\",\"0A\":\"AL-01\"}"),
            (PanelCladdingKeyService.FrameConfigKey, "AA"))),
        Candidate(LegacyCladding, Framed(
            "1H 1V | delete A0",
            (PanelCladdingKeyService.CladdingLogicKey, Logic),
            ("CW_9.01_CLADDING_LOGIC", "{\"0A\":\"XX-99\",\"0B\":\"\",\"1A\":\"\",\"1B\":\"\"}"),
            (PanelCladdingKeyService.FrameConfigKey, "AA"))),
        Candidate(SameCodeOnly, Framed(
            FrameConfig,
            (PanelCladdingKeyService.CladdingLogicKey, "{\"0A\":\"AL-02\",\"0B\":\"0A\",\"1A\":\"GL-02\",\"1B\":\"\"}"),
            (PanelCladdingKeyService.FrameConfigKey, "ZZ"))),
        Candidate(LockedCladding, Text((PanelCladdingKeyService.CladdingLogicKey, Logic)), editable: false),
        Candidate(Unconfigured, Text()),
        Candidate(OtherPartition, Text(
            (PanelCladdingKeyService.CladdingLogicKey, "{\"0A\":\"AL-01\",\"0B\":\"AL-01\",\"1A\":\"GL-02\",\"1B\":\"\"}"))),
        Candidate(BothGroups, Text((PanelCladdingKeyService.CladdingLogicKey, Logic)))
    ];

    private static PanelSameTypeCandidate Candidate(
        Guid id,
        IReadOnlyDictionary<string, string> userText,
        bool editable = true) =>
        new() { ObjectId = id, UserText = userText, Editable = editable };

    private static Dictionary<string, string> Text(params (string Key, string Value)[] entries)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach ((string key, string value) in entries)
        {
            result[key] = value;
        }
        return result;
    }

    private static PanelCladdingLayout BuildLayout()
    {
        var values = new Dictionary<string, string>
        {
            ["0A"] = "AL-01",
            ["0B"] = "0A",
            ["1A"] = "GL-02",
            ["1B"] = string.Empty
        };
        var cells = new List<PanelCladdingCell>();
        for (int column = 0; column < 2; column++)
        {
            for (int row = 0; row < 2; row++)
            {
                string rowLabel = PanelCladdingKeyService.GetRowLabel(row);
                cells.Add(new PanelCladdingCell
                {
                    Column = column,
                    Row = row,
                    RowLabel = rowLabel,
                    ShortLabel = $"{column}{rowLabel}",
                    UserTextKey = PanelCladdingKeyService.GetCellKey(column, rowLabel),
                    Value = values[$"{column}{rowLabel}"]
                });
            }
        }
        return new PanelCladdingLayout
        {
            ObjectId = Source,
            DocumentRuntimeSerialNumber = 47,
            DocumentPath = "C:/Projects/ABC/ABC - Wireframe.3dm",
            ObjectName = "N2-05-05",
            LayerFullPath = "ABC-IEF-Wireframe::Surfaces - PNL::Surfaces - WT01",
            SystemCode = "WT01",
            GeometryFingerprint = "same-type-fixture",
            GeometryClass = PanelGeometryClass.Planar,
            Width = 80d,
            Height = 100d,
            ModelTolerance = 0.001d,
            ModelUnitScaleToMillimeters = 25.4d,
            HorizontalOffsets = [50d],
            VerticalOffsets = [40d],
            Cells = cells,
            SourceUserText = SourceUserText()
        };
    }

    private static void Render(Window window, string name)
    {
        var root = (FrameworkElement)window.Content;
        int width = (int)window.Width;
        int height = (int)window.Height;
        root.Measure(new Size(width, height));
        root.Arrange(new Rect(0d, 0d, width, height));
        root.UpdateLayout();
        Border card = Named<Border>(window, "SameTypeCard");
        Grid workspace = Named<Grid>(window, "CanvasWorkspace");
        Point topLeft = card.TranslatePoint(default, workspace);
        Require(topLeft.X >= 0d && topLeft.Y >= 0d && card.ActualWidth <= 240d && card.ActualHeight <= 80d,
            $"The same-type card does not sit compactly at the top left of the canvas: {topLeft}, {card.ActualWidth}x{card.ActualHeight}.");
        var bitmap = new RenderTargetBitmap(width, height, 96d, 96d, PixelFormats.Pbgra32);
        bitmap.Render(root);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        string path = Path.Combine(RegressionPaths.Output("pc-editor-same-type"), name);
        using FileStream stream = File.Create(path);
        encoder.Save(stream);
    }

    private static T Named<T>(FrameworkElement owner, string name) where T : FrameworkElement =>
        owner.FindName(name) as T ?? throw new InvalidOperationException($"Missing named element {name}.");

    private static T Field<T>(object instance, string name) =>
        (T)(instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(instance)
            ?? throw new InvalidOperationException($"Missing field {name}."));

    private static void Invoke(object instance, string name, params object[] arguments)
    {
        MethodInfo method = instance.GetType().GetMethods(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single(candidate => candidate.Name == name && candidate.GetParameters().Length == arguments.Length);
        method.Invoke(instance, arguments);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private sealed class RecordingHighlight : IPanelViewportHighlight
    {
        public Guid Target { get; private set; }
        public IReadOnlyList<Guid> Companions { get; private set; } = Array.Empty<Guid>();
        public bool Disposed { get; private set; }

        public void SetTarget(uint documentRuntimeSerialNumber, Guid objectId) => Target = objectId;

        public void SetCompanions(uint documentRuntimeSerialNumber, IReadOnlyCollection<Guid> objectIds) =>
            Companions = objectIds.ToArray();

        public void SetVisible(bool visible)
        {
        }

        public void Dispose() => Disposed = true;
    }

    private sealed class ScriptedPrompt : ISameTypeApplyPrompt
    {
        public List<PanelSameTypeApplyPlan> Calls { get; } = [];
        public PanelSameTypeApplyChoice Next { get; set; } = PanelSameTypeApplyChoice.Cancel;

        public PanelSameTypeApplyChoice Confirm(Window owner, PanelSameTypeApplyPlan plan, string message)
        {
            Calls.Add(plan);
            return Next;
        }
    }

    private sealed class FakeSameTypeService(IReadOnlyList<PanelSameTypeCandidate> panels) : ILivePanelSameTypeService
    {
        public List<PanelSameTypeApplyPlan> Applied { get; } = [];

        public OperationResponse<IReadOnlyList<PanelSameTypeCandidate>> ReadPanels(string filePath) =>
            OperationResponse<IReadOnlyList<PanelSameTypeCandidate>>.Ok(panels);

        public OperationResponse<PanelSameTypeApplyResult> SaveAndApply(
            string filePath,
            Guid sourceObjectId,
            PanelSameTypeApplyPlan plan,
            Func<OperationResponse<PanelCladdingSaveResult>> saveSource)
        {
            Applied.Add(plan);
            OperationResponse<PanelCladdingSaveResult> saved = saveSource();
            return !saved.Success || saved.Data is null
                ? OperationResponse<PanelSameTypeApplyResult>.Fail(saved.Message)
                : OperationResponse<PanelSameTypeApplyResult>.Ok(new PanelSameTypeApplyResult
                {
                    UpdatedCladdingTargets = plan.CladdingTargets.Where(id => id != LockedCladding).ToArray(),
                    UpdatedExtrusionTargets = plan.ExtrusionTargets,
                    Issues = plan.CladdingTargets.Contains(LockedCladding)
                        ? [new PanelCladdingCheckIssue(LockedCladding, PanelCladdingCheckDotService.NotEditableStage, "locked")]
                        : [],
                    Saved = saved.Data
                }, saved.Message);
        }
    }

    private sealed class FixtureRepository(PanelCladdingLayout layout) : ILivePanelCladdingRepository
    {
        public int Commits { get; private set; }

        public OperationResponse<PanelCladdingLayout> ReadLayout(string filePath, Guid objectId) =>
            OperationResponse<PanelCladdingLayout>.Ok(layout);

        public OperationResponse<PanelCladdingMatchPanelSnapshot> ReadMatchPanel(string filePath, Guid objectId) =>
            OperationResponse<PanelCladdingMatchPanelSnapshot>.Fail("Not required.");

        public OperationResponse<PanelAttributeCommitResult> CommitAttributes(
            PanelAttributeCommitRequest request,
            Func<OperationResponse> finalizeExternalCommit)
        {
            Commits++;
            return OperationResponse<PanelAttributeCommitResult>.Ok(new PanelAttributeCommitResult
            {
                ObjectId = request.ObjectId,
                Mutated = true
            });
        }

        public OperationResponse<string> SetWorkbookPath(string filePath, string workbookPath) =>
            OperationResponse<string>.Ok(workbookPath);
    }
}
