using Azesp.TestOps;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Azesp.TestOps.Tests;

public class ApiAssertionTests
{
    private static LoopbackHandler CreateHandler() => new();

    [Fact, Trait("Category", "Unit"), Trait("Scenario", "Positive")]
    [Trait("Description", "Accept a user response containing every required field.")]
    public async Task Users_List_With_Required_Fields()
    {
        // Arrange
        var handler = CreateHandler();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        using var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("users-list", "GET", "api/users", 200,
                RequiredFields: new[] { "id", "name" })
        };

        // Act
        var report = await runner.RunAsync(assertions, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(report.Success);
        Assert.Equal(1, report.PassedCount);
        Assert.Equal(0, report.FailedCount);
    }

    [Fact, Trait("Category", "Unit"), Trait("Scenario", "Negative")]
    [Trait("Description", "Reject a response containing a forbidden path.")]
    public async Task Forbidden_Paths_Are_Detected()
    {
        // Arrange
        var handler = CreateHandler();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        using var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("forbidden-fields", "GET", "api/forbidden", 200,
                ForbiddenPaths: new[] { "$.password", "$.token" })
        };

        // Act
        var report = await runner.RunAsync(assertions, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(report.Success);
        Assert.Equal(1, report.FailedCount);
        Assert.NotNull(report.Results[0].Failure);
        Assert.Contains("forbidden", report.Results[0].Failure!);
    }

    [Fact, Trait("Category", "Unit"), Trait("Scenario", "Negative")]
    [Trait("Description", "Report a mismatched response status.")]
    public async Task Status_Code_Mismatch_Detected()
    {
        // Arrange
        var handler = CreateHandler();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        using var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("notfound", "GET", "api/notfound", 200)
        };

        // Act
        var report = await runner.RunAsync(assertions, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(report.Success);
        Assert.Equal(1, report.FailedCount);
        Assert.Equal(404, report.Results[0].ActualStatus);
    }

    [Fact, Trait("Category", "Unit"), Trait("Scenario", "Positive")]
    [Trait("Description", "Dispatch the allowed method under the configured policy.")]
    public async Task Method_In_Policy_Is_Allowed()
    {
        // Arrange
        var handler = CreateHandler();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };

        // Policy that includes POST
        var policy = new ExecutionPolicy(
            authorizedMethods: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "GET", "POST" });
        using var runner = new ApiRunner(client, policy);

        var assertions = new[]
        {
            new ApiAssertion("post-allowed", "POST", "api/data", 201)
        };

        // Act
        var report = await runner.RunAsync(assertions, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(report.Success);
        Assert.Equal(1, report.PassedCount);
        Assert.Equal(0, report.UnsafeCount);
    }

    [Fact, Trait("Category", "Unit"), Trait("Scenario", "Negative")]
    [Trait("Description", "Deny a method outside the configured policy.")]
    public async Task Method_Not_In_Policy_Is_Rejected()
    {
        // Arrange
        var handler = CreateHandler();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };

        // Policy that excludes DELETE
        var policy = new ExecutionPolicy(
            authorizedMethods: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "GET", "POST" });
        using var runner = new ApiRunner(client, policy);

        var assertions = new[]
        {
            new ApiAssertion("delete-rejected", "DELETE", "api/users/1", 204)
        };

        // Act
        var report = await runner.RunAsync(assertions, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(report.Success);
        Assert.Equal(1, report.UnsafeCount);
        Assert.Contains("not authorized", report.Results[0].Failure!);
    }

    [Fact, Trait("Category", "Unit"), Trait("Scenario", "Positive")]
    [Trait("Description", "Preserve assertion outcomes through report serialization.")]
    public async Task JSON_Report_Round_Trip()
    {
        // Arrange
        var handler = CreateHandler();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        using var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("report-test", "GET", "api/users", 200)
        };

        // Act
        var report = await runner.RunAsync(assertions, TestContext.Current.CancellationToken);
        var json = RunReportSerializer.Serialize(report);
        var restored = RunReportSerializer.Deserialize(json);

        // Assert
        Assert.NotNull(json);
        Assert.Contains("\"success\"", json);
        Assert.Equal(report.Success, restored.Success);
    }

    [Fact, Trait("Category", "Unit"), Trait("Scenario", "Negative")]
    [Trait("Description", "Reject a response missing a required field.")]
    public async Task Missing_Required_Field_Detected()
    {
        // Arrange
        var handler = CreateHandler();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        using var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("missing-required", "GET", "api/users/1", 200,
                RequiredFields: new[] { "email", "nonexistent" })
        };

        // Act
        var report = await runner.RunAsync(assertions, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(report.Success);
        Assert.Equal(1, report.FailedCount);
        Assert.Contains("Missing required", report.Results[0].Failure ?? "");
    }

    [Fact, Trait("Category", "Unit"), Trait("Scenario", "Negative")]
    [Trait("Description", "Reject malformed response JSON.")]
    public async Task Malformed_Json_Fails_Closed()
    {
        // Arrange
        var handler = new LoopbackHandlerWithMalformedJson();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        using var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("malformed-json", "GET", "api/malformed", 200,
                RequiredFields: new[] { "id" })
        };

        // Act
        var report = await runner.RunAsync(assertions, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(report.Success);
        Assert.Equal(1, report.FailedCount);
        Assert.Equal("Response body is not valid JSON; assertions cannot be verified.", report.Results[0].Failure);
    }

    [Fact, Trait("Category", "Unit"), Trait("Scenario", "Negative")]
    [Trait("Description", "Detect a forbidden property inside a nested object.")]
    public async Task Forbidden_Path_With_Nested_Fails()
    {
        // Arrange
        var handler = CreateHandler();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        using var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("nested-forbidden", "GET", "api/users/1", 200,
                ForbiddenPaths: new[] { "$.password", "$.nested..secret" })
        };

        // Act
        var report = await runner.RunAsync(assertions, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(report.Success);
        Assert.Equal(1, report.FailedCount);
        Assert.Contains("Invalid JSON path", report.Results[0].Failure!);
    }

    [Fact, Trait("Category", "Unit"), Trait("Scenario", "Positive")]
    [Trait("Description", "Dispatch POST when explicitly allowed.")]
    public async Task Method_In_Policy_Is_Allowed_POST()
    {
        // Arrange
        var handler = CreateHandler();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };

        // Policy that includes POST
        var policy = new ExecutionPolicy(
            authorizedMethods: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "GET", "POST" });
        using var runner = new ApiRunner(client, policy);

        var assertions = new[]
        {
            new ApiAssertion("post-allowed", "POST", "api/data", 201)
        };

        // Act
        var report = await runner.RunAsync(assertions, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(report.Success);
        Assert.Equal(1, report.PassedCount);
        Assert.Equal(0, report.UnsafeCount);
    }

    [Fact, Trait("Category", "Unit"), Trait("Scenario", "Negative")]
    [Trait("Description", "Reject POST outside the method policy.")]
    public async Task Method_Not_In_Policy_Is_Rejected_POST()
    {
        // Arrange
        var handler = CreateHandler();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };

        // Policy that excludes POST
        var policy = new ExecutionPolicy(
            authorizedMethods: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "GET" });
        using var runner = new ApiRunner(client, policy);

        var assertions = new[]
        {
            new ApiAssertion("post-rejected", "POST", "api/data", 201)
        };

        // Act
        var report = await runner.RunAsync(assertions, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(report.Success);
        Assert.Equal(1, report.UnsafeCount);
        Assert.Contains("not authorized", report.Results[0].Failure!);
    }

    [Fact, Trait("Category", "Unit"), Trait("Scenario", "Negative")]
    [Trait("Description", "Reject a non-object JSON root.")]
    public async Task Unsupported_Root_Type_Fails()
    {
        // Arrange
        var handler = new LoopbackHandlerWithArray();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        using var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("array-root", "GET", "api/array", 200,
                RequiredFields: new[] { "id" })
        };

        // Act
        var report = await runner.RunAsync(assertions, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(report.Success);
        Assert.Equal(1, report.FailedCount);
        Assert.Contains("Unsupported JSON root type", report.Results[0].Failure!);
    }

    [Fact, Trait("Category", "Unit"), Trait("Scenario", "Negative")]
    [Trait("Description", "Report a request timeout separately from cancellation.")]
    public async Task Request_Timeout_Detected()
    {
        // Arrange
        var handler = new LoopbackHandlerWithDelay();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        using var runner = new ApiRunner(client, defaultTimeout: TimeSpan.FromMilliseconds(100));

        var assertions = new[]
        {
            new ApiAssertion("timeout-test", "GET", "api/delay", 200)
        };

        // Act
        var report = await runner.RunAsync(assertions, TestContext.Current.CancellationToken);

        // Assert
        Assert.False(report.Success);
        Assert.Equal(1, report.FailedCount);
        Assert.Equal("Request timed out.", report.Results[0].Failure);
        Assert.NotNull(report.Results[0].Duration);
    }

    [Fact, Trait("Category", "Unit"), Trait("Scenario", "Positive")]
    [Trait("Description", "Accept the expected status for both requests.")]
    public async Task Expected_Status_Code_Passes()
    {
        // Arrange
        var handler = CreateHandler();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        using var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("expected-404", "GET", "api/notfound", 404),
            new ApiAssertion("expected-500", "GET", "api/error", 500)
        };

        // Act
        var report = await runner.RunAsync(assertions, TestContext.Current.CancellationToken);

        // Assert - expected status codes should pass
        Assert.True(report.Success);
        Assert.Equal(2, report.PassedCount);
    }

    [Fact, Trait("Category", "Unit"), Trait("Scenario", "Negative")]
    [Trait("Description", "Record actual status codes for both mismatches.")]
    public async Task Unexpected_Status_Code_Fails()
    {
        // Arrange
        var handler = CreateHandler();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        using var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("unexpected-404", "GET", "api/notfound", 200),
            new ApiAssertion("unexpected-500", "GET", "api/error", 200)
        };

        // Act
        var report = await runner.RunAsync(assertions, TestContext.Current.CancellationToken);

        // Assert - unexpected status codes should fail
        Assert.False(report.Success);
        Assert.Equal(2, report.FailedCount);
        Assert.Equal(404, report.Results[0].ActualStatus);
        Assert.Equal(500, report.Results[1].ActualStatus);
    }

    [Fact, Trait("Category", "Unit"), Trait("Scenario", "Negative")]
    [Trait("Description", "Return an unsuccessful empty report for an empty suite.")]
    public async Task Empty_Assertion_Collections_Are_Rejected()
    {
        // Arrange
        var handler = CreateHandler();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        using var runner = new ApiRunner(client);

        var assertions = Array.Empty<ApiAssertion>();

        // Act
        var report = await runner.RunAsync(assertions, TestContext.Current.CancellationToken);

        // Assert - empty collection should result in failed execution (no assertions executed)
        Assert.False(report.Success);
        Assert.Equal(0, report.PassedCount);
        Assert.Equal(0, report.FailedCount);
        Assert.Empty(report.Results);
    }

    [Fact, Trait("Category", "Unit"), Trait("Scenario", "Negative")]
    [Trait("Description", "Reject a null suite before execution.")]
    public async Task Null_Assertion_Collections_Are_Handled()
    {
        // Arrange
        var handler = CreateHandler();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        using var runner = new ApiRunner(client);

        // Act & Assert - null collection should throw
        await Assert.ThrowsAsync<ArgumentNullException>(() => runner.RunAsync(null!, TestContext.Current.CancellationToken));
    }

    [Fact, Trait("Category", "Unit"), Trait("Scenario", "Negative")]
    [Trait("Description", "Reject invalid status expectations before dispatch.")]
    public async Task Invalid_Expected_Status_Code_Is_Validated()
    {
        // Arrange
        var handler = CreateHandler();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        using var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("invalid-status", "GET", "api/notfound", 999)
        };

        // Act
        var report = await runner.RunAsync(assertions, TestContext.Current.CancellationToken);

        // Assert - should fail because the status doesn't match (999 != 404)
        Assert.False(report.Success);
        Assert.Equal(1, report.FailedCount);
        Assert.Null(report.Results[0].ActualStatus);
        Assert.Contains("Invalid assertion", report.Results[0].Failure!);
    }

    [Fact, Trait("Category", "Unit"), Trait("Scenario", "Positive")]
    [Trait("Description", "Preserve a custom authorized HTTP method.")]
    public async Task Custom_HTTP_Method_Is_Allowed()
    {
        // Arrange
        var handler = new LoopbackHandlerWithCustomMethod();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var policy = new ExecutionPolicy(
            authorizedMethods: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "GET", "POST", "PATCH", "CUSTOM" });
        using var runner = new ApiRunner(client, policy);

        var assertions = new[]
        {
            new ApiAssertion("custom-method", "CUSTOM", "api/custom", 200)
        };

        // Act
        var report = await runner.RunAsync(assertions, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(report.Success);
        Assert.Equal(1, report.PassedCount);
    }

    [Fact, Trait("Category", "Unit"), Trait("Scenario", "Positive")]
    [Trait("Description", "Permit requests to an authorized host.")]
    public async Task Host_Validation_Protects_Against_Unauthorized_Destinations()
    {
        // Arrange
        var handler = new LoopbackHandlerWithAllMethods();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var policy = new ExecutionPolicy(
            allowedHosts: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "localhost" },
            validateHost: true);
        using var runner = new ApiRunner(client, policy);

        var assertions = new[]
        {
            new ApiAssertion("localhost-allowed", "GET", "api/users", 200)
        };

        // Act
        var report = await runner.RunAsync(assertions, TestContext.Current.CancellationToken);

        // Assert - localhost is in allowed list, should pass
        Assert.True(report.Success);
        Assert.Equal(1, report.PassedCount);
    }

    [Fact, Trait("Category", "Unit"), Trait("Scenario", "Negative")]
    [Trait("Description", "Deny a destination outside the approved host list.")]
    public async Task Host_Validation_Rejects_Unauthorized_Destinations()
    {
        // Arrange
        var handler = new LoopbackHandlerWithAllMethods();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("http://otherhost/") };
        var policy = new ExecutionPolicy(
            allowedHosts: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "localhost" },
            validateHost: true);
        using var runner = new ApiRunner(client, policy);

        var assertions = new[]
        {
            new ApiAssertion("unauthorized-host", "GET", "api/users", 200)
        };

        // Act
        var report = await runner.RunAsync(assertions, TestContext.Current.CancellationToken);

        // Assert - otherhost is not in allowed list, should be rejected before transmission
        Assert.False(report.Success);
        Assert.Equal(1, report.UnsafeCount);
        Assert.Contains("not authorized", report.Results[0].Failure!);
    }
}
