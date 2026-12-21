using Azesp.TestOps;
using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;
using Xunit;

namespace Azesp.TestOps.Tests;

public class ApiAssertionTests
{
    private static LoopbackHandler CreateHandler() => new();

    [Fact]
    public async Task Users_List_With_Required_Fields()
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
        var report = await runner.RunAsync(assertions);

        // Assert
        Assert.True(report.Success);
        Assert.Equal(1, report.PassedCount);
        Assert.Equal(0, report.FailedCount);
    }

    [Fact]
    public async Task Forbidden_Paths_Are_Detected()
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
        var report = await runner.RunAsync(assertions);

        // Assert
        Assert.False(report.Success);
        Assert.Equal(1, report.FailedCount);
        Assert.NotNull(report.Results[0].Failure);
        Assert.Contains("forbidden", report.Results[0].Failure!);
    }

    [Fact]
    public async Task Status_Code_Mismatch_Detected()
    {
        // Arrange
        var handler = CreateHandler();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("notfound", "GET", "api/notfound", 200)
        };

        // Act
        var report = await runner.RunAsync(assertions);

        // Assert
        Assert.False(report.Success);
        Assert.Equal(1, report.FailedCount);
        Assert.Equal(404, report.Results[0].ActualStatus);
    }

    [Fact]
    public async Task Unsafe_Method_DELETE_Rejected()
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
        var report = await runner.RunAsync(assertions);

        // Assert
        Assert.False(report.Success);
        Assert.Equal(1, report.UnsafeCount);
    }

    [Fact]
    public async Task JSON_Report_Round_Trip()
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
        var report = await runner.RunAsync(assertions);
        var json = RunReportSerializer.Serialize(report);
        var restored = RunReportSerializer.Deserialize(json);

        // Assert
        Assert.NotNull(json);
        Assert.Contains("\"success\"", json);
        Assert.Equal(report.Success, restored.Success);
    }

    [Fact]
    public async Task Missing_Required_Field_Detected()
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
        var report = await runner.RunAsync(assertions);

        // Assert
        Assert.False(report.Success);
        Assert.Equal(1, report.FailedCount);
        Assert.Contains("nonexistent", report.Results[0].Failure ?? "");
    }
}
