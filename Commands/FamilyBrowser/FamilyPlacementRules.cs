using System.Collections.Generic;
using Autodesk.Revit.DB;

namespace ValorVDC_FamilyBrowser.Commands.FamilyBrowser;

/// <summary>
/// Decides whether a family type can be placed with PromptForFamilyInstancePlacement,
/// and if not, gives the user a plain reason. Revit itself only throws a terse exception.
/// </summary>
internal static class FamilyPlacementRules
{
    // Families in these categories are only ever used inside another element
    // (a railing, a view symbol, a sweep...) and can never be placed on their own.
    // They are left out of the palette entirely.
    private static readonly Dictionary<BuiltInCategory, string> NeverPlaceable = new()
    {
        [BuiltInCategory.OST_StairsRailingBaluster] =
            "Balusters can't be placed on their own. Place a Railing and choose this baluster in the railing type's Baluster Placement.",
        [BuiltInCategory.OST_RailingSupport] =
            "Handrail supports can't be placed on their own. They are set in the handrail type of a Railing.",
        [BuiltInCategory.OST_RailingTermination] =
            "Rail terminations can't be placed on their own. They are set in the rail type of a Railing.",
        [BuiltInCategory.OST_ProfileFamilies] =
            "Profiles can't be placed on their own. They are used by sweeps, reveals, railings, mullions and similar elements.",
        [BuiltInCategory.OST_CalloutHeads] =
            "Callout heads can't be placed on their own. Use the Callout tool (View tab); the head is set in the callout type.",
        [BuiltInCategory.OST_SectionHeads] =
            "Section heads can't be placed on their own. Use the Section tool (View tab); the head is set in the section type.",
        [BuiltInCategory.OST_ElevationMarks] =
            "Elevation marks can't be placed on their own. Use the Elevation tool (View tab).",
        [BuiltInCategory.OST_GridHeads] =
            "Grid heads can't be placed on their own. They are set in the Grid type.",
        [BuiltInCategory.OST_LevelHeads] =
            "Level heads can't be placed on their own. They are set in the Level type.",
        [BuiltInCategory.OST_ViewportLabel] =
            "View titles can't be placed on their own. They are set in the Viewport type on a sheet.",
        [BuiltInCategory.OST_ReferenceViewerSymbol] =
            "View reference symbols can't be placed on their own. Use the View Reference tool (Annotate tab).",
        [BuiltInCategory.OST_SpotElevSymbols] =
            "Spot elevation symbols can't be placed on their own. Use the Spot Elevation tool (Annotate tab).",
        [BuiltInCategory.OST_SpotCoordinateSymbols] =
            "Spot coordinate symbols can't be placed on their own. Use the Spot Coordinate tool (Annotate tab).",
        [BuiltInCategory.OST_SpotSlopesSymbols] =
            "Spot slope symbols can't be placed on their own. Use the Spot Slope tool (Annotate tab).",
        [BuiltInCategory.OST_SpanDirectionSymbol] =
            "Span direction symbols can't be placed on their own. They are added with floors and the Span Direction tool.",
        [BuiltInCategory.OST_CurtainWallPanels] =
            "Curtain panels can't be placed on their own. Select a panel in a curtain wall and change its type instead.",
    };

    /// <summary>True when no view or host could ever take this category's families.</summary>
    public static bool IsNeverPlaceable(Category? category) =>
        category != null && NeverPlaceable.ContainsKey(category.BuiltInCategory);

    /// <summary>
    /// Returns why the symbol can't be placed in the given view, or null when Revit should be asked to place it.
    /// </summary>
    public static string? GetPlacementProblem(FamilySymbol symbol, View? view)
    {
        var category = symbol.Category;
        if (category != null && NeverPlaceable.TryGetValue(category.BuiltInCategory, out var reason))
            return reason;

        if (view == null)
            return "Open a view first, then click the tile again.";

        var categoryName = category?.Name ?? "This family";

        switch (view.ViewType)
        {
            case ViewType.Schedule:
            case ViewType.PanelSchedule:
            case ViewType.ColumnSchedule:
            case ViewType.Report:
            case ViewType.CostReport:
            case ViewType.LoadsReport:
            case ViewType.ProjectBrowser:
            case ViewType.SystemBrowser:
            case ViewType.Rendering:
            case ViewType.Internal:
            case ViewType.Undefined:
                return $"Families can't be placed in the active view \"{view.Name}\". " +
                       "Open a plan, section, elevation or 3D view, then click the tile again.";
        }

        if (category?.BuiltInCategory == BuiltInCategory.OST_TitleBlocks)
        {
            return view.ViewType == ViewType.DrawingSheet
                ? null
                : "Title blocks can only be placed on a sheet. Open a sheet, then click the tile again.";
        }

        var placement = symbol.Family.FamilyPlacementType;
        var isViewSpecific = placement is FamilyPlacementType.ViewBased or FamilyPlacementType.CurveBasedDetail;

        if (isViewSpecific)
        {
            if (view.ViewType is ViewType.ThreeD or ViewType.Walkthrough)
                return $"{categoryName} families are 2D and can't be placed in a 3D view. " +
                       "Open a plan, section, elevation, drafting view or sheet, then click the tile again.";
            return null;
        }

        // Everything else is a model family.
        switch (view.ViewType)
        {
            case ViewType.DrawingSheet:
                return $"{categoryName} families are model elements and can't be placed on a sheet " +
                       $"(the active view is \"{view.Name}\"). Open a plan, section, elevation or 3D view, then click the tile again.";
            case ViewType.DraftingView:
            case ViewType.Legend:
                return $"{categoryName} families are model elements and can't be placed in a drafting or legend view. " +
                       "Open a plan, section, elevation or 3D view, then click the tile again.";
        }

        return null;
    }
}
