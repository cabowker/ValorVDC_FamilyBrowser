Subject: RE: Design and Make Marketplace : Revit - Family Browser Palette

Hello,

Thank you for the detailed review and the screenshots.

All three issues trace back to a packaging mistake on our side: the 1.1.1 installer was packaged with add-in binaries left over from the previous 1.1.0 build instead of the current ones. That older build did not include the F1 help link, and its Revit 2027 binary was not the one we had tested. Our build script now refuses to package unless every Revit version's binary matches the release version, so this can't happen again.

The corrected version 1.1.2 is attached. It:

1. Loads in Revit 2027 and adds the Family Browser button to the "Family Tools" panel on the Add-Ins tab, the same as in 2024–2026.
2. Has contextual help on the ribbon button in all supported versions. The tooltip now shows "Press F1 for more help", and F1 opens https://www.valorvdc.com/help/family-browser/.
3. Explains when a family can't be placed instead of doing nothing. In your test, the active view was the sheet "A001 - Title Sheet". Model families such as Casework can't be placed on a sheet, and Balusters and Callout Heads can't be placed on their own in Revit at all. The palette now shows a message saying why and what to do (for example, open a plan or 3D view, or place a Railing and choose the baluster in its type). Categories that can never be placed directly (balusters, callout/section heads, profiles and similar) are no longer listed in the palette.

To test placement, please open a floor plan or 3D view and click a model family tile (for example Casework or Furniture).

Please let me know if you need anything else.

Best regards,
Chris Bowker
ValorVDC
