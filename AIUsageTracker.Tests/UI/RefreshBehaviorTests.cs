// <copyright file="RefreshBehaviorTests.cs" company="AIUsageTracker">
// Copyright (c) AIUsageTracker. All rights reserved.
// </copyright>

using AIUsageTracker.Core.Interfaces;
using AIUsageTracker.Core.Models;
using AIUsageTracker.Core.MonitorClient;
using AIUsageTracker.Infrastructure.MonitorClient;
using AIUsageTracker.Infrastructure.Services;
using AIUsageTracker.Tests.Infrastructure;
using AIUsageTracker.UI.Slim;
using AIUsageTracker.UI.Slim.Services;
using AIUsageTracker.UI.Slim.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AIUsageTracker.Tests.UI;

[Collection("WpfState")]
public class RefreshBehaviorTests : IDisposable
{
    private static readonly TimeSpan StaTestTimeout = TimeSpan.FromSeconds(15);

    private readonly string _preferencesPath = TestTempPaths.CreateFilePath(nameof(RefreshBehaviorTests), "preferences.json");

    [Fact]
    public Task EnsureMonitorRunningForRefreshAsync_WhenMonitorIsDown_StartsMonitor()
    {
        return RunInStaAsync(async () =>
        {
            var monitorService = new Mock<IMonitorService>();
            var launcher = new Mock<IMonitorLauncher>();
            monitorService.Setup(m => m.CheckHealthAsync(It.IsAny<TimeSpan>())).ReturnsAsync(false);
            monitorService.Setup(m => m.RefreshPortAsync()).Returns(Task.CompletedTask);
            launcher.Setup(l => l.EnsureAgentRunningAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);

            var window = this.CreateMainWindow(monitorService, launcher);

            var running = await window.EnsureMonitorRunningForRefreshAsync().ConfigureAwait(false);

            Assert.True(running);
            monitorService.Verify(m => m.CheckHealthAsync(It.IsAny<TimeSpan>()), Times.Once);
            monitorService.Verify(m => m.RefreshPortAsync(), Times.AtLeastOnce);
            launcher.Verify(l => l.EnsureAgentRunningAsync(It.IsAny<CancellationToken>()), Times.Once);
        });
    }

    [Fact]
    public Task EnsureMonitorRunningForRefreshAsync_WhenMonitorIsHealthy_DoesNotRestartMonitor()
    {
        return RunInStaAsync(async () =>
        {
            var monitorService = new Mock<IMonitorService>();
            var launcher = new Mock<IMonitorLauncher>();
            monitorService.Setup(m => m.CheckHealthAsync(It.IsAny<TimeSpan>())).ReturnsAsync(true);

            var window = this.CreateMainWindow(monitorService, launcher);

            var running = await window.EnsureMonitorRunningForRefreshAsync().ConfigureAwait(false);

            Assert.True(running);
            launcher.Verify(l => l.EnsureAgentRunningAsync(It.IsAny<CancellationToken>()), Times.Never);
        });
    }

    [Fact]
    public Task EnsureMonitorRunningForRefreshAsync_WhenRestartFails_ReturnsFalse()
    {
        return RunInStaAsync(async () =>
        {
            var monitorService = new Mock<IMonitorService>();
            var launcher = new Mock<IMonitorLauncher>();
            monitorService.Setup(m => m.CheckHealthAsync(It.IsAny<TimeSpan>())).ReturnsAsync(false);
            monitorService.Setup(m => m.RefreshPortAsync()).Returns(Task.CompletedTask);
            monitorService.Setup(m => m.RefreshAgentInfoAsync()).Returns(Task.CompletedTask);
            launcher.Setup(l => l.EnsureAgentRunningAsync(It.IsAny<CancellationToken>())).ReturnsAsync(false);

            var window = this.CreateMainWindow(monitorService, launcher);

            var running = await window.EnsureMonitorRunningForRefreshAsync().ConfigureAwait(false);

            Assert.False(running);
            launcher.Verify(l => l.EnsureAgentRunningAsync(It.IsAny<CancellationToken>()), Times.AtLeastOnce);
        });
    }

    public void Dispose()
    {
        TestTempPaths.CleanupPath(this._preferencesPath);
    }

    private MainWindow CreateMainWindow(Mock<IMonitorService> monitorService, Mock<IMonitorLauncher> launcher)
    {
        var pathProvider = new Mock<IAppPathProvider>();
        pathProvider.Setup(p => p.GetPreferencesFilePath()).Returns(this._preferencesPath);
        var dialogService = new Mock<IDialogService>();
        var browserService = new Mock<IBrowserService>();
        var viewModel = new MainViewModel(
            monitorService.Object,
            NullLogger<MainViewModel>.Instance,
            browserService.Object,
            dialogService.Object);
        var lifecycleService = new MonitorLifecycleService(launcher.Object);
        var orchestrator = new MonitorStartupOrchestrator(
            monitorService.Object,
            lifecycleService,
            NullLogger<MonitorStartupOrchestrator>.Instance);
        var updateChecker = new GitHubUpdateChecker(
            NullLogger<GitHubUpdateChecker>.Instance,
            new HttpClient(),
            UpdateChannel.Beta);
        var preferencesStore = new UiPreferencesStore(
            NullLogger<UiPreferencesStore>.Instance,
            pathProvider.Object);

        return new MainWindow(
            skipUiInitialization: true,
            viewModel,
            monitorService.Object,
            lifecycleService,
            orchestrator,
            NullLogger<MainWindow>.Instance,
            _ => updateChecker,
            updateChecker,
            dialogService.Object,
            browserService.Object,
            preferencesStore);
    }

    private static Task<object?> RunInStaAsync(Func<Task> testBody)
    {
        var tcs = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);

        var thread = new Thread(() =>
        {
            try
            {
                testBody().WaitAsync(StaTestTimeout).GetAwaiter().GetResult();
                tcs.SetResult(null);
            }
            catch (Exception ex)
            {
                tcs.SetException(ex);
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        return tcs.Task;
    }
}
