using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;

namespace Azesp.TestOps;

/// <summary>
/// Configuration for execution policy that controls HTTP method, destination and redirect behavior.
/// </summary>
public sealed class ExecutionPolicy
{
    /// <summary>
    /// Gets the authorized HTTP methods. Immutable set.
    /// Defaults to GET, POST, PUT, PATCH, DELETE, HEAD, OPTIONS.
    /// </summary>
    public IReadOnlySet<string> AuthorizedMethods { get; }

    /// <summary>
    /// Gets the allowed destination hosts. Null means all hosts are allowed.
    /// </summary>
    public IReadOnlySet<string>? AllowedHosts { get; }

    /// <summary>
    /// Gets a value indicating whether to validate destination hosts.
    /// When true, requests to hosts not in AllowedHosts will fail.
    /// </summary>
    public bool ValidateHost { get; }

    private readonly HashSet<string> _authorizedMethods;
    private readonly HashSet<string>? _allowedHosts;

    /// <summary>
    /// Creates a new execution policy with default settings.
    /// All standard HTTP methods are authorized by default.
    /// </summary>
    public ExecutionPolicy()
    {
        _authorizedMethods = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "GET", "POST", "PUT", "PATCH", "DELETE", "HEAD", "OPTIONS" };
        AuthorizedMethods = _authorizedMethods.AsReadOnly();
        AllowedHosts = null;
        ValidateHost = false;
    }

    /// <summary>
    /// Creates a new execution policy with the specified authorized methods.
    /// </summary>
    /// <param name="authorizedMethods">The HTTP methods to authorize. Null or empty means all methods authorized.</param>
    /// <param name="allowedHosts">The allowed destination hosts. Null means all hosts are allowed.</param>
    /// <param name="validateHost">If true, validate that request hosts are in AllowedHosts.</param>
    public ExecutionPolicy(
        IReadOnlySet<string>? authorizedMethods = null,
        IReadOnlySet<string>? allowedHosts = null,
        bool validateHost = false)
    {
        _authorizedMethods = authorizedMethods != null
            ? new HashSet<string>(authorizedMethods.Where(m => !string.IsNullOrEmpty(m)), StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                { "GET", "POST", "PUT", "PATCH", "DELETE", "HEAD", "OPTIONS" };
        AuthorizedMethods = _authorizedMethods.AsReadOnly();
        _allowedHosts = allowedHosts?.Where(h => !string.IsNullOrEmpty(h)).Select(h => h!.Trim().ToLowerInvariant()).ToHashSet();
        AllowedHosts = _allowedHosts?.AsReadOnly();
        ValidateHost = validateHost;
    }

    /// <summary>
    /// Validates that the specified method is authorized.
    /// </summary>
    /// <param name="method">The HTTP method to validate.</param>
    /// <returns>True if authorized, false otherwise.</returns>
    public bool IsMethodAuthorized(string method)
    {
        return _authorizedMethods.Contains(method);
    }

    /// <summary>
    /// Validates that the specified URI host is authorized.
    /// </summary>
    /// <param name="host">The host to validate.</param>
    /// <returns>True if authorized or no host validation enabled, false otherwise.</returns>
    public bool IsHostAuthorized(string host)
    {
        if (_allowedHosts == null || !_allowedHosts.Any())
            return true;
        return _allowedHosts.Contains(host.ToLowerInvariant());
    }
}

/// <summary>
/// Executes <see cref="ApiAssertion"/> instances against a base URL using an injected <see cref="HttpClient"/>.
/// Safe endpoint validation, status code checking, required field presence and forbidden path redaction
/// are all performed without storing response body content.
/// </summary>
public sealed class ApiRunner
{
    private readonly HttpClient _client;
    private readonly TimeSpan _defaultTimeout;
    private readonly ExecutionPolicy _policy;

    /// <summary>
    /// Creates a new ApiRunner with default execution policy.
    /// All standard HTTP methods are authorized by default.
    /// </summary>
    /// <param name="client">The HTTP client to use for requests.</param>
    /// <param name="defaultTimeout">Optional default timeout for requests. Defaults to 10 seconds.</param>
    public ApiRunner(HttpClient client, TimeSpan? defaultTimeout = null)
        : this(client, new ExecutionPolicy(), defaultTimeout)
    {
    }

    /// <summary>
    /// Creates a new ApiRunner with a custom execution policy.
    /// </summary>
    /// <param name="client">The HTTP client to use for requests.</param>
    /// <param name="policy">The execution policy to apply. If null, default policy is used.</param>
    /// <param name="defaultTimeout">Optional default timeout for requests. Defaults to 10 seconds.</param>
    public ApiRunner(HttpClient client, ExecutionPolicy? policy, TimeSpan? defaultTimeout = null)
    {
        ArgumentNullException.ThrowIfNull(client);
        _client = client;
        _defaultTimeout = defaultTimeout ?? TimeSpan.FromSeconds(10);
        _policy = policy ?? new ExecutionPolicy();
    }

    /// <summary>
    /// Runs all assertions and returns a consolidated report.
    /// Cancels remaining assertions when <paramref name="cancellationToken"/> is signalled.
    /// </summary>
    public async Task<RunReport> RunAsync(
        IReadOnlyList<ApiAssertion> assertions,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(assertions);
        
        // Reject empty assertion collections
        if (assertions.Count == 0)
        {
            return new RunReport(
                Success: false,
                Results: Array.Empty<AssertionResult>(),
                StartedAt: DateTimeOffset.UtcNow,
                CompletedAt: DateTimeOffset.UtcNow);
        }
        
        var start = DateTimeOffset.UtcNow;
        var results = new List<AssertionResult>();

        foreach (var assertion in assertions)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                results.Add(new AssertionResult(assertion.Name, AssertionStatus.Cancelled,
                    Failure: "Cancelled before execution."));
                continue;
            }

            // Check execution policy for method authorization
            if (!_policy.AuthorizedMethods.Contains(assertion.Method))
            {
                results.Add(new AssertionResult(assertion.Name, AssertionStatus.Unsafe,
                    Failure: $"Method '{assertion.Method}' is not authorized by execution policy."));
                continue;
            }

            // Validate destination host if policy requires
            if (_policy.ValidateHost && _policy.AllowedHosts != null)
            {
                var baseUri = _client.BaseAddress ?? new Uri("http://localhost/");
                var requestUri = new Uri(baseUri, assertion.RelativePath);
                if (!_policy.AllowedHosts.Contains(requestUri.Host, StringComparer.OrdinalIgnoreCase))
                {
                    results.Add(new AssertionResult(assertion.Name, AssertionStatus.Unsafe,
                        Failure: $"Destination host '{requestUri.Host}' is not authorized by execution policy."));
                    continue;
                }
            }

            var result = await RunOneAsync(assertion, cancellationToken).ConfigureAwait(false);
            results.Add(result);
        }

        return new RunReport(
            Success: results.All(r => r.Status == AssertionStatus.Passed),
            Results: results,
            StartedAt: start,
            CompletedAt: DateTimeOffset.UtcNow);
    }

    private async Task<AssertionResult> RunOneAsync(ApiAssertion assertion, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(_defaultTimeout);

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            using var request = new HttpRequestMessage(new HttpMethod(assertion.Method), assertion.RelativePath);
            using var response = await _client.SendAsync(request, cts.Token).ConfigureAwait(false);
            stopwatch.Stop();

            var actualStatus = (int)response.StatusCode;

            if (actualStatus != assertion.ExpectedStatus)
            {
                return new AssertionResult(assertion.Name, AssertionStatus.Failed,
                    ActualStatus: actualStatus,
                    Failure: $"Expected HTTP {assertion.ExpectedStatus}, got {actualStatus}.",
                    Duration: stopwatch.Elapsed);
            }

            // Validate required JSON fields
            if (assertion.RequiredFields?.Count > 0 || assertion.ForbiddenPaths?.Count > 0)
            {
                var body = await response.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
                var fieldCheck = CheckJsonFields(body, assertion.RequiredFields, assertion.ForbiddenPaths);
                if (fieldCheck != null)
                {
                    return new AssertionResult(assertion.Name, AssertionStatus.Failed,
                        ActualStatus: actualStatus,
                        Failure: fieldCheck,
                        Duration: stopwatch.Elapsed);
                }
            }

            return new AssertionResult(assertion.Name, AssertionStatus.Passed,
                ActualStatus: actualStatus,
                Duration: stopwatch.Elapsed);
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            stopwatch.Stop();
            return new AssertionResult(assertion.Name, AssertionStatus.Failed,
                Failure: "Request timed out.",
                Duration: stopwatch.Elapsed);
        }
        catch (OperationCanceledException)
        {
            stopwatch.Stop();
            return new AssertionResult(assertion.Name, AssertionStatus.Cancelled,
                Failure: "Cancelled by caller.",
                Duration: stopwatch.Elapsed);
        }
        catch (HttpRequestException ex)
        {
            stopwatch.Stop();
            return new AssertionResult(assertion.Name, AssertionStatus.Failed,
                Failure: RedactMessage($"HTTP error: {ex.Message}"),
                Duration: stopwatch.Elapsed);
        }
    }

    /// <summary>
    /// Checks required field presence and forbidden path absence in a JSON response body.
    /// Returns a failure description or null if all checks pass.
    /// Never stores or propagates the raw body content.
    /// </summary>
    private static string? CheckJsonFields(
        string body,
        IReadOnlyList<string>? requiredFields,
        IReadOnlyList<string>? forbiddenPaths)
    {
        JsonDocument? doc = null;
        try
        {
            doc = JsonDocument.Parse(body);
        }
        catch (JsonException)
        {
            // Fail closed on malformed JSON
            return "Response body is not valid JSON; assertions cannot be verified.";
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                // Fail closed on unsupported root type (array, scalar, null)
                return $"Unsupported JSON root type '{root.ValueKind}'; object root required.";
            }

            if (requiredFields != null)
            {
                foreach (var field in requiredFields)
                {
                    if (!root.TryGetProperty(field, out _))
                        return $"Required field '{field}' not found in response.";
                }
            }

            if (forbiddenPaths != null)
            {
                foreach (var path in forbiddenPaths)
                {
                    // Reject unsupported paths - only top-level keys are supported
                    if (!path.StartsWith("$", StringComparison.Ordinal))
                    {
                        return $"Unsupported forbidden path '{path}'; must start with '$'.";
                    }
                    // Simple top-level key check for fields like "password", "secret", "token"
                    var key = path.TrimStart(new char[] { '$', '.', '/' });
                    if (key.Contains('.') || key.Contains('['))
                    {
                        return $"Unsupported forbidden path '{path}'; nested paths not supported.";
                    }
                    if (root.TryGetProperty(key, out _))
                        return $"Response contains forbidden field '{key}'.";
                }
            }
        }

        return null;
    }

    private static string RedactMessage(string msg)
    {
        if (string.IsNullOrEmpty(msg)) return "[error]";
        // Use safe structured redaction - only redact known credential patterns
        var redacted = System.Text.RegularExpressions.Regex.Replace(
            msg,
            @"(?i)(password|token|secret|key)\s*=\s*\S+",
            m => m.Groups[1].Value + "=[redacted]",
            System.Text.RegularExpressions.RegexOptions.None,
            TimeSpan.FromMilliseconds(100));
        // If redaction produced no change, return safe placeholder to avoid leaking raw content
        return redacted == msg ? "[error]" : redacted;
    }
}
