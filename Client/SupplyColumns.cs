using System;

namespace Liquidwarp.Catalogue.Client;

internal readonly struct SupplyColumns(int items)
{
    internal const int MaxRows = 12;
    internal int Count { get; } = items == 0 ? 0 : 1 + (items - 1) / MaxRows;

    internal int Rows(int column) => items / Count + (column < items % Count ? 1 : 0);

    internal static float ScaleToFit(float width, float height, float availableWidth, float availableHeight)
    {
        const float margin = 8;
        if (width <= 0 || height <= 0 || availableWidth <= margin || availableHeight <= margin) return 1;
        return Math.Min(1, Math.Min((availableWidth - margin) / width, (availableHeight - margin) / height));
    }
}
