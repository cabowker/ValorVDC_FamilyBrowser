using System;
using System.Windows;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace ValorVDC_FamilyBrowser.Commands.FamilyBrowser.ExternalEvents;

public class PlaceFamilyTypeHandler : IExternalEventHandler
{
    public ElementId? SymbolId { get; set; }

    // Set by the ViewModel before raising the event.
    // Called on the WPF dispatcher thread.
    public Action? OnStarted  { get; set; }
    public Action? OnFinished { get; set; }

    public void Execute(UIApplication app)
    {
        var uiDoc = app.ActiveUIDocument;
        if (uiDoc == null || SymbolId == null || SymbolId == ElementId.InvalidElementId) return;

        // shouldClearOnExit drives the finally block.
        // In R24 (net48) the placement call is non-blocking, so we do NOT call OnFinished
        // from the handler — IsPlacingFamily stays true until the ViewModel clears it on
        // the next user action (new tile click, Refresh, configure toggle, etc.).
        bool shouldClearOnExit = false;
        string displayName = "this family";

        try
        {
            var symbol = uiDoc.Document.GetElement(SymbolId) as FamilySymbol;
            if (symbol == null) return;
            displayName = $"{symbol.Family.Name} : {symbol.Name}";

            // Revit only throws a terse exception for families it can't place here
            // (balusters, callout heads, model families on a sheet...). Say why instead.
            var problem = FamilyPlacementRules.GetPlacementProblem(symbol, uiDoc.ActiveView);
            if (problem != null)
            {
                shouldClearOnExit = true;
                ShowCantPlace(displayName, problem);
                return;
            }

            if (!symbol.IsActive)
            {
                using var tx = new Transaction(uiDoc.Document, "Activate Family Symbol");
                tx.Start();
                symbol.Activate();
                tx.Commit();
            }

            // Invoke (synchronous) ensures the tint appears before placement starts.
            Application.Current?.Dispatcher.Invoke(OnStarted ?? (() => { }));

#if NETFRAMEWORK
            // Revit 2024 (net48): PromptForFamilyInstancePlacement does not block when
            // called from an IExternalEventHandler — use the non-blocking variant instead.
            uiDoc.PostRequestForElementTypePlacement(symbol);
            // shouldClearOnExit stays false → finally does NOT call OnFinished.
#else
            shouldClearOnExit = true;
            uiDoc.PromptForFamilyInstancePlacement(symbol);
#endif
        }
        catch (Autodesk.Revit.Exceptions.OperationCanceledException)
        {
            // User pressed ESC — normal exit; clear the tint.
            shouldClearOnExit = true;
        }
        catch (Exception ex)
        {
            shouldClearOnExit = true;
            System.Diagnostics.Debug.WriteLine($"Family Browser place failed: {ex}");
            ShowCantPlace(displayName,
                $"Revit couldn't place this family in the active view:\n{ex.Message}\n\n" +
                "Try a plan, section, elevation or 3D view (or a sheet or drafting view for 2D families).");
        }
        finally
        {
            if (shouldClearOnExit)
                Application.Current?.Dispatcher.BeginInvoke(OnFinished ?? (() => { }));
        }
    }

    private static void ShowCantPlace(string displayName, string reason)
    {
        var dialog = new TaskDialog("Family Browser")
        {
            MainInstruction = $"Can't place {displayName}",
            MainContent     = reason,
            CommonButtons   = TaskDialogCommonButtons.Close,
        };
        dialog.Show();
    }

    public string GetName() => "Place Family Type";
}
