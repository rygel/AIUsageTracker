// <copyright file="WindowPlacementTests.cs" company="AIUsageTracker">
// Copyright (c) AIUsageTracker. All rights reserved.
// </copyright>

using System.Windows;
using AIUsageTracker.UI.Slim;

namespace AIUsageTracker.Tests.UI;

public class WindowPlacementTests
{
    [Fact]
    public void ClampToVirtualDesktop_PreservesWindowOnSecondaryMonitor()
    {
        // Two monitors: primary 0..3072 x 0..1680, secondary 3072..4152 x -814..1058.
        var virtualDesktop = new Rect(0, -814.4, 4152, 2542.4);

        var (left, top) = WindowPlacement.ClampToVirtualDesktop(3703.2, -732.8, 420, 400, virtualDesktop);

        Assert.Equal(3703.2, left);
        Assert.Equal(-732.8, top);
    }

    [Fact]
    public void ClampToVirtualDesktop_PreservesWindowOnMonitorLeftOfPrimary()
    {
        var virtualDesktop = new Rect(-1920, 0, 4992, 2160);

        var (left, top) = WindowPlacement.ClampToVirtualDesktop(-1200, 200, 420, 400, virtualDesktop);

        Assert.Equal(-1200, left);
        Assert.Equal(200, top);
    }

    [Fact]
    public void ClampToVirtualDesktop_MovesOffscreenWindowInsideBounds()
    {
        var virtualDesktop = new Rect(0, 0, 3072, 1680);

        var (left, top) = WindowPlacement.ClampToVirtualDesktop(5000, 1500, 420, 400, virtualDesktop);

        Assert.Equal(2652, left);
        Assert.Equal(1280, top);
    }

    [Fact]
    public void ClampToVirtualDesktop_MovesNegativePositionInsideBounds()
    {
        var virtualDesktop = new Rect(0, 0, 3072, 1680);

        var (left, top) = WindowPlacement.ClampToVirtualDesktop(-500, -200, 420, 400, virtualDesktop);

        Assert.Equal(0, left);
        Assert.Equal(0, top);
    }

    [Fact]
    public void ClampToVirtualDesktop_WindowLargerThanDesktopStartsAtDesktopOrigin()
    {
        var virtualDesktop = new Rect(-100, -50, 800, 600);

        var (left, top) = WindowPlacement.ClampToVirtualDesktop(300, 300, 1200, 900, virtualDesktop);

        Assert.Equal(-100, left);
        Assert.Equal(-50, top);
    }
}
