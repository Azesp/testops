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
    public async Task Method_In_Policy_Is_Allowed()
    {
        // Arrange
        var handler = CreateHandler();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        
        // Policy that includes POST
        var policy = new ExecutionPolicy
        {
            AuthorizedMethods = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "GET", "POST" }
        };
        var runner = new ApiRunner(client, policy: policy);

        var assertions = new[]
        {
            new ApiAssertion("post-allowed", "POST", "api/data", 201)
        };

        // Act
        var report = await runner.RunAsync(assertions);

        // Assert
        Assert.True(report.Success);
        Assert.Equal(1, report.PassedCount);
        Assert.Equal(0, report.UnsafeCount);
    }

    [Fact]
    public async Task Method_Not_In_Policy_Is_Rejected()
    {
        // Arrange
        var handler = CreateHandler();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        
        // Policy that excludes DELETE
        var policy = new ExecutionPolicy
        {
            AuthorizedMethods = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "GET", "POST" }
        };
        var runner = new ApiRunner(client, policy: policy);

        var assertions = new[]
        {
            new ApiAssertion("delete-rejected", "DELETE", "api/users/1", 204)
        };

        // Act
        var report = await runner.RunAsync(assertions);

        // Assert
        Assert.False(report.Success);
        Assert.Equal(1, report.UnsafeCount);
        Assert.Contains("not authorized", report.Results[0].Failure!);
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

    [Fact]
    public async Task Malformed_Json_Fails_Closed()
    {
        // Arrange
        var handler = new LoopbackHandlerWithMalformedJson();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("malformed-json", "GET", "api/malformed", 200,
                RequiredFields: new[] { "id" })
        };

        // Act
        var report = await runner.RunAsync(assertions);

        // Assert
        Assert.False(report.Success);
        Assert.Equal(1, report.FailedCount);
        Assert.Equal("Response body is not valid JSON; assertions cannot be verified.", report.Results[0].Failure);
    }

    [Fact]
    public async Task Forbidden_Path_With_Nested_Fails()
    {
        // Arrange
        var handler = CreateHandler();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("nested-forbidden", "GET", "api/users/1", 200,
                ForbiddenPaths: new[] { "$.password", "$.nested.secret" })
        };

        // Act
        var report = await runner.RunAsync(assertions);

        // Assert
        Assert.False(report.Success);
        Assert.Equal(1, report.FailedCount);
        Assert.Contains("nested paths not supported", report.Results[0].Failure!);
    }

    [Fact]
    public async Task Method_In_Policy_Is_Allowed_POST()
    {
        // Arrange
        var handler = CreateHandler();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        
        // Policy that includes POST
        var policy = new ExecutionPolicy
        {
            AuthorizedMethods = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "GET", "POST" }
        };
        var runner = new ApiRunner(client, policy: policy);

        var assertions = new[]
        {
            new ApiAssertion("post-allowed", "POST", "api/data", 201)
        };

        // Act
        var report = await runner.RunAsync(assertions);

        // Assert
        Assert.True(report.Success);
        Assert.Equal(1, report.PassedCount);
        Assert.Equal(0, report.UnsafeCount);
    }

    [Fact]
    public async Task Method_Not_In_Policy_Is_Rejected_POST()
    {
        // Arrange
        var handler = CreateHandler();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        
        // Policy that excludes POST
        var policy = new ExecutionPolicy
        {
            AuthorizedMethods = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "GET" }
        };
        var runner = new ApiRunner(client, policy: policy);

        var assertions = new[]
        {
            new ApiAssertion("post-rejected", "POST", "api/data", 201)
        };

        // Act
        var report = await runner.RunAsync(assertions);

        // Assert
        Assert.False(report.Success);
        Assert.Equal(1, report.UnsafeCount);
        Assert.Contains("not authorized", report.Results[0].Failure!);
    }

    [Fact]
    public async Task Unsupported_Root_Type_Fails()
    {
        // Arrange
        var handler = new LoopbackHandlerWithArray();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("array-root", "GET", "api/array", 200,
                RequiredFields: new[] { "id" })
        };

        // Act
        var report = await runner.RunAsync(assertions);

        // Assert
        Assert.False(report.Success);
        Assert.Equal(1, report.FailedCount);
        Assert.Contains("Unsupported JSON root type", report.Results[0].Failure!);
    }

    [Fact]
    public async Task Request_Timeout_Detected()
    {
        // Arrange
        var handler = new LoopbackHandlerWithDelay();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var runner = new ApiRunner(client, defaultTimeout: TimeSpan.FromMilliseconds(100));

        var assertions = new[]
        {
            new ApiAssertion("timeout-test", "GET", "api/delay", 200)
        };

        // Act
        var report = await runner.RunAsync(assertions);

        // Assert
        Assert.False(report.Success);
        Assert.Equal(1, report.FailedCount);
        Assert.Equal("Request timed out.", report.Results[0].Failure);
    }

    [Fact]
    public async Task Caller_Cancellation_Is_Detected()
    {
        // Arrange
        var handler = new LoopbackHandlerWithDelay(TimeSpan.FromSeconds(30));
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var runner = new ApiRunner(client);

        var cts = new CancellationTokenSource();
        var assertions = new[]
        {
            new ApiAssertion("cancel-test", "GET", "api/delay", 200)
        };

        // Act - cancel immediately
        cts.Cancel();
        var report = await runner.RunAsync(assertions, cts.Token);

        // Assert
        Assert.False(report.Success);
        Assert.Equal(1, report.CancelledCount);
        Assert.Equal("Cancelled before execution.", report.Results[0].Failure);
    }

    [Fact]
    public async Task Pre_Cancelled_Execution_Is_Detected()
    {
        // Arrange
        var handler = new LoopbackHandlerWithDelay();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var runner = new ApiRunner(client);

        // Create a pre-cancelled token
        var cts = new CancellationTokenSource();
        cts.Cancel();

        var assertions = new[]
        {
            new ApiAssertion("pre-cancelled", "GET", "api/delay", 200)
        };

        // Act
        var report = await runner.RunAsync(assertions, cts.Token);

        // Assert
        Assert.False(report.Success);
        Assert.Equal(1, report.CancelledCount);
        Assert.Equal("Cancelled before execution.", report.Results[0].Failure);
    }

    [Fact]
    public async Task Null_Assertion_Collections_Are_Handled()
    {
        // Arrange
        var handler = CreateHandler();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var runner = new ApiRunner(client);

        // Act & Assert - null collection should throw
        await Assert.ThrowsAsync<ArgumentNullException>(() => runner.RunAsync(null!));
    }

    [Fact]
    public async Task Empty_Assertion_Collections_Are_Handled()
    {
        // Arrange
        var handler = CreateHandler();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var runner = new ApiRunner(client);

        var assertions = Array.Empty<ApiAssertion>();

        // Act
        var report = await runner.RunAsync(assertions);

        // Assert - empty collection is valid, no assertions executed
        Assert.True(report.Success);
        Assert.Equal(0, report.PassedCount);
        Assert.Equal(0, report.FailedCount);
        Assert.Equal(0, report.Results.Count);
    }

    [Fact]
    public async Task Invalid_Expected_Status_Codes_Are_Handled()
    {
        // Arrange
        var handler = CreateHandler();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("invalid-status", "GET", "api/notfound", 999)  // Invalid status code
        };

        // Act
        var report = await runner.RunAsync(assertions);

        // Assert - should detect the actual status and fail
        Assert.False(report.Success);
        Assert.Equal(1, report.FailedCount);
    }

    [Fact]
    public async Task Supported_HTTP_Methods_Are_Allowed()
    {
        // Arrange
        var handler = new LoopbackHandlerWithAllMethods();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var runner = new ApiRunner(client);

        var methods = new[] { "GET", "POST", "PUT", "PATCH", "DELETE", "HEAD", "OPTIONS" };
        var assertions = methods.Select((m, i) => new ApiAssertion($"method-{m}", m, $"api/{m.ToLower()}", 200)).ToArray();

        // Act
        var report = await runner.RunAsync(assertions);

        // Assert - all should be allowed and succeed
        Assert.True(report.Success);
        Assert.Equal(7, report.PassedCount);
        Assert.Equal(0, report.UnsafeCount);
    }

    [Fact]
    public async Task Forbidden_Field_With_Null_Value_Is_Detected()
    {
        // Arrange
        var handler = new LoopbackHandlerWithNullSecret();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("null-secret", "GET", "api/null-secret", 200,
                ForbiddenPaths: new[] { "$.secret" })
        };

        // Act
        var report = await runner.RunAsync(assertions);

        // Assert - null value in forbidden field should still fail
        Assert.False(report.Success);
        Assert.Equal(1, report.FailedCount);
        Assert.Contains("forbidden", report.Results[0].Failure!);
    }

    [Fact]
    public async Task Missing_Forbidden_Field_Passes()
    {
        // Arrange
        var handler = CreateHandler();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("no-forbidden", "GET", "api/users", 200,
                ForbiddenPaths: new[] { "$.password", "$.secret" })
        };

        // Act
        var report = await runner.RunAsync(assertions);

        // Assert - should pass since forbidden fields are not present
        Assert.True(report.Success);
        Assert.Equal(1, report.PassedCount);
    }

    [Fact]
    public async Task Malformed_Json_With_Forbidden_Only_Assertion()
    {
        // Arrange
        var handler = new LoopbackHandlerWithMalformedJson();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("malformed-forbidden-only", "GET", "api/malformed", 200,
                ForbiddenPaths: new[] { "$.secret" })
        };

        // Act
        var report = await runner.RunAsync(assertions);

        // Assert - should fail closed even with only forbidden assertion
        Assert.False(report.Success);
        Assert.Equal(1, report.FailedCount);
        Assert.Contains("not valid JSON", report.Results[0].Failure!);
    }

    [Fact]
    public async Task Array_Root_With_Forbidden_Assertion()
    {
        // Arrange
        var handler = new LoopbackHandlerWithArray();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("array-forbidden", "GET", "api/array", 200,
                ForbiddenPaths: new[] { "$.secret" })
        };

        // Act
        var report = await runner.RunAsync(assertions);

        // Assert - should fail due to unsupported root type
        Assert.False(report.Success);
        Assert.Equal(1, report.FailedCount);
        Assert.Contains("Unsupported JSON root type", report.Results[0].Failure!);
    }

    [Fact]
    public async Task Scalar_Root_Fails()
    {
        // Arrange
        var handler = new LoopbackHandlerWithScalar();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("scalar-root", "GET", "api/scalar", 200,
                RequiredFields: new[] { "id" })
        };

        // Act
        var report = await runner.RunAsync(assertions);

        // Assert - should fail due to unsupported scalar root
        Assert.False(report.Success);
        Assert.Equal(1, report.FailedCount);
        Assert.Contains("Unsupported JSON root type", report.Results[0].Failure!);
    }

    [Fact]
    public async Task Null_Root_Fails()
    {
        // Arrange
        var handler = new LoopbackHandlerWithNull();
        var client = new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
        var runner = new ApiRunner(client);

        var assertions = new[]
        {
            new ApiAssertion("null-root", "GET", "api/null", 200,
                RequiredFields: new[] { "id" })
        };

        // Act
        var report = await runner.RunAsync(assertions);

        // Assert - should fail due to unsupported null root
        Assert.False(report.Success);
        Assert.Equal(1, report.FailedCount);
        Assert.Contains("Unsupported JSON root type", report.Results[0].Failure!);
    }
}

/// <summary>
/// DelegatingHandler that returns all HTTP methods for testing.
/// </summary>
internal sealed class LoopbackHandlerWithAllMethods : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var content = new StringContent("{\"id\": 1, \"method\": \"" + request.Method + "\"}");
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = content });
    }
}

/// <summary>
/// DelegatingHandler that returns a response with a null secret field.
/// </summary>
internal sealed class LoopbackHandlerWithNullSecret : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var content = new StringContent("{\"id\": 1, \"secret\": null}");
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = content });
    }
}

/// <summary>
/// DelegatingHandler that returns a JSON scalar root for testing.
/// </summary>
internal sealed class LoopbackHandlerWithScalar : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var content = new StringContent("\"scalar value\"");
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = content });
    }
}

/// <summary>
/// DelegatingHandler that returns a JSON null root for testing.
/// </summary>
internal sealed class LoopbackHandlerWithNull : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var content = new StringContent("null");
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = content });
    }
}
