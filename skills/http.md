---
name: http
description: HTTP client patterns and testing with DelegatingHandler
inclusion: manual
---

# HTTP Testing with DelegatingHandler

Use `DelegatingHandler` for in-memory HTTP testing without external network calls.

## Loopback Handler Pattern

```csharp
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

public sealed class LoopbackHandler : DelegatingHandler
{
    private readonly Dictionary<string, Func<HttpRequestMessage, HttpResponseMessage>> _routes;

    public LoopbackHandler()
    {
        _routes = new Dictionary<string, Func<HttpRequestMessage, HttpResponseMessage>>();
        SetupRoutes();
    }

    private void SetupRoutes()
    {
        _routes["GET:/api/users"] = req =>
        {
            var content = new StringContent("{\"id\": 1, \"name\": \"Alice\"}");
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        };

        _routes["POST:/api/data"] = req =>
        {
            var content = new StringContent("{\"id\": 100, \"created\": true}");
            content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            return new HttpResponseMessage(HttpStatusCode.Created) { Content = content };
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

        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}
```

## HttpClient Configuration

```csharp
var handler = new LoopbackHandler();
var client = new HttpClient(handler)
{
    BaseAddress = new Uri("http://localhost/")
};
```

## Request Headers

```csharp
using var request = new HttpRequestMessage(HttpMethod.Post, "api/data");
request.Content = new StringContent("{\"value\":\"test\"}", Encoding.UTF8, "application/json");
```

## Response Content

```csharp
var response = await client.SendAsync(request);
var body = await response.Content.ReadAsStringAsync();
var obj = JsonSerializer.Deserialize<MyType>(body);
```

## Timeout and Cancellation

```csharp
using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
using var response = await client.SendAsync(request, cts.Token);
```

## Custom Handler Example

```csharp
// Delay response for timeout testing
public sealed class DelayHandler : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);
        return new HttpResponseMessage(HttpStatusCode.OK);
    }
}

// Return error for exception testing
public sealed class ErrorHandler : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        throw new HttpRequestException("Connection refused");
    }
}
```

## Testing Patterns

- Inject handler via HttpClient constructor
- Use `http://localhost/` base address (never called over network)
- Set expected status codes in assertions
- Validate headers, status codes, and body content
- Test success, error, timeout, and edge cases
