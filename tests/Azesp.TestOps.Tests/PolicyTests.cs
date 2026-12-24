using System.Net;
using System.Text.Json;
using Xunit;

namespace Azesp.TestOps.Tests;

[Trait("Category", "Regression")]
public class PolicyTests
{
    private sealed class Probe(string body = "{}", int status = 200) : HttpMessageHandler
    {
        public List<string> Calls { get; } = [];
        public TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Calls.Add(request.Method.Method);
            Entered.TrySetResult();
            if (body == "wait")
                await Task.Delay(Timeout.Infinite, token);
            if (body == "throw")
                throw new HttpRequestException("Authorization: Bearer private-marker");
            var response = new HttpResponseMessage((HttpStatusCode)status) { Content = new StringContent(body) };
            if (status == 302)
                response.Headers.Location = new Uri("https://outside.invalid/");
            return response;
        }
    }

    private static ApiRunner Create(Probe probe, ExecutionPolicy? policy = null, string origin = "http://localhost/") =>
        new(new HttpClient(probe) { BaseAddress = new Uri(origin) }, policy);

    [Theory, Trait("Scenario", "Positive"), Trait("Description", "Dispatch each authorized token once without network access.")]
    [InlineData("GET")]
    [InlineData("HEAD")]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("OPTIONS")]
    [InlineData("DELETE")]
    [InlineData("X-Verify")]
    public async Task AuthorizedMethodIsPreserved(string method)
    {
        var probe = new Probe();
        using var runner = Create(probe, new ExecutionPolicy(new HashSet<string> { method }));
        Assert.True((await runner.RunAsync([new("request", method, "api", 200)], TestContext.Current.CancellationToken)).Success);
        Assert.Equal(method, Assert.Single(probe.Calls));
    }

    [Theory, Trait("Scenario", "Negative"), Trait("Description", "Reject unauthorized destinations, malformed tokens and paths before dispatch.")]
    [InlineData("GET", "//outside.invalid", "id")]
    [InlineData("GET", "https://outside.invalid/", "id")]
    [InlineData("GET", "http://localhost:81/", "id")]
    [InlineData("GET", @"\\outside.invalid", "id")]
    [InlineData("POST", "api", "id")]
    [InlineData("GET\n", "api", "id")]
    [InlineData("GET", "api", "$..id")]
    [InlineData("GET", "api", "/id")]
    [InlineData("GET", "api", "$.items[0]")]
    public async Task DenialMakesNoCalls(string method, string path, string field)
    {
        var probe = new Probe();
        using var runner = Create(probe);
        Assert.False((await runner.RunAsync([new("request", method, path, 200, [field])], TestContext.Current.CancellationToken)).Success);
        Assert.Empty(probe.Calls);
    }

    [Theory, Trait("Scenario", "Negative"), Trait("Description", "Default policy denies non-loopback and credential-bearing origins.")]
    [InlineData("http://outside.invalid/")]
    [InlineData("http://user@localhost/")]
    public async Task InvalidOrigin(string origin)
    {
        var probe = new Probe();
        using var runner = Create(probe, origin: origin);
        Assert.Equal(1, (await runner.RunAsync([new("fixture", "GET", "api", 200)], TestContext.Current.CancellationToken)).UnsafeCount);
        Assert.Empty(probe.Calls);
    }

    [Fact, Trait("Scenario", "Negative"), Trait("Description", "Redirect location never receives a second request.")]
    public async Task NoRedirect()
    {
        var probe = new Probe(status: 302);
        using var runner = Create(probe);
        Assert.False((await runner.RunAsync([new("case", "GET", "api", 302)], TestContext.Current.CancellationToken)).Success);
        Assert.Single(probe.Calls);
    }

    [Theory, Trait("Scenario", "Negative"), Trait("Description", "Forbidden-only checks reject malformed documents, ambiguous keys and nested secrets.")]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("42")]
    [InlineData("""{"user":{"secret":null}}""")]
    [InlineData("""{"user":{},"user":{}}""")]
    public async Task ForbiddenOnlyFailsClosed(string body)
    {
        using var runner = Create(new Probe(body));
        Assert.False((await runner.RunAsync([new("private-marker", "GET", "api", 200, ForbiddenPaths: ["$.user.secret"])], TestContext.Current.CancellationToken)).Success);
    }

    [Theory, Trait("Scenario", "Mixed"), Trait("Description", "Reject incorrect catalog values even with HTTP success and matching property names.")]
    [InlineData("""{"product":{"id":1,"name":"Desk"}}""", true)]
    [InlineData("""{"product":{"id":"1","name":"Desk"}}""", false)]
    [InlineData("""{"product":{"id":2,"name":"Desk"}}""", false)]
    [InlineData("""{"product":{"id":1,"name":"Wrong"}}""", false)]
    [InlineData("""{"product":{}}""", false)]
    public async Task ExactProduct(string body, bool success)
    {
        using var runner = Create(new Probe(body));
        var expected = new Dictionary<string, JsonElement>
        {
            ["$.product.id"] = JsonSerializer.SerializeToElement(1),
            ["product.name"] = JsonSerializer.SerializeToElement("Desk")
        };
        Assert.Equal(success, (await runner.RunAsync([new("product", "GET", "api", 200, ExpectedValues: expected)], TestContext.Current.CancellationToken)).Success);
    }

    [Theory, Trait("Scenario", "Negative"), Trait("Description", "Caller cancellation stops dispatch before or during the first request.")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Cancel(bool before)
    {
        var probe = new Probe("wait");
        using var runner = Create(probe);
        using var source = new CancellationTokenSource();
        if (before) source.Cancel();
        var item = new ApiAssertion("query", "GET", "api", 200);
        var pending = runner.RunAsync([item, item], source.Token);
        if (!before)
        {
            await probe.Entered.Task.WaitAsync(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken);
            source.Cancel();
        }
        Assert.Equal(1, (await pending).CancelledCount);
        Assert.Equal(before ? 0 : 1, probe.Calls.Count);
    }

    [Fact, Trait("Scenario", "Negative"), Trait("Description", "Serialized failure contains neither caller labels nor transport messages.")]
    public async Task SafeFailure()
    {
        using var runner = Create(new Probe("throw"));
        var report = await runner.RunAsync([new("private-marker", "GET", "api", 200)], TestContext.Current.CancellationToken);
        string json = RunReportSerializer.Serialize(report);
        Assert.DoesNotContain("private-marker", json);
        Assert.Equal(1, RunReportSerializer.Deserialize(json).FailedCount);
    }

    [Fact, Trait("Scenario", "Negative"), Trait("Description", "Reject disposed JSON before dispatch and continue with the next case.")]
    public async Task DisposedExpectationDoesNotAbortSuite()
    {
        var probe = new Probe();
        using var runner = Create(probe);
        JsonElement value;
        using (var document = JsonDocument.Parse("123"))
            value = document.RootElement;
        var invalid = new ApiAssertion("private-marker", "GET", "api", 200,
            ExpectedValues: new Dictionary<string, JsonElement> { ["id"] = value });
        var report = await runner.RunAsync([invalid, new("next", "GET", "api", 200)],
            TestContext.Current.CancellationToken);
        Assert.Single(probe.Calls);
        Assert.Equal("Invalid JSON path or expected value.", report.Results[0].Failure);
        Assert.Null(report.Results[0].ActualStatus);
        Assert.Equal(AssertionStatus.Passed, report.Results[1].Status);
        Assert.DoesNotContain("private-marker", RunReportSerializer.Serialize(report));
    }
}
