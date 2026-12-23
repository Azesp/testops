# Native TestOps validation

Follow the Governance dotnet-build-test skill. Run from the repository root with .NET 10 and Microsoft.Testing.Platform.

    dotnet build Azesp.TestOps.sln -c Release
    dotnet test --project tests/Azesp.TestOps.Tests/Azesp.TestOps.Tests.csproj -c Release --report-trx --coverlet --coverlet-output-format cobertura --results-directory ./TestResults

Inspect PolicyTests.ExactProduct and the generated TRX records. Verify that the production Azesp.TestOps assembly appears in Cobertura. Never commit execution evidence.
