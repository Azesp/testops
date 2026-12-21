---
name: dotnet-build-test
description: .NET build and test with native Microsoft.Testing.Platform (MTP)
inclusion: manual
---

# .NET Build and Test with MTP

Use native .NET 10 Microsoft.Testing.Platform (MTP) for all test execution. Do not use MSTest, VSTest, or legacy collectors.

## Prerequisites

- .NET 10 SDK
- xUnit v3 with `Microsoft.Testing.Extensions.TrxReport` package
- `coverlet.MTP` for coverage

## Test Project Configuration

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <OutputType>Exe</OutputType>
    <IsTestProject>true</IsTestProject>
    <IsPackable>false</IsPackable>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="xunit.v3" Version="4.0.4" />
    <PackageReference Include="Microsoft.Testing.Extensions.TrxReport" Version="2.5.3" />
    <PackageReference Include="coverlet.MTP" Version="8.0.0" />
  </ItemGroup>
</Project>
```

## Build

```bash
dotnet build Azesp.Project.sln -c Release
```

## Run Tests

```bash
dotnet test tests/Project.Tests/Project.Tests.csproj -c Release --report-trx --results-directory ./TestResults
```

## Run Tests with Coverage

```bash
dotnet test tests/Project.Tests/Project.Tests.csproj -c Release --report-trx --coverlet --coverlet-output-format cobertura --results-directory ./TestResults
```

## Test Discovery and Execution

Tests are automatically discovered via MTP. The `IsTestProject=true` and `OutputType=Exe` properties enable native test discovery.

### Test Method Signatures

```csharp
[Fact]
public async Task MyTest()
{
    // Arrange
    // Act
    // Assert
}

[Fact]
public void SynchronousTest()
{
    // Synchronous test
}
```

### xUnit v3 Assertions

```csharp
Assert.Equal(expected, actual);
Assert.True(condition);
Assert.False(condition);
Assert.NotNull(value);
Assert.Contains(item, collection);
Assert.Throws<ExceptionType>(func);
```

## Troubleshooting

### No tests discovered

- Verify `IsTestProject=true` and `OutputType=Exe` in .csproj
- Ensure test methods use `[Fact]` or `[Theory]`
- Check that methods are `public`, `async Task` or `void`, and not static

### Coverage not generated

- Ensure `coverlet.MTP` package is installed
- Run `dotnet test` with `--coverlet --coverlet-output-format cobertura`
- Verify test project is built (remove `--no-build` if needed)

### TRX report missing

- Use `--report-trx` flag
- Check `TestResults` directory for `*.trx` files
- Verify test execution completed (not cancelled)
