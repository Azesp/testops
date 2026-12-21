using Azesp.TestOps;
using Xunit;

namespace Azesp.TestOps.Tests;

public class ApiAssertionTests
{
    private static LoopbackHandler CreateHandler() => new();

    [Fact]
    public void Users_List_With_Required_Fields()
    {
        // Arrange
        var handler = CreateHandler();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("users-list", "GET", "api/users", 200,
                RequiredFields: new[] { "id", "name" })
        };

        // Act
        var report = runner.RunAsync(assertions).Result;

        // Assert
        Assert.True(report.Success, "successful call must pass");
        Assert.Equal(1, report.PassedCount, "one assertion passed");
        Assert.Equal(0, report.FailedCount, "no failures");
    }

    [Fact]
    public void Forbidden_Paths_Are_Detected()
    {
        // Arrange
        var handler = CreateHandler();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("forbidden-fields", "GET", "api/forbidden", 200,
                ForbiddenPaths: new[] { "$.password", "$.token" })
        };

        // Act
        var report = runner.RunAsync(assertions).Result;

        // Assert
        Assert.False(report.Success, "forbidden path detection must fail");
        Assert.Equal(1, report.FailedCount, "one failure (forbidden field)");
        Assert.Contains("forbidden", report.Results[0].Failure ?? "", "error mentions forbidden");
    }

    [Fact]
    public void Status_Code_Mismatch_Detected()
    {
        // Arrange
        var handler = CreateHandler();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("notfound", "GET", "api/notfound", 200)  // expecting 200, but get 404
        };

        // Act
        var report = runner.RunAsync(assertions).Result;

        // Assert
        Assert.False(report.Success, "404 must fail expectation");
        Assert.Equal(1, report.FailedCount, "status mismatch is a failure");
        Assert.Equal(404, report.Results[0].ActualStatus, "actual status recorded");
    }

    [Fact]
    public void Unsafe_Method_DELETE_Rejected()
    {
        // Arrange
        var handler = CreateHandler();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("delete-rejected", "DELETE", "api/users/1", 204)
        };

        // Act
        var report = runner.RunAsync(assertions).Result;

        // Assert
        Assert.False(report.Success, "DELETE must be rejected");
        Assert.Equal(1, report.UnsafeCount, "unsafe method rejected");
    }

    [Fact]
    public void JSON_Report_Round_Trip()
    {
        // Arrange
        var handler = CreateHandler();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("report-test", "GET", "api/users", 200)
        };

        // Act
        var report = runner.RunAsync(assertions).Result;
        var json = RunReportSerializer.Serialize(report);
        var restored = RunReportSerializer.Deserialize(json);

        // Assert
        Assert.NotNull(json, "serialized report must not be empty");
        Assert.Contains("\"success\"", json, "JSON must contain success field");
        Assert.Equal(report.Success, restored.Success, "round-trip preserves success");
    }

    [Fact]
    public void Missing_Required_Field_Detected()
    {
        // Arrange
        var handler = CreateHandler();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("missing-required", "GET", "api/users/1", 200,
                RequiredFields: new[] { "email", "nonexistent" })
        };

        // Act
        var report = runner.RunAsync(assertions).Result;

        // Assert
        Assert.False(report.Success, "missing required field must fail");
        Assert.Equal(1, report.FailedCount, "one failure");
        Assert.Contains("nonexistent", report.Results[0].Failure ?? "", "missing field mentioned");
    }
}
