using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace Azesp.TestOps.Tests;

/// <summary>
/// DelegatingHandler that simulates HTTP responses without network calls.
/// Used for loopback API testing with no external dependencies.
/// </summary>
internal sealed class LoopbackHandler : DelegatingHandler
{
    private readonly Dictionary<string, Func<HttpRequestMessage, HttpResponseMessage>> _routes;

    public LoopbackHandler()
    {
        _routes = new Dictionary<string, Func<HttpRequestMessage, HttpResponseMessage>>();
        SetupRoutes();
    }

    private void SetupRoutes()
    {
        // GET /api/users - returns single user object
        _routes["GET:/api/users"] = req =>
        {
            var content = new StringContent("""
            { "id": 1, "name": "Alice" }
            """);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = content };
        };

        // GET /api/users/1 - returns single user
        _routes["GET:/api/users/1"] = req =>
        {
            var content = new StringContent("""
            { "id": 1, "name": "Alice", "email": "alice@example.com" }
            """);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = content };
        };

        // GET /api/forbidden - contains sensitive field
        _routes["GET:/api/forbidden"] = req =>
        {
            var content = new StringContent("""
            { "id": 1, "name": "User", "password": "secret123", "token": "abc" }
            """);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = content };
        };

        // POST /api/data - returns 201 Created
        _routes["POST:/api/data"] = req =>
        {
            var content = new StringContent("""
            { "id": 100, "created": true }
            """);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            return new HttpResponseMessage(System.Net.HttpStatusCode.Created) { Content = content };
        };

        // GET /api/notfound - returns 404
        _routes["GET:/api/notfound"] = req =>
            new HttpResponseMessage(System.Net.HttpStatusCode.NotFound);

        // GET /api/error - returns 500
        _routes["GET:/api/error"] = req =>
            new HttpResponseMessage(System.Net.HttpStatusCode.InternalServerError);

        // GET /api/cancel - simulates slow response for timeout test
        _routes["GET:/api/cancel"] = req =>
        {
            // Return a response that would complete if read, but we'll just succeed
            var content = new StringContent("{}");
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = content };
        };
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var key = $"{request.Method}:{request.RequestUri!.PathAndQuery}";
        if (_routes.TryGetValue(key, out var handler))
        {
            return Task.FromResult(handler(request));
        }

        return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.NotFound));
    }
}

/// <summary>
/// DelegatingHandler that returns malformed JSON for testing.
/// </summary>
internal sealed class LoopbackHandlerWithMalformedJson : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var content = new StringContent("{ invalid json }");
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = content });
    }
}

/// <summary>
/// DelegatingHandler that simulates delayed responses for timeout testing.
/// Respects CancellationToken to allow deterministic cancellation testing.
/// </summary>
internal sealed class LoopbackHandlerWithDelay : DelegatingHandler
{
    private readonly TimeSpan _delay;

    public LoopbackHandlerWithDelay(TimeSpan? delay = null)
    {
        _delay = delay ?? TimeSpan.FromSeconds(5);
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        await Task.Delay(_delay, cancellationToken).ConfigureAwait(false);
        var content = new StringContent("""{ "id": 1, "name": "Delayed Response" }""");
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = content };
    }
}

/// <summary>
/// DelegatingHandler that supports all standard HTTP methods for testing.
/// </summary>
internal sealed class LoopbackHandlerWithAllMethods : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var method = request.Method.ToString();
        var json = "{ \"id\": 1, \"method\": \"" + method + "\" }";
        var content = new StringContent(json);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = content });
    }
}

/// <summary>
/// DelegatingHandler that returns a custom method response for testing.
/// </summary>
internal sealed class LoopbackHandlerWithCustomMethod : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        if (request.Method.Method == "CUSTOM")
        {
            var content = new StringContent("""{ "id": 1, "method": "CUSTOM" }""");
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = content });
        }
        return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.NotFound));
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
        var content = new StringContent("""{ "id": 1, "secret": null }""");
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = content });
    }
}

/// <summary>
/// DelegatingHandler that returns a JSON array root for testing unsupported root types.
/// </summary>
internal sealed class LoopbackHandlerWithArray : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var content = new StringContent("""[{ "id": 1, "name": "Item" }]""");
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
