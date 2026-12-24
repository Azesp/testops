using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Azesp.TestOps.Tests")]

namespace Azesp.TestOps;

/// <summary>Method tokens are case sensitive. The configured base URI fixes scheme, host and port.</summary>
public sealed class ExecutionPolicy
{
    private readonly HashSet<string> _methods;
    private readonly HashSet<string>? _hosts;

    public ExecutionPolicy(IReadOnlySet<string>? authorizedMethods = null,
        IReadOnlySet<string>? allowedHosts = null, bool validateHost = false)
    {
        _methods = authorizedMethods is null ? ["GET"] : new(authorizedMethods, StringComparer.Ordinal);
        _hosts = allowedHosts is null ? null : new(allowedHosts, StringComparer.OrdinalIgnoreCase);
        if (validateHost && _hosts is null)
            throw new ArgumentException("Explicit hosts required.");
    }

    internal bool Permits(string method, Uri origin) =>
        _methods.Contains(method) && (_hosts?.Contains(origin.IdnHost) ?? origin.IsLoopback);
}

public sealed class ApiRunner : IDisposable
{
    private readonly HttpClient _client;
    private readonly ExecutionPolicy _policy;
    private readonly TimeSpan _timeout;

    public ApiRunner(Uri origin, ExecutionPolicy? policy = null, TimeSpan? defaultTimeout = null)
        : this(new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = false
        })
        {
            BaseAddress = origin,
            Timeout = Timeout.InfiniteTimeSpan,
            MaxResponseContentBufferSize = 1048576
        }, policy, defaultTimeout)
    {
    }

    // Only the test assembly may inject a synthetic transport.
    internal ApiRunner(HttpClient client, ExecutionPolicy? policy = null, TimeSpan? defaultTimeout = null)
    {
        _client = client;
        _policy = policy ?? new ExecutionPolicy();
        _timeout = defaultTimeout ?? TimeSpan.FromSeconds(10);
        if (_timeout <= TimeSpan.Zero || _timeout > TimeSpan.FromMinutes(5))
            throw new ArgumentOutOfRangeException(nameof(defaultTimeout));
    }

    public void Dispose() => _client.Dispose();

    public async Task<RunReport> RunAsync(IReadOnlyList<ApiAssertion> assertions,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(assertions);
        var started = DateTimeOffset.UtcNow;
        var results = new List<AssertionResult>();
        foreach (var assertion in assertions)
        {
            string label = $"case-{results.Count + 1}";
            var timer = Stopwatch.StartNew();
            var result = await ExecuteAsync(assertion, label, cancellationToken).ConfigureAwait(false);
            results.Add(result with { Duration = timer.Elapsed });
            if (result.Status == AssertionStatus.Cancelled)
                break;
        }
        return new(results.Count > 0 && results.All(r => r.Status == AssertionStatus.Passed),
            results, started, DateTimeOffset.UtcNow);
    }

    private static bool ValidPath(string? path) => path is { Length: > 0 and <= 512 }
        && Regex.IsMatch(path, @"\A(?:\$\.)?[a-zA-Z_][a-zA-Z0-9_]*(?:\.[a-zA-Z_][a-zA-Z0-9_]*)*\z",
            RegexOptions.NonBacktracking);

    private async Task<AssertionResult> ExecuteAsync(ApiAssertion? item, string label, CancellationToken token)
    {
        AssertionResult Denied() => new(label, AssertionStatus.Unsafe, Failure: "Request not authorized.");
        AssertionResult Fail(string message, int? status = null) => new(label, AssertionStatus.Failed, status, message);
        if (token.IsCancellationRequested)
            return new(label, AssertionStatus.Cancelled);
        if (item is null || string.IsNullOrWhiteSpace(item.Name) || item.ExpectedStatus is < 100 or > 599)
            return Fail("Invalid assertion.");
        var origin = _client.BaseAddress;
        string path = item.RelativePath;
        if (origin is null || origin.Scheme is not ("http" or "https") || origin.UserInfo.Length != 0
            || origin.Fragment.Length != 0 || origin.Query.Length != 0
            || string.IsNullOrWhiteSpace(item.Method) || !Regex.IsMatch(item.Method, @"\A[A-Za-z0-9!#$%&'*+.^_`|~-]+\z")
            || !_policy.Permits(item.Method, origin) || string.IsNullOrWhiteSpace(path)
            || path.StartsWith("//", StringComparison.Ordinal) || path.Contains('\\') || path.Contains('#')
            || path.Any(char.IsWhiteSpace) || path.Any(char.IsControl)
            || !Uri.IsWellFormedUriString(path, UriKind.Relative)
            || !Uri.TryCreate(origin, path, out var target) || target.UserInfo.Length != 0
            || target.Scheme != origin.Scheme || target.IdnHost != origin.IdnHost || target.Port != origin.Port)
            return Denied();

        var required = item.RequiredFields?.ToArray() ?? [];
        var forbidden = item.ForbiddenPaths?.ToArray() ?? [];
        var expected = item.ExpectedValues?.ToArray() ?? [];
        try
        {
            for (int i = 0; i < expected.Length; i++)
            {
                var pair = expected[i];
                if (pair.Value.ValueKind == JsonValueKind.Undefined)
                    return Fail("Invalid JSON path or expected value.");
                expected[i] = new(pair.Key, pair.Value.Clone());
            }
        }
        catch (ObjectDisposedException)
        {
            return Fail("Invalid JSON path or expected value.");
        }
        if (!required.Concat(forbidden).Concat(expected.Select(p => p.Key)).All(ValidPath))
            return Fail("Invalid JSON path or expected value.");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(_timeout);
        try
        {
            using var request = new HttpRequestMessage(new HttpMethod(item.Method), target);
            using var response = await _client.SendAsync(request, timeout.Token).ConfigureAwait(false);
            int status = (int)response.StatusCode;
            if (status is 301 or 302 or 303 or 307 or 308)
                return Denied();
            if (status != item.ExpectedStatus)
                return Fail("Unexpected HTTP status.", status);
            if (required.Length + forbidden.Length + expected.Length != 0)
            {
                var body = await response.Content.ReadAsByteArrayAsync(timeout.Token).ConfigureAwait(false);
                using var json = JsonDocument.Parse(body, new JsonDocumentOptions { AllowDuplicateProperties = false });
                var root = json.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                    return Fail("Unsupported JSON root type.", status);
                foreach (var field in required)
                    if (!Find(root, field, out _))
                        return Fail("Missing required field.", status);
                foreach (var field in forbidden)
                    if (Find(root, field, out _))
                        return Fail("Found forbidden field.", status);
                foreach (var pair in expected)
                    if (!Find(root, pair.Key, out var actual) || !JsonElement.DeepEquals(actual, pair.Value))
                        return Fail("JSON value mismatch.", status);
            }
            timeout.Token.ThrowIfCancellationRequested();
            return new(label, AssertionStatus.Passed, status);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            return new(label, AssertionStatus.Cancelled);
        }
        catch (OperationCanceledException)
        {
            return Fail("Request timed out.");
        }
        catch (JsonException)
        {
            return Fail("Response body is not valid JSON; assertions cannot be verified.");
        }
        catch (Exception error) when (error is HttpRequestException or IOException or InvalidOperationException)
        {
            return Fail("HTTP execution failed.");
        }
    }

    private static bool Find(JsonElement root, string path, out JsonElement value)
    {
        value = root;
        foreach (var segment in (path.StartsWith("$.", StringComparison.Ordinal) ? path[2..] : path).Split('.'))
        {
            if (value.ValueKind != JsonValueKind.Object)
                throw new JsonException();
            if (!value.TryGetProperty(segment, out value))
                return false;
        }
        return true;
    }
}
