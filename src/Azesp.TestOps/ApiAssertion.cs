using System.Collections.Generic;
namespace Azesp.TestOps;

/// <summary>
/// Describes a single API assertion: the endpoint to call and the expected outcome.
/// </summary>
/// <param name="Name">Unique display name for the assertion.</param>
/// <param name="Method">HTTP method (GET, POST, etc.).</param>
/// <param name="RelativePath">Path relative to the base URL.</param>
/// <param name="ExpectedStatus">Expected HTTP status code.</param>
/// <param name="RequiredFields">JSON field names that must be present in a successful response body.</param>
/// <param name="ForbiddenPaths">Object paths (e.g. "$.password") that must not appear in the response.</param>
public sealed record ApiAssertion(
    string Name,
    string Method,
    string RelativePath,
    int ExpectedStatus,
    IReadOnlyList<string>? RequiredFields = null,
    IReadOnlyList<string>? ForbiddenPaths = null,
    IReadOnlyDictionary<string, System.Text.Json.JsonElement>? ExpectedValues = null);
