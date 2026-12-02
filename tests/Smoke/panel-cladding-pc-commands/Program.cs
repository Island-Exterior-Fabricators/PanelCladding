using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using PanelCladdingEditor.Application.Services.PanelCladding;
using PanelCladdingEditor.Domain.Models.PanelCladding;
using Rhino.Commands;

namespace PanelCladdingPcCommandsSmoke;

internal static class Program
{
    private static readonly IReadOnlyDictionary<string, string> ExpectedCommands =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["PanelCladdingEditorCommand"] = "PCeditor",
            ["PanelCladdingCreateCommand"] = "PCcreate",
            ["PanelCladdingClearCommand"] = "PCclear",
            ["PanelCladdingCurveTemplateCommand"] = "PCcrvTemplate",
            ["PanelCladdingMatchCommand"] = "PCmatchSrf",
            ["PanelCladdingMatchCurveCommand"] = "PCmatchCrv",
            ["PanelCladdingSyncCrvCommand"] = "PCsyncCrv",
            ["PanelCladdingSyncSrfCommand"] = "PCsyncSrf",
            ["PanelCladdingBakeCommand"] = "PCbake",
            ["PanelCladdingPidCommand"] = "PCpid",
            ["PanelCladdingReportCommand"] = "PCreport",
            ["PanelCladdingTemplatePnlCommand"] = "PCtemplatePNL",
            ["PanelCladdingWebCommand"] = "PCweb",
            ["PanelCladdingAutoCommand"] = "PCauto"
        };

    private static int Main()
    {
        try
        {
            string repositoryRoot = FindRepositoryRoot();
            VerifyAssemblyCommandTypes();
            VerifyRegisteredNames(repositoryRoot);
            VerifyPackageMetadata(repositoryRoot);
            VerifyNoFormerSpellings(repositoryRoot);
            VerifyCheckDotRules();
            VerifySkippedPanelsAreMarked(repositoryRoot);

            Console.WriteLine("[OK] All fourteen user-facing PanelCladdingEditor Rhino commands use the PC prefix.");
            Console.WriteLine("[OK] Command names follow the PC + camel case rule; source and installer use no former spelling.");
            Console.WriteLine("[OK] No legacy PanelCladding-prefixed command alias remains registered.");
            Console.WriteLine("[OK] Command GUIDs remain explicit and unique, and package metadata names PCeditor only.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Panel cladding PC command smoke failed: {ex}");
            return 1;
        }
    }

    private static void VerifyAssemblyCommandTypes()
    {
        Assembly assembly = typeof(PanelCladdingKeyService).Assembly;
        Type[] commands = assembly.GetTypes()
            .Where(type => !type.IsAbstract && typeof(Command).IsAssignableFrom(type))
            .OrderBy(type => type.Name, StringComparer.Ordinal)
            .ToArray();

        Require(commands.Select(type => type.Name).OrderBy(name => name, StringComparer.Ordinal)
                .SequenceEqual(ExpectedCommands.Keys.OrderBy(name => name, StringComparer.Ordinal)),
            $"Unexpected Rhino command type set: {string.Join(", ", commands.Select(type => type.Name))}");
        Require(commands.All(type => type.GUID != Guid.Empty),
            "Every Rhino command must retain an explicit non-empty GUID.");
        Require(commands.Select(type => type.GUID).Distinct().Count() == commands.Length,
            "Every Rhino command must retain a unique GUID.");
    }

    private static void VerifyRegisteredNames(string repositoryRoot)
    {
        string commandRoot = Path.Combine(repositoryRoot, "src", "PanelCladdingEditor", "UI");
        var actualNames = new List<string>();
        foreach ((string commandType, string expectedName) in ExpectedCommands)
        {
            string path = Path.Combine(commandRoot, $"{commandType}.cs");
            string source = File.ReadAllText(path);
            Match match = Regex.Match(
                source,
                "public\\s+override\\s+string\\s+EnglishName\\s*=>\\s*\\\"([^\\\"]+)\\\"\\s*;",
                RegexOptions.CultureInvariant);
            Require(match.Success, $"{commandType} does not declare a literal EnglishName.");

            string actualName = match.Groups[1].Value;
            actualNames.Add(actualName);
            Require(actualName == expectedName,
                $"{commandType} registers '{actualName}' instead of '{expectedName}'.");
            Require(actualName.StartsWith("PC", StringComparison.Ordinal),
                $"{actualName} does not use the PC prefix.");
            Require(Regex.IsMatch(actualName, "^PC[a-z]+(?:[A-Z][a-z]+|PNL)*$", RegexOptions.CultureInvariant),
                $"{actualName} does not follow the PC + camel case naming rule.");
            Require(!actualName.StartsWith("PanelCladding", StringComparison.OrdinalIgnoreCase),
                $"Legacy command prefix remains registered as {actualName}.");

            foreach (Match writeCall in Regex.Matches(
                         source,
                         "RhinoApp\\.WriteLine\\((?<body>.*?)\\);",
                         RegexOptions.CultureInvariant | RegexOptions.Singleline))
            {
                string body = writeCall.Groups["body"].Value;
                bool containsLegacyCommandPrefix =
                    body.Contains("PanelCladding", StringComparison.OrdinalIgnoreCase);
                bool isProductIdentityMessage = body.Contains(
                    "PanelCladdingEditor is a standalone Rhino plug-in",
                    StringComparison.Ordinal);
                Require(!containsLegacyCommandPrefix || isProductIdentityMessage,
                    $"{commandType} retains a legacy command name in Rhino command-line output.");
            }
        }

        Require(actualNames.Distinct(StringComparer.OrdinalIgnoreCase).Count() == ExpectedCommands.Count,
            "Registered Rhino command names must be unique without regard to case.");
    }

    private static void VerifyPackageMetadata(string repositoryRoot)
    {
        string manifestPath = Path.Combine(
            repositoryRoot, "Packaging", "PanelCladdingEditor", "package-manifest.json");
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllText(manifestPath));
        JsonElement root = manifest.RootElement;
        Require(root.GetProperty("name").GetString() == "PanelCladdingEditor",
            "The product identity must remain PanelCladdingEditor.");
        Require(root.GetProperty("command").GetString() == "PCeditor",
            "Package metadata must name PCeditor as the primary command.");
        Require(!root.TryGetProperty("smokeCommand", out _),
            "Package metadata must not expose a production smoke command.");
    }

    private static void VerifyNoFormerSpellings(string repositoryRoot)
    {
        var formerSpelling = new Regex(
            "(?<![A-Za-z0-9])PC(?:Clear|Create|CrvTemplate|Editor|MatchCrv|MatchSrf|SyncCrv|SyncSrf)\\b",
            RegexOptions.CultureInvariant);
        var removedCommand = new Regex(
            "(?<![A-Za-z0-9])PC(?:update|spawnSrf|spawnCrv)\\b",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        string sourceRoot = Path.Combine(repositoryRoot, "src", "PanelCladdingEditor");
        string packageRoot = Path.Combine(repositoryRoot, "Packaging", "PanelCladdingEditor");
        IEnumerable<string> files = Directory.EnumerateFiles(sourceRoot, "*", SearchOption.AllDirectories)
            .Where(path => path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase))
            .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .Concat(new[] { "Install-PanelCladdingEditor.ps1", "Install-Package.ps1", "QUICKSTART.txt", "package-manifest.json" }
                .Select(name => Path.Combine(packageRoot, name)));
        foreach (string path in files)
        {
            string text = File.ReadAllText(path);
            Match match = formerSpelling.Match(text);
            Require(!match.Success,
                $"{Path.GetRelativePath(repositoryRoot, path)} still writes the former spelling {match.Value}.");
            string code = string.Join('\n', text.Split('\n')
                .Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal)));
            Match removed = removedCommand.Match(code);
            Require(!removed.Success,
                $"{Path.GetRelativePath(repositoryRoot, path)} still names the removed command {removed.Value}.");
        }
    }

    private static readonly (string Command, string LiveService, string UiCommand)[] SkippingCommands =
    {
        ("PCcreate", "LivePanelCladdingCreateService.cs", "PanelCladdingCreateCommand.cs"),
        ("PCclear", "LivePanelCladdingClearService.cs", "PanelCladdingClearCommand.cs"),
        ("PCcrvTemplate", "LivePanelCladdingCurveTemplateService.cs", "PanelCladdingCurveTemplateCommand.cs"),
        ("PCmatchSrf", "LivePanelCladdingMatchService.cs", "PanelCladdingMatchCommand.cs"),
        ("PCmatchCrv", "LivePanelCladdingMatchService.cs", "PanelCladdingMatchCurveCommand.cs"),
        ("PCsyncSrf", "LivePanelCladdingSurfaceSyncRepository.cs", "PanelCladdingSyncSrfCommand.cs"),
        ("PCsyncCrv", "LivePanelCladdingSurfaceSyncRepository.cs", "PanelCladdingSyncCrvCommand.cs"),
        ("PCbake", "LivePanelCladdingUpdateService.cs", "PanelCladdingBakeCommand.cs")
    };

    private static void VerifyCheckDotRules()
    {
        Guid panelA = Guid.Parse("10000000-0000-0000-0000-00000000000a");
        Guid panelB = Guid.Parse("10000000-0000-0000-0000-00000000000b");
        Require(PanelCladdingCheckDotService.LayerPath == "Reference::Dots - PanelCladding" &&
                PanelCladdingCheckDotService.DotText == "check!",
            "Skipped panels are marked with a \"check!\" dot on Reference::Dots - PanelCladding.");

        var issue = new PanelCladdingCheckIssue(panelA, "H/V count differs from the source",
            $"PANEL_CLADDING_CURVE_MATCH_LAYOUT_MISMATCH: {panelA:D}: source=2H/1V, target=3H/1V");
        string secondary = PanelCladdingCheckDotService.SecondaryText("PCmatchCrv", issue);
        Require(secondary == "PCmatchCrv skipped this panel and left it unchanged.\n" +
                "H/V count differs from the source: CURVE_MATCH_LAYOUT_MISMATCH: source=2H/1V, target=3H/1V",
            $"The secondary text names the command, the step and the reason without ids, got: {secondary}");
        Require(PanelCladdingCheckDotService.SecondaryText("PCclear", new PanelCladdingCheckIssue(panelA, "Panel not found", ""))
                == "PCclear skipped this panel and left it unchanged.\nPanel not found",
            "A dot without detail names the step only.");
        string longText = PanelCladdingCheckDotService.ShortDetail(new string('X', 400));
        Require(longText.Length == 160 && longText.EndsWith('…'), "Long reasons are shortened in the secondary text.");
        Require(PanelCladdingCheckDotService.StageFromMessage("PANEL_CLADDING_SURFACE_SYNC_CELL_GRAPH_INVALID: x") ==
                "Surface sync cell graph invalid" &&
                PanelCladdingCheckDotService.StageFromMessage("free text") == "Panel problem",
            "A coded message without its own step is named from its code.");
        Require(PanelCladdingCheckDotService.FormatDate(new DateTime(2026, 12, 2, 8, 5, 9)) == "2026-12-02 08:05:09",
            "The dot date is stored as yyyy-MM-dd HH:mm:ss.");

        IReadOnlyList<PanelCladdingCheckIssue> merged = PanelCladdingCheckDotService.Merge(
        [
            new PanelCladdingCheckIssue(panelA, "first", ""),
            new PanelCladdingCheckIssue(panelA, "later", ""),
            new PanelCladdingCheckIssue(panelB, "other", ""),
            new PanelCladdingCheckIssue(Guid.Empty, "none", "")
        ]);
        Require(merged.Count == 2 && merged[0].Stage == "first" && merged[1].PanelObjectId == panelB,
            "Each panel keeps one dot, for its earliest issue.");

        var panels = new HashSet<Guid> { panelA };
        Require(PanelCladdingCheckDotService.IsDotOf("PCsyncSrf", $" {panelA:D} ", "PCsyncSrf", panels) &&
                !PanelCladdingCheckDotService.IsDotOf("PCsyncSrf", panelA.ToString("D"), "PCbake", panels) &&
                !PanelCladdingCheckDotService.IsDotOf("PCsyncSrf", panelB.ToString("D"), "PCsyncSrf", panels) &&
                !PanelCladdingCheckDotService.IsDotOf("PCsyncSrf", "not a guid", "PCsyncSrf", panels),
            "A run replaces only its own command's dots on the panels it was given.");
        Require(PanelCladdingCheckDotService.IsLegacyBakeDotOf("PCbake", panelA.ToString("D"), panels) &&
                !PanelCladdingCheckDotService.IsLegacyBakeDotOf("PCclear", panelA.ToString("D"), panels),
            "PCbake also removes its pre-1.4.6 dots from the panels it bakes.");

        var planning = new PanelCladdingCurveTemplatePlanningService(new PanelCladdingKeyService());
        var plan = planning.CreatePlan(
        [
            new PanelCladdingCurveTemplatePanelSnapshot { ObjectId = panelA, HorizontalTrackCount = -1 },
            new PanelCladdingCurveTemplatePanelSnapshot { ObjectId = panelB, HorizontalTrackCount = 1, VerticalTrackCount = 1 }
        ], PanelCladdingCurveTemplatePriority.Horizontal);
        Require(plan.Success && plan.Data is not null &&
                plan.Data.Panels.Select(panel => panel.ObjectId).SequenceEqual([panelB]) &&
                plan.Data.SkippedPanelIds.SequenceEqual([panelA]) &&
                plan.Data.Issues.Single().Stage == PanelCladdingCurveTemplatePlanningService.PlanningStage,
            "PCcrvTemplate skips a panel it cannot plan and plans the rest.");
        Console.WriteLine("[OK] skipped panels get one \"check!\" dot with the step and reason; a run replaces only its own dots");
    }

    private static void VerifySkippedPanelsAreMarked(string repositoryRoot)
    {
        string live = Path.Combine(repositoryRoot, "src", "PanelCladdingEditor", "Infrastructure", "Rhino", "Live", "PanelCladding");
        string ui = Path.Combine(repositoryRoot, "src", "PanelCladdingEditor", "UI");
        foreach ((string command, string liveService, string uiCommand) in SkippingCommands)
        {
            string service = File.ReadAllText(Path.Combine(live, liveService));
            Require(service.Contains("LivePanelCladdingCheckDots.Mark(", StringComparison.Ordinal),
                $"{command} must mark the panels it skips with check dots ({liveService}).");
            Require(service.Contains(command == "PCbake" ? "\"PCbake\"" : "CommandName", StringComparison.Ordinal) ||
                    service.Contains("_commandName", StringComparison.Ordinal) ||
                    service.Contains($"\"{command}\"", StringComparison.Ordinal),
                $"{command} must name itself on its dots ({liveService}).");
            Require(command == "PCbake" ||
                    service.Contains("LivePanelCladdingCheckDots.NotEditable(", StringComparison.Ordinal),
                $"{command} must skip locked, hidden and reference panels before writing ({liveService}).");
            string commandSource = File.ReadAllText(Path.Combine(ui, uiCommand));
            Require(commandSource.Contains("PanelCladdingCheckReport.Write(", StringComparison.Ordinal),
                $"{command} must report the panels it skipped ({uiCommand}).");
        }

        var wholeRunFailure = new Regex(
            @"Fail\(\s*\$?""(?:PANEL_CLADDING_(?:CURVE_TEMPLATE_PANEL_INVALID|CURVE_TEMPLATE_BREP_NOT_FOUND|" +
            @"MATCH_TARGET_READ_FAILED|MATCH_GEOMETRY_MISMATCH|CURVE_MATCH_LAYOUT_MISMATCH|CLEAR_BREP_NOT_FOUND|" +
            @"SURFACE_SYNC_TOPOLOGY_INVALID|SURFACE_SYNC_CELL_GRAPH_INVALID))",
            RegexOptions.CultureInvariant);
        foreach (string path in Directory.EnumerateFiles(
                     Path.Combine(repositoryRoot, "src", "PanelCladdingEditor"), "*.cs", SearchOption.AllDirectories)
                     .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") &&
                         !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")))
        {
            string text = File.ReadAllText(path);
            if (Path.GetFileName(path) is "PanelCladdingSurfaceSyncService.cs")
            {
                int start = text.IndexOf("PreparePanelWrite(", StringComparison.Ordinal);
                text = start < 0 ? text : text[..start];
            }
            Match match = wholeRunFailure.Match(text);
            Require(!match.Success,
                $"{Path.GetRelativePath(repositoryRoot, path)} still fails a whole run for one panel: {match.Value}");
        }
        Console.WriteLine("[OK] PCcreate, PCclear, PCcrvTemplate, PCmatch*, PCsync* and PCbake skip a problem panel, mark it and go on");
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "AGENTS.md")) &&
                Directory.Exists(Path.Combine(directory.FullName, "src", "PanelCladdingEditor")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate the PanelCladding repository root.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
