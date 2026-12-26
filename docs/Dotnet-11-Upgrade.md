# AlumniService .NET 11 upgrade plan

Upgrade the API, five runtime libraries and six test projects to `net11.0`. Keep the Roslyn generator on `netstandard2.0`. Aim for a release that can use the existing PostgreSQL schema and serve existing clients. Use three reviewable commits on one branch so the SDK, runtime and persistence changes can be tested independently.

## 1. Establish the .NET 10 baseline

Run the checks below from the repository root, one at a time, in a clean checkout with Docker available. Record the selected SDK, EF tool version, test counts by suite and any existing failures. Save a development OpenAPI document and representative HTTP, GraphQL and gRPC responses using synthetic data.

```sh
dotnet --version
dotnet build.cs -- --target=Bootstrap
dotnet ef --version
dotnet build.cs -- --target=CI
dotnet build.cs -- --target=Integration-Test
```

The [SDK pin](../global.json) is `10.0.401`. The inspected workstation resolves `10.0.405` and also has `11.0.101` installed. Record the actual SDK on each runner. Both [CI jobs](../.github/workflows/ci.yml) use the SDK pin. See [Testing and CI](Testing-and-CI.md) for suite coverage.

## 2. Switch the SDK

In the first commit, change `global.json` to SDK `11.0.101` and retain the .NET 10 targets and package versions for this check. Keep the Microsoft.Testing.Platform runner and Cake.Sdk `6.3.0` initially. Use the stable December 2026 releases below as starting versions and check for newer servicing patches at implementation time. [Microsoft .NET 11 downloads](https://dotnet.microsoft.com/en-us/download/dotnet/11.0)

Repeat the baseline commands with the .NET 10 runtimes still installed for this intermediate build. Confirm Cake can restore the local tools, build the Debug generator for formatting and run all five unit suites and the separate integration suite. Compare test counts to catch skipped projects. If Cake fails, compare its invocation with a direct `dotnet test --project` run before changing the build script.

## 3. Retarget the application and tests

In the second commit, update [shared build settings](../Directory.Build.props) to `net11.0`. Keep the [generator override](../Source/Libraries/Generators/Generators.csproj) and verify both domain projects compile with their generated `[RecordView]` properties. Run generator tests before changing Roslyn packages.

Update `Microsoft.AspNetCore.OpenApi` and `Microsoft.Extensions.Logging.Console` to `11.0.1` in [central package versions](../Directory.Packages.props). Keep the EF 10 stack together for this pass. Inspect the resolved dependency graph with `dotnet package list --project AlumniService.slnx --include-transitive --no-restore` after restore. Check the separate Cake and Aspire file-based builds for package conflicts.

After the first clean build, raise `AnalysisLevel` to `11.0-recommended` and `AnalysisLevelSecurity` to `11.0-all`. Resolve new diagnostics while retaining warnings as errors and NuGet auditing. Repeat CI and integration checks. [Runtime and SDK changes](https://learn.microsoft.com/en-us/dotnet/core/compatibility/11)

### Verify the running API

Start `dotnet run --file apphost.cs` with local secrets and a disposable PostgreSQL database prepared using the [migration guide](Persistence-and-Migrations.md). Check that Aspire supplies `ConnectionStrings:alumni-db`, the API starts and `/healthz` reports healthy. Exercise the direct API configuration fallback separately.

- **HTTP and API documentation** — Compare `/openapi/v1.json` against the baseline for paths, required fields, types and response codes. Open `/swagger` and `/scalar` in Development. ASP.NET Core 11 moves to Microsoft.OpenApi 3.x. Check the existing Swashbuckle and Scalar versions for compatibility before changing either. Verify strict JSON numbers, pagination and validation errors. [OpenAPI compatibility](https://learn.microsoft.com/en-us/aspnet/core/breaking-changes/11/microsoft-openapi-3x?view=aspnetcore-11.0)
- **GraphQL** — Run the paginated members query from the README and a validation failure against `/graphql`. The current [startup code](../Source/Apps/Alumni.Api/Program.cs) registers and maps GraphQL.
- **gRPC** — Use an existing client over HTTPS and HTTP/2 for a successful request and an invalid date. Compare response fields and error status. Check any deployed proxy for connection-specific headers that Kestrel 11 rejects. [Kestrel protocol changes](https://learn.microsoft.com/en-us/aspnet/core/breaking-changes/11/kestrel-strict-protocol-compliance?view=aspnetcore-11.0)

## 4. Upgrade persistence as a unit

In the third commit, align `Microsoft.EntityFrameworkCore`, `Microsoft.EntityFrameworkCore.Relational`, `Microsoft.EntityFrameworkCore.Design`, `Microsoft.AspNetCore.Identity.EntityFrameworkCore` and the local `dotnet-ef` tool in `.config/dotnet-tools.json` at `11.0.1`. Move `Npgsql.EntityFrameworkCore.PostgreSQL` to `11.0.0` in the same commit. The provider requires EF Core 11. Keep the API's explicit Design reference. Verify OpenIddict `7.7.1` against the resolved EF assemblies and exercise the Auth mappings. [EF Core package](https://www.nuget.org/packages/Microsoft.EntityFrameworkCore/11.0.1) · [EF tool](https://www.nuget.org/packages/dotnet-ef/11.0.1) · [Npgsql dependencies](https://www.nuget.org/packages/Npgsql.EntityFrameworkCore.PostgreSQL/11.0.0) · [OpenIddict dependencies](https://www.nuget.org/packages/OpenIddict.EntityFrameworkCore/7.7.1)

After Bootstrap and a successful build, use a disposable development configuration to check migration discovery and compare the model with the existing snapshot.

```sh
dotnet ef migrations list --no-connect --project Source/Apps/Alumni.Api --startup-project Source/Apps/Alumni.Api -- --environment Development
dotnet ef migrations has-pending-model-changes --project Source/Apps/Alumni.Api --startup-project Source/Apps/Alumni.Api -- --environment Development
```

Expect all three existing migrations and no pending model changes. EF 11 now throws if it finds no migrations. If the model differs, inspect the generated SQL in a disposable checkout and resolve the difference before release. Handle any necessary schema change in a separate reviewed migration. [EF Core 11 breaking changes](https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-11.0/breaking-changes)

Replay the existing migrations on an empty disposable database. Also run the upgraded API against a database prepared by .NET 10 with representative records. Verify member and faculty reads, related company, exam and further-study data, and first-admin bootstrap on a fresh database. Repeat the integration suite for rollback and concurrent bootstrap coverage. The suite creates the current model directly, so migration replay is a separate check.

## 5. Release and rollback

Update `.vscode/launch.json`, README, repository guidance and the SDK, framework and test paths in the development, technology, generation and testing docs. Check the historical commands in `docs/Auth-Roadmap.md` for context before editing them.

Run both CI jobs from a clean checkout and repeat the API checks against the final build. Publish the API in Release mode using the deployment environment's existing publish settings. For a framework-dependent deployment, verify the host has the ASP.NET Core 11 runtime. For a self-contained deployment, verify the published runtime for the target platform.

Release when both jobs pass, test counts match, the migration checks pass and the client-facing results match the baseline. Keep the prior .NET 10 artifact and its runtime available. If startup, health, request handling or persistence regresses, redeploy that artifact and verify health and a database-backed read. Rehearse this rollback against the same disposable database before release.
