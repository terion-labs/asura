using System.Text.Json;
using Asura.Application;
using Asura.Core;
using Avalonia;

namespace Asura.Browser.Tests;

public sealed class BrowserCredentialTests
{
    private static readonly Uri Site = new("https://identity.example.test:443/");
    private static readonly BrowserAddress Page = new(new Uri(Site, "login"));

    [Theory]
    [InlineData("http://identity.example.test/")]
    [InlineData("https://other.identity.example.test/")]
    [InlineData("https://identity.example.test:444/")]
    [InlineData("https://other@identity.example.test/")]
    [InlineData("https://identity.example.test.example/")]
    [InlineData("about:blank")]
    public async Task UnverifiedOriginNeverProbesThePage(string website)
    {
        var transport = new Transport();
        using var surface = Open(transport, out _);
        await using var field = await surface.PrepareCredentialAsync(
            new Uri(website), CredentialFieldKind.Password, CancellationToken.None);

        Assert.Null(field);
        Assert.Null(await surface.InspectCredentialFormAsync(new Uri(website), CancellationToken.None));
        Assert.Empty(transport.Calls);
    }

    [Theory]
    [InlineData(0, false, false, false)]
    [InlineData(2, false, true, false)]
    [InlineData(3, true, true, false)]
    [InlineData(4, false, false, true)]
    [InlineData(7, true, true, true)]
    public async Task PassiveInspectionReturnsOnlyAvailableActions(
        int mask, bool password, bool username, bool code)
    {
        var transport = new Transport { InspectionMask = mask };
        using var surface = Open(transport, out _);
        var gateCalls = 0;
        surface.BindPhysicalInputGate(_ => ++gateCalls > 0);
        var before = surface.State;

        var actions = await surface.InspectCredentialFormAsync(Site, CancellationToken.None);

        Assert.Equal(new BrowserCredentialActions(password, username, code), actions);
        Assert.Equal(0, gateCalls);
        Assert.Same(before, surface.State);
        Assert.Equal("Runtime.releaseObjectGroup", transport.Calls[^1].Method);
        Assert.DoesNotContain(transport.Calls, static call => call.Payload.Contains("objectId", StringComparison.Ordinal));
    }

    [Fact]
    public async Task UnavailableInspectionIsDistinctFromNoMatchingForms()
    {
        var transport = new Transport { ChangeLoader = true };
        using var surface = Open(transport, out _);
        Assert.Null(await surface.InspectCredentialFormAsync(Site, CancellationToken.None));
        transport.Calls.Clear();
        surface.SetAgentActivity(true);
        Assert.Null(await surface.InspectCredentialFormAsync(Site, CancellationToken.None));
        Assert.Empty(transport.Calls);
    }

    [Fact]
    public async Task LoginUsesSeparatePasswordAndUsernameArguments()
    {
        var transport = new Transport();
        using var surface = Open(transport, out _);
        await using var field = await surface.PrepareCredentialAsync(
            Site, CredentialFieldKind.Password, CancellationToken.None);
        Assert.NotNull(field);
        using var password = SecretMaterial.CopyFrom("synthetic"u8);
        const string username = "test+\"user@example.test";
        Assert.True(await field.FillAsync(password, username, CancellationToken.None));

        using var call = JsonDocument.Parse(transport.Calls[^1].Payload);
        var args = call.RootElement.GetProperty("arguments");
        Assert.Equal("synthetic", args[0].GetProperty("value").GetString());
        Assert.Equal(username, args[1].GetProperty("value").GetString());
        Assert.DoesNotContain(username, call.RootElement.GetProperty("functionDeclaration").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnavailableOrChangedFieldNeverAuthorizesASecret()
    {
        var transport = new Transport { HasField = false };
        using var surface = Open(transport, out _);

        await using var missing = await surface.PrepareCredentialAsync(
            Site, CredentialFieldKind.Password, CancellationToken.None);
        Assert.Null(missing);
        transport.HasField = true;
        transport.ChangeLoader = true;
        await using var changed = await surface.PrepareCredentialAsync(
            Site, CredentialFieldKind.OneTimeCode, CancellationToken.None);
        Assert.Null(changed);
        Assert.Equal(2, transport.Calls.Count(static call => call.Method == "Runtime.releaseObjectGroup"));
        Assert.DoesNotContain(transport.Calls, static call => call.Payload.Contains("objectId", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("agent")]
    [InlineData("attachment")]
    [InlineData("navigation")]
    [InlineData("physical-input")]
    [InlineData("cancel")]
    public async Task ChangeDuringUnlockPreventsDispatch(string change)
    {
        var transport = new Transport();
        using var surface = Open(transport, out var view);
        using var cancellation = new CancellationTokenSource();
        await using var field = await surface.PrepareCredentialAsync(
            Site, CredentialFieldKind.Password, cancellation.Token);
        Assert.NotNull(field);
        switch (change)
        {
            case "agent":
                surface.SetAgentActivity(true);
                break;
            case "attachment":
                surface.BindPhysicalInputGate(null);
                break;
            case "navigation":
                view.RaiseNavigationStarted(Page);
                view.RaiseNavigationCompleted(Page, isSuccess: true);
                break;
            case "physical-input":
                surface.ExecuteEditCommand(BrowserEditCommand.SelectAll);
                break;
            case "cancel":
                await cancellation.CancelAsync();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(change));
        }

        using var material = SecretMaterial.CopyFrom("synthetic"u8);
        Assert.False(await field.FillAsync(material, CancellationToken.None));
        Assert.DoesNotContain(transport.Calls, static call => call.Payload.Contains("synthetic", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AHumanAttachmentAndIdleAgentAreRequired()
    {
        var transport = new Transport();
        using var surface = Open(transport, out _);
        surface.SetAgentActivity(true);
        Assert.Null(await surface.PrepareCredentialAsync(
            Site, CredentialFieldKind.Password, CancellationToken.None));
        surface.SetAgentActivity(false);
        surface.BindPhysicalInputGate(null);
        Assert.Null(await surface.PrepareCredentialAsync(
            Site, CredentialFieldKind.Password, CancellationToken.None));
        Assert.Empty(transport.Calls);

        surface.BindPhysicalInputGate(static _ => false);
        await using var field = await surface.PrepareCredentialAsync(
            Site, CredentialFieldKind.Password, CancellationToken.None);
        Assert.NotNull(field);
        using var material = SecretMaterial.CopyFrom("synthetic"u8);
        Assert.False(await field.FillAsync(material, CancellationToken.None));
        Assert.DoesNotContain(transport.Calls, static call => call.Payload.Contains("synthetic", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(CredentialFieldKind.Password, "password")]
    [InlineData(CredentialFieldKind.OneTimeCode, "otp")]
    [InlineData(CredentialFieldKind.Username, "username")]
    public async Task OneShotFillUsesAnIsolatedReferenceAndDataArgument(
        CredentialFieldKind kind, string expected)
    {
        var transport = new Transport();
        using var surface = Open(transport, out var view);
        using var material = SecretMaterial.CopyFrom("synthetic\"\\🔑"u8);
        await using var field = await surface.PrepareCredentialAsync(Site, kind, CancellationToken.None);
        Assert.NotNull(field);
        var epoch = surface.State.InputEpoch;
        Assert.True(await field.FillAsync(material, CancellationToken.None));
        Assert.False(await field.FillAsync(material, CancellationToken.None));
        Assert.Equal(epoch + 1, surface.State.InputEpoch);
        Assert.False(material.IsDisposed);
        await field.DisposeAsync();
        Assert.Equal([
            "Page.getFrameTree", "Page.createIsolatedWorld", "Runtime.callFunctionOn",
            "Page.getFrameTree", "Runtime.callFunctionOn", "Runtime.releaseObjectGroup",
        ], transport.Calls.Select(static call => call.Method), StringComparer.Ordinal);

        using var world = JsonDocument.Parse(transport.Calls[1].Payload);
        Assert.Equal("main", world.RootElement.GetProperty("frameId").GetString());
        Assert.False(world.RootElement.GetProperty("grantUniveralAccess").GetBoolean());
        using var probe = JsonDocument.Parse(transport.Calls[2].Payload);
        Assert.Equal(41, probe.RootElement.GetProperty("executionContextId").GetInt32());
        Assert.Equal(expected, probe.RootElement.GetProperty("arguments")[1].GetProperty("value").GetString());
        using var fill = JsonDocument.Parse(transport.Calls[4].Payload);
        Assert.Equal("formClosure", fill.RootElement.GetProperty("objectId").GetString());
        Assert.Equal("synthetic\"\\🔑", fill.RootElement.GetProperty("arguments")[0].GetProperty("value").GetString());
        Assert.DoesNotContain("synthetic", fill.RootElement.GetProperty("functionDeclaration").GetString(), StringComparison.Ordinal);
        Assert.DoesNotContain("synthetic", surface.State.ToString(), StringComparison.Ordinal);
        using var release = JsonDocument.Parse(transport.Calls[5].Payload);
        Assert.Equal(probe.RootElement.GetProperty("objectGroup").GetString(),
            release.RootElement.GetProperty("objectGroup").GetString());

        var snapshot = await surface.CaptureSnapshotAsync(
            BrowserDocumentBinding.FromState(surface.State), CancellationToken.None);
        Assert.False(snapshot.IsSuccess);
        Assert.Equal(0, view.SnapshotCount);
        var evaluation = await surface.EvaluateWithinOriginAsync(
            new BrowserEvaluateRequest(new SessionId("browser"), BrowserAutomationBinding.FromState(surface.State), "document.title"),
            BrowserNavigationOrigin.WorkspaceNetwork, CancellationToken.None);
        Assert.False(evaluation.IsSuccess);
        Assert.Null(view.LastEvaluateRequest);
    }

    [Theory]
    [InlineData("\"account\"", "string", true)]
    [InlineData("\"saved@example.test\"", "string", false)]
    [InlineData("false", "boolean", false)]
    public async Task AnotherUsernameInThePageIsReportedWithoutItsValue(string value, string type, bool expected)
    {
        var transport = new Transport { FillReply = $$"""{"result":{"result":{"type":"{{type}}","value":{{value}} } } }""" };
        using var surface = Open(transport, out _);
        await using var field = await surface.PrepareCredentialAsync(Site, CredentialFieldKind.Password, CancellationToken.None);
        Assert.NotNull(field);
        using var password = SecretMaterial.CopyFrom("synthetic"u8);

        Assert.False(await field.FillAsync(password, "test@example.test", CancellationToken.None));
        Assert.Equal(expected, field.AccountMismatch);
    }

    private static BrowserSurface Open(Transport transport, out RecordingEmbeddedBrowserView view)
    {
        view = new RecordingEmbeddedBrowserView { CredentialTransport = transport };
        var surface = new BrowserSurface(view, BrowserTestDestinationPolicy.Public, InlineBrowserUiDispatcher.Instance);
        surface.BindPhysicalInputGate(static _ => true);
        surface.Measure(new Size(800, 600));
        surface.Arrange(new Rect(0, 0, 800, 600));
        view.RaiseNavigationStarted(Page);
        view.RaiseNavigationCompleted(Page, isSuccess: true);
        return surface;
    }

    private sealed class Transport : ICefDevToolsTransport
    {
        private int _frameReads;
        public bool ChangeLoader { get; set; }

        public int InspectionMask { get; init; }

        public bool HasField { get; set; } = true;

        public string FillReply { get; init; } = """{"result":{"result":{"type":"boolean","value":true}}}""";

        public List<(string Method, string Payload)> Calls { get; } = [];

        public Task<string> ExecuteAsync(string method, string? parametersJson)
        {
            Calls.Add((method, parametersJson!));
            return Task.FromResult(method switch
            {
                "Page.getFrameTree" => FrameReply(),
                "Page.createIsolatedWorld" => """{"result":{"executionContextId":41}}""",
                "Runtime.callFunctionOn" => CallReply(parametersJson!),
                "Runtime.releaseObjectGroup" => """{"result":{}}""",
                _ => throw new InvalidOperationException(),
            });
        }

        private string CallReply(string payload)
        {
            using var request = JsonDocument.Parse(payload);
            if (request.RootElement.TryGetProperty("objectId", out _))
            {
                return FillReply;
            }

            if (request.RootElement.GetProperty("arguments")[1].GetProperty("value").ValueEquals("inspect"))
            {
                return """{"result":{"result":{"type":"number","value":0}}}""".Replace(
                    "0", InspectionMask.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
            }

            return HasField
                ? """{"result":{"result":{"type":"function","objectId":"formClosure"}}}"""
                : """{"result":{"result":{"type":"object","value":null}}}""";
        }

        private string FrameReply()
        {
            var loader = ChangeLoader ? ++_frameReads : 1;
            const string format = """
                {"result":{"frameTree":{"frame":{"id":"main","url":"https://identity.example.test/login","securityOrigin":"https://identity.example.test","loaderId":"LOADER"}}}}
                """;
            return format.Replace("LOADER", loader.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
        }
    }
}
