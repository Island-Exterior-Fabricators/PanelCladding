using System.Text.Json;
using PanelCladdingEditor.Application.Services.PanelCladding;
using PanelCladdingEditor.Contracts.Responses;
using PanelCladdingEditor.Domain.Models.PanelCladding;
using PanelCladdingTestFixtures;

namespace CladdingMergeMarkKeySmoke;

internal static class Program
{
    private static readonly Guid PanelId =
        Guid.Parse("6b000000-0000-0000-0000-000000000001");

    private static void Main()
    {
        VerifyCanonicalKey();
        Console.WriteLine("[OK] Merge_Mark is the only coverage key; CW_1.03_CLADDING_CELLS is deprecated");

        VerifySpawnWritesOnlyMergeMark();
        Console.WriteLine("[OK] PCbake planning writes Merge_Mark and never the deprecated key");

        VerifySyncIgnoresDeprecatedKey();
        Console.WriteLine("[OK] PCsyncSrf planning compares Merge_Mark only");

        VerifyLiveRepositoryContract();
        Console.WriteLine("[OK] live sync neither reads nor deletes the deprecated key");
    }

    private static void VerifyCanonicalKey()
    {
        Require(PanelCladdingSurfaceCoverageService.UserTextKey == "Merge_Mark",
            "The canonical baked coverage key must be exactly Merge_Mark.");
        Require(PanelCladdingKeyService.IsDeprecatedKey("CW_1.03_CLADDING_CELLS") &&
                !PanelCladdingKeyService.IsDeprecatedKey("CW_1.03_ELEVATION"),
            "The former coverage key is deprecated by its exact name only.");
    }

    private static void VerifySpawnWritesOnlyMergeMark()
    {
        var keys = new PanelCladdingKeyService();
        var userText = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [PanelCladdingSpawnPlanningService.PanelIdUserTextKey] = "PID-MERGE-MARK-01",
            [PanelCladdingSpawnPlanningService.ReleaseUserTextKey] = "R1",
            [PanelCladdingSpawnPlanningService.WallTypeUserTextKey] = "WT01",
            [PanelCladdingKeyService.GetVerticalOffsetKey(0)] = "45",
            [PanelCladdingKeyService.GetCellKey(0, "A")] = "GLS-005",
            [PanelCladdingKeyService.GetCellKey(1, "A")] = "0A"
        };
        PanelCladdingKeySet keySet = RequireData(
            keys.Parse(CladdingLogicFixture.WithLogic(userText), 90d, 198d, 0.001d),
            "Parse merged spawn grid");
        PanelCladdingSpawnPlan plan = RequireData(
            new PanelCladdingSpawnPlanningService(keys).CreatePlan(userText, keySet),
            "Plan merged surface spawn");
        IReadOnlyDictionary<string, string> writes = plan.Regions.Single().UserTextWrites;

        Require(writes.TryGetValue("Merge_Mark", out string? value) && value == "0A;1A",
            "Merged spawn geometry must carry Merge_Mark=0A;1A.");
        Require(!writes.Keys.Any(PanelCladdingKeyService.IsDeprecatedKey),
            "PCbake must not write the former CW_1.03 key.");
    }

    private static void VerifySyncIgnoresDeprecatedKey()
    {
        PanelCladdingLayout layout = BuildLayout();
        var planner = new PanelCladdingSurfaceSyncPlanningService(new PanelCladdingKeyService());

        PanelCladdingSurfaceSyncSurfacePlan canonical = RequireData(
            planner.CreatePlan(BuildSnapshot(layout, "0A;1A")),
            "Plan canonical Merge_Mark surface").Surfaces.Single();
        Require(!canonical.CoverageChanged,
            "Canonical Merge_Mark coverage must not schedule a redundant write.");

        PanelCladdingSurfaceSyncSurfacePlan stale = RequireData(
            planner.CreatePlan(BuildSnapshot(layout, "0A")),
            "Plan stale Merge_Mark surface").Surfaces.Single();
        Require(stale.CoverageChanged && stale.DesiredCoverageValue == "0A;1A",
            "A stale Merge_Mark must schedule the canonical coverage.");
    }

    private static PanelCladdingLayout BuildLayout()
    {
        PanelCladdingKeySet keySet = RequireData(
            new PanelCladdingKeyService().CreateKeySet(
                Array.Empty<double>(),
                new[] { 45d },
                new Dictionary<string, string>(),
                90d,
                198d,
                0.001d),
            "Build merge-mark test layout");
        return new PanelCladdingLayout
        {
            ObjectId = PanelId,
            Width = 90d,
            Height = 198d,
            ModelTolerance = 0.001d,
            HorizontalOffsets = keySet.HorizontalOffsets,
            VerticalOffsets = keySet.VerticalOffsets,
            Cells = keySet.Cells,
            SourceUserText = new Dictionary<string, string>
            {
                [PanelCladdingKeyService.CladdingLogicKey] = JsonSerializer.Serialize(
                    new Dictionary<string, string>
                    {
                        ["0A"] = string.Empty,
                        ["1A"] = "0A"
                    })
            }
        };
    }

    private static PanelCladdingSurfaceSyncSnapshot BuildSnapshot(
        PanelCladdingLayout layout,
        string coverageValue)
    {
        const string panelPid = "PID-MERGE-MARK-01";
        const string material = "GLS-005";
        return new PanelCladdingSurfaceSyncSnapshot
        {
            Scope = PanelCladdingObjectScope.Surfaces,
            SelectedPanelIds = new[] { PanelId },
            Panels = new[]
            {
                new PanelCladdingSurfaceSyncPanelSnapshot
                {
                    ObjectId = PanelId,
                    PanelId = panelPid,
                    Layout = layout
                }
            },
            Surfaces = new[]
            {
                new PanelCladdingSurfaceSyncSurfaceSnapshot
                {
                    ObjectId = Guid.Parse("6b000000-0000-0000-0000-000000000002"),
                    PanelObjectId = PanelId,
                    PanelId = panelPid,
                    Cid = PanelCladdingSpawnPlanningService.BuildSurfaceCid(panelPid, "0A"),
                    LayerPath = $"{PanelCladdingSpawnPlanningService.MaterialSurfaceRootLayer}::" +
                        $"{PanelCladdingSpawnPlanningService.ResolveMaterialFamilyLayer(material)}::{material}",
                    CladdingValue = material,
                    CoverageValue = coverageValue,
                    CoveredCellLabels = new[] { "0A", "1A" }
                }
            }
        };
    }

    private static void VerifyLiveRepositoryContract()
    {
        string root = FindRepositoryRoot();
        string source = File.ReadAllText(Path.Combine(
            root,
            "src",
            "PanelCladdingEditor",
            "Infrastructure",
            "Rhino",
            "Live",
            "PanelCladding",
            "LivePanelCladdingSurfaceSyncRepository.cs"));
        Require(!source.Contains("CW_1.03", StringComparison.Ordinal) &&
                !source.Contains("LegacyUserTextKey", StringComparison.Ordinal) &&
                !source.Contains("IsDeprecatedKey", StringComparison.Ordinal) &&
                source.Contains("PanelCladdingSurfaceCoverageService.UserTextKey",
                    StringComparison.Ordinal),
            "Live sync must write the canonical key and neither read nor delete the deprecated one.");
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "AGENTS.md")))
            {
                return directory.FullName;
            }
            directory = directory.Parent;
        }
        throw new InvalidOperationException("Repository root was not found.");
    }

    private static T RequireData<T>(OperationResponse<T> response, string operation)
    {
        if (!response.Success || response.Data is null)
        {
            throw new InvalidOperationException($"{operation} failed: {response.Message}");
        }
        return response.Data;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
