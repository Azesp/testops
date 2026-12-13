using Azesp.TestOps;
using Azesp.TestOps.Tests;

static void Assert(bool condition, string message)
{
    if (!condition) throw new Exception($"Assertion failed: {message}");
}

// ── Positive: successful API call with required fields ─────────────────────────
{
    var handler = new LoopbackHandler();
    var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
    var runner = new ApiRunner(client);

    var assertions = new[]
    {
        new ApiAssertion("users-list", "GET", "api/users", 200,
            RequiredFields: new[] { "id", "name" })
    };

    var report = runner.RunAsync(assertions).Result;
    Assert(report.Success, "successful call must pass");
    Assert(report.PassedCount == 1, "one assertion passed");
    Assert(report.FailedCount == 0, "no failures");
    Console.WriteLine("PASS: users-list with required fields");
}

// ── Positive: forbidden paths are detected ─────────────────────────────────────
{
    var handler = new LoopbackHandler();
    var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
    var runner = new ApiRunner(client);

    var assertions = new[]
    {
        new ApiAssertion("forbidden-fields", "GET", "api/forbidden", 200,
            ForbiddenPaths: new[] { "$.password", "$.token" })
    };

    var report = runner.RunAsync(assertions).Result;
    Assert(!report.Success, "forbidden path detection must fail");
    Assert(report.FailedCount == 1, "one failure (forbidden field)");
    Assert(report.Results[0].Failure?.Contains("forbidden") == true, "error mentions forbidden");
    Console.WriteLine("PASS: forbidden paths detected");
}

// ── Positive: 404 Not Found detected ───────────────────────────────────────────
{
    var handler = new LoopbackHandler();
    var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
    var runner = new ApiRunner(client);

    var assertions = new[]
    {
        new ApiAssertion("notfound", "GET", "api/notfound", 200)  // expecting 200, but get 404
    };

    var report = runner.RunAsync(assertions).Result;
    Assert(!report.Success, "404 must fail expectation");
    Assert(report.FailedCount == 1, "status mismatch is a failure");
    Assert(report.Results[0].ActualStatus == 404, "actual status recorded");
    Console.WriteLine("PASS: status code mismatch detected");
}

// ── Positive: unsafe methods rejected ──────────────────────────────────────────
{
    var handler = new LoopbackHandler();
    var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
    var runner = new ApiRunner(client);

    var assertions = new[]
    {
        new ApiAssertion("delete-rejected", "DELETE", "api/users/1", 204)
    };

    var report = runner.RunAsync(assertions).Result;
    Assert(!report.Success, "DELETE must be rejected");
    Assert(report.UnsafeCount == 1, "unsafe method rejected");
    Console.WriteLine("PASS: unsafe method DELETE rejected");
}

// ── Positive: JSON report round-trip ────────────────────────────────────────────
{
    var handler = new LoopbackHandler();
    var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
    var runner = new ApiRunner(client);

    var assertions = new[]
    {
        new ApiAssertion("report-test", "GET", "api/users", 200)
    };

    var report = runner.RunAsync(assertions).Result;
    var json = RunReportSerializer.Serialize(report);
    Assert(!string.IsNullOrEmpty(json), "serialized report must not be empty");
    Assert(json.Contains("\"success\""), "JSON must contain success field");
    var restored = RunReportSerializer.Deserialize(json);
    Assert(restored.Success == report.Success, "round-trip preserves success");
    Console.WriteLine("PASS: JSON report round-trip");
}

// ── Positive: negative JSON fields rejected ────────────────────────────────────
{
    var handler = new LoopbackHandler();
    var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
    var runner = new ApiRunner(client);

    var assertions = new[]
    {
        new ApiAssertion("missing-required", "GET", "api/users/1", 200,
            RequiredFields: new[] { "email", "nonexistent" })
    };

    var report = runner.RunAsync(assertions).Result;
    Assert(!report.Success, "missing required field must fail");
    Assert(report.FailedCount == 1, "one failure");
    Assert(report.Results[0].Failure?.Contains("nonexistent") == true, "missing field mentioned");
    Console.WriteLine("PASS: missing required field detected");
}

Console.WriteLine();
Console.WriteLine("All Azesp.TestOps.Tests assertions passed.");
