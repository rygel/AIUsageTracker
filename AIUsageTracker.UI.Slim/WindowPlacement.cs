// <copyright file="WindowPlacement.cs" company="AIUsageTracker">
// Copyright (c) AIUsageTracker. All rights reserved.
// </copyright>

using System.Windows;

namespace AIUsageTracker.UI.Slim;

internal static class WindowPlacement
{
    /// <summary>
    /// Keeps a saved window position inside the full virtual desktop (all monitors), instead of
    /// clamping to the primary monitor's work area. A position on any connected secondary monitor
    /// is preserved exactly; only a rectangle outside every monitor is moved inside the bounds.
    /// </summary>
    /// <returns>The clamped left and top coordinates.</returns>
    internal static (double Left, double Top) ClampToVirtualDesktop(
        double left,
        double top,
        double width,
        double height,
        Rect virtualDesktop)
    {
        var maxLeft = Math.Max(virtualDesktop.Left, virtualDesktop.Right - width);
        var maxTop = Math.Max(virtualDesktop.Top, virtualDesktop.Bottom - height);
        return (
            Math.Clamp(left, virtualDesktop.Left, maxLeft),
            Math.Clamp(top, virtualDesktop.Top, maxTop));
    }
}
