using System.Text.Json;
using OpenClicky.App;
using OpenClicky.Core.Agent;
using OpenClicky.Core.Browser;
using OpenClicky.Providers;
namespace OpenClicky.Core.Tests;
public class OwnedJobSessionTests
{
    private sealed class Host : IOwnedBrowserAutomationHost
    {
        public List<string> Workspaces = []; public HashSet<Guid> Tabs = []; public int CloseFailures; public int CloseCalls; public TaskCompletionSource? CloseRelease;
        public Task<Guid> OpenAsync(string w, CancellationToken t) { t.ThrowIfCancellationRequested(); Workspaces.Add(w); var id = Guid.NewGuid(); Tabs.Add(id); return Task.FromResult(id); }
        public Task<BrowserReply> NavigateAsync(string w, Guid id, string url, CancellationToken t) => Task.FromResult(new BrowserReply(true,"fixture"));
        public Task<BrowserReply> ApplyAsync(string w, Guid id, OwnedPageOperation op, JsonElement args, CancellationToken t) => Task.FromResult(new BrowserReply(true,"fixture"));
        public async Task CloseAsync(string w, Guid id) { CloseCalls++; if (CloseRelease is not null) await CloseRelease.Task; if (CloseFailures-- > 0) throw new IOException("fixture close retry"); Tabs.Remove(id); }
    }
    private sealed class Broker(bool allow) : IChromeActionBroker
    { public int Asked; public Task<bool> ApproveAsync(ActionRequest r, CancellationToken t) { Asked++; return Task.FromResult(allow); } }
    private static readonly BrowserTaskIdentity Identity = new("run", "owner", "title", "blue");
    [Fact] public async Task DefaultDisconnectedDoesNotCreateOwnedHost()
    {
        var calls=0;
        var lease=await OwnedJobSession.CreateAsync(new(), null, _ => { calls++; throw new Exception(); }, _ => throw new Exception(), Identity, default);
        Assert.Null(lease.Session); Assert.Equal(0,calls); await lease.EndAsync(true);
    }
    [Theory] [InlineData(true)] [InlineData(false)]
    public async Task SelectedOwnedUsesFrozenWorkspaceAndApproval(bool allowed)
    {
        var host=new Host(); var broker=new Broker(allowed); var route=new BrowserJobRoute("workspace-at-send");
        var lease=await OwnedJobSession.CreateAsync(route,null,_=>Task.FromResult<IOwnedBrowserAutomationHost>(host),
            b=>new ChromeBridgeSession(b,broker,AgentAccessMode.ConfirmEach,Identity,[],null),Identity,default);
        route=new("other-workspace");
        var result=await lease.Session!.CallAsync("browser",JsonSerializer.SerializeToElement(new {op="open",url="https://fixture.invalid",rationale="fixture"}),default);
        Assert.Equal(!allowed,result.IsError); Assert.Equal(1,broker.Asked);
        Assert.All(host.Workspaces,w=>Assert.Equal("workspace-at-send",w)); Assert.Equal(allowed?1:0,host.Tabs.Count);
        host.CloseFailures=1; // EndAsync swallows transport failure; adapter disposal must retry.
        await lease.EndAsync(false); Assert.Empty(host.Tabs);
    }
    [Fact] public async Task SetupCancellationAndUnavailableOwnedNeverFallBack()
    {
        var token=new CancellationToken(true);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>OwnedJobSession.CreateAsync(new("w"),null,_=>throw new Exception(),_=>throw new Exception(),Identity,token));
        await Assert.ThrowsAsync<InvalidOperationException>(()=>OwnedJobSession.CreateAsync(new("w"),null,_=>throw new InvalidOperationException("closed"),_=>throw new Exception(),Identity,default));
    }
    [Fact] public void ExplicitSetupOperationAccepted() => Assert.Equal("jobRoute", BrowserSetupArgs.Parse("{\"op\":\"jobRoute\"}")!.Op);
    [Fact] public async Task ExternalSelectionPreservesBridgeAndStopLifetime()
    {
        var host=new Host(); await using var external=new OwnedBrowserAutomationBridge(host,Identity.Task,Identity.Owner,"external-fixture");
        var registry=new BrowserStopRegistry(); var stopped=0; var pauses=0;
        var lease=await OwnedJobSession.CreateAsync(new(),external,_=>throw new Exception("must not attach owned host"),
            b=> { Assert.Same(external,b); return new ChromeBridgeSession(new PausableBrowserBridge(b,_=>{pauses++;return Task.CompletedTask;}),new Broker(true),AgentAccessMode.ConfirmEach,Identity,[],null,registry.Register(Identity.Task,()=>stopped++)); },Identity,default);
        await lease.Session!.CallAsync("browser",JsonSerializer.SerializeToElement(new {op="open",url="https://fixture.invalid",rationale="fixture"}),default);
        Assert.Equal(1,pauses); Assert.Equal(1,registry.Stop(Identity.Task)); Assert.Equal(1,stopped);
        await lease.EndAsync(true); Assert.Equal(0,registry.Stop(Identity.Task)); Assert.Empty(host.Tabs); Assert.Equal(1,pauses);
    }
    [Fact] public async Task CancelDuringSetupDoesNotConstructSession()
    {
        using var cancel=new CancellationTokenSource(); var constructed=false;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>OwnedJobSession.CreateAsync(new("w"),null,
            _=> {cancel.Cancel();return Task.FromResult<IOwnedBrowserAutomationHost>(new Host());},
            _=> {constructed=true;throw new Exception();},Identity,cancel.Token));
        Assert.False(constructed);
    }
    [Fact] public void RouteSnapshotSurvivesLaterPersistedSelection()
    {
        var root=Path.Combine(Path.GetTempPath(),"owned-route-fixture-"+Guid.NewGuid().ToString("N"));var file=Path.Combine(root,"connection.json");
        try {
            Assert.Null(BrowserConnectionStore.Load(file).OwnedWorkspaceId);
            BrowserConnectionStore.Save(file,new(OwnedWorkspaceId:"first"));
            var sent=new BrowserJobRoute(BrowserConnectionStore.Load(file).OwnedWorkspaceId);
            BrowserConnectionStore.Save(file,new(OwnedWorkspaceId:"second"));
            Assert.Equal("first",sent.WorkspaceId);Assert.Equal("second",BrowserConnectionStore.Load(file).OwnedWorkspaceId);
        } finally {if(Directory.Exists(root))Directory.Delete(root,true);}
    }    // Source-boundary checks complement executed factory tests; they do not claim a live parent queue journey.
    [Fact] public void ParentQueueCapturesRouteBeforeRunAndSteeringPreservesIt()
    {
        var root=new DirectoryInfo(AppContext.BaseDirectory);
        while(root is not null && !File.Exists(Path.Combine(root.FullName,"OpenClicky.sln")))root=root.Parent;
        Assert.NotNull(root);
        var source=File.ReadAllText(Path.Combine(root!.FullName,"apps/windows/OpenClicky.App/Work/TrayApplicationContext.Work.cs"));
        Assert.Contains("BrowserRoute { get; init; } = ReadBrowserRoute();",source);
        Assert.Contains("_queuedStarts[jobId] = new(followUp, routineId, fromTalk, before);",source);
        Assert.Contains("queued with { Ask = ask }",source);
        Assert.Contains("CaptureBrowserRoute(run, queued?.BrowserRoute);",source);
        Assert.DoesNotContain("CaptureBrowserRoute(run);",source);
    }    private static Task<OwnedJobSession> CreateOwned(Host host) => OwnedJobSession.CreateAsync(new("frozen"),null,
        _=>Task.FromResult<IOwnedBrowserAutomationHost>(host),b=>new ChromeBridgeSession(b,new Broker(true),AgentAccessMode.ConfirmEach,Identity,[],null),Identity,default);
    private static Task<DesktopToolResult> Open(OwnedJobSession session) => session.Session!.CallAsync("browser",JsonSerializer.SerializeToElement(new {op="open",url="https://fixture.invalid",rationale="fixture"}),default);
    [Fact] public async Task ShutdownAndFinalizerShareOneInFlightCleanup()
    {
        var active=new OwnedJobSession.ActiveSet(); var host=new Host(); var session=await active.TrackAsync(()=>CreateOwned(host));
        await Open(session); host.CloseRelease=new(TaskCreationOptions.RunContinuationsAsynchronously);
        var finalizer=session.EndAsync(true); var other=session.EndAsync(false);
        Assert.Same(finalizer,other);
        var shutdown=active.DrainAsync(TimeSpan.FromSeconds(3));
        Assert.False(shutdown.IsCompleted); Assert.Equal(1,host.CloseCalls);
        host.CloseRelease.SetResult(); await finalizer; Assert.True(await shutdown); Assert.Empty(host.Tabs);
        await session.DisposeAsync(); Assert.Equal(1,host.CloseCalls);
    }
    [Fact] public async Task TimedOutDrainRetainsSessionAndBlocksNewSetupUntilCleanupConfirmed()
    {
        var active=new OwnedJobSession.ActiveSet(); var host=new Host(); var session=await active.TrackAsync(()=>CreateOwned(host));
        await Open(session); host.CloseRelease=new(TaskCreationOptions.RunContinuationsAsynchronously);
        Assert.False(await active.DrainAsync(TimeSpan.FromMilliseconds(20)));
        Assert.Equal(1,active.Count); Assert.Single(host.Tabs);
        var created=false;
        await Assert.ThrowsAsync<InvalidOperationException>(()=>active.TrackAsync(()=>{created=true;return CreateOwned(new Host());}));
        Assert.False(created);
        host.CloseRelease.SetResult(); Assert.True(await active.DrainAsync(TimeSpan.FromSeconds(3))); Assert.Empty(host.Tabs);
    }
    [Fact] public async Task DrainIncludesSetupThatWasAlreadyInFlight()
    {
        var active=new OwnedJobSession.ActiveSet(); var setup=new TaskCompletionSource<OwnedJobSession>(TaskCreationOptions.RunContinuationsAsynchronously);
        var creating=active.TrackAsync(()=>setup.Task); var shutdown=active.DrainAsync(TimeSpan.FromSeconds(3));
        Assert.False(shutdown.IsCompleted);
        var host=new Host(); var session=await CreateOwned(host); await Open(session);
        setup.SetResult(session); await creating; Assert.True(await shutdown); Assert.Empty(host.Tabs);
    }
    [Fact] public async Task FailedCleanupStaysTrackedAndExplicitDrainRetries()
    {
        var active=new OwnedJobSession.ActiveSet(); var host=new Host(); var session=await active.TrackAsync(()=>CreateOwned(host)); await Open(session);
        host.CloseFailures=2; // session end attempt plus adapter-finally attempt
        Assert.False(await active.DrainAsync(TimeSpan.FromSeconds(3))); Assert.Equal(1,active.Count); Assert.Single(host.Tabs);
        Assert.True(await active.DrainAsync(TimeSpan.FromSeconds(3))); Assert.Empty(host.Tabs);
    }
    [Fact] public async Task CancelledSetupCanDrainButUnknownSetupCleanupCannot()
    {
        var active=new OwnedJobSession.ActiveSet(); var setup=new TaskCompletionSource<OwnedJobSession>(TaskCreationOptions.RunContinuationsAsynchronously);
        var creating=active.TrackAsync(()=>setup.Task); var shutdown=active.DrainAsync(TimeSpan.FromSeconds(3));
        setup.SetCanceled(); await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>creating); Assert.True(await shutdown);
        var unknown=new OwnedJobSession.ActiveSet();
        await Assert.ThrowsAsync<OwnedJobSession.CleanupUnknownException>(()=>unknown.TrackAsync(()=>throw new OwnedJobSession.CleanupUnknownException(new Exception("setup"),new IOException("cleanup"))));
        Assert.False(await unknown.DrainAsync(TimeSpan.FromSeconds(3))); Assert.Equal(1,unknown.Count);
    }
    [Fact] public void ParentShutdownDrainsBeforeWindowAndStoreDisposal()
    {
        var root=new DirectoryInfo(AppContext.BaseDirectory);
        while(root is not null && !File.Exists(Path.Combine(root.FullName,"OpenClicky.sln")))root=root.Parent;
        var source=File.ReadAllText(Path.Combine(root!.FullName,"apps/windows/OpenClicky.App/Unified/TrayApplicationContext.Unified.cs"));
        Assert.True(source.IndexOf("_ownedBrowserSessions.BlockNewSessions();",StringComparison.Ordinal)<source.IndexOf("CancelAllRuns();",StringComparison.Ordinal));
        Assert.True(source.IndexOf("CancelAllRuns();",StringComparison.Ordinal)<source.IndexOf("_ownedBrowserSessions.DrainAsync",StringComparison.Ordinal));
        Assert.True(source.IndexOf("_ownedBrowserSessions.DrainAsync",StringComparison.Ordinal)<source.IndexOf("_unifiedWorkspace?.Dispose();",StringComparison.Ordinal));
        Assert.Contains("window and store retained.",source);
        var browser=File.ReadAllText(Path.Combine(root.FullName,"apps/windows/OpenClicky.App/Browser/TrayApplicationContext.OwnedBrowser.cs"));
        Assert.DoesNotContain("done.Task.WaitAsync(token)",browser);
        Assert.Contains("return done.Task;",browser);
    }}
