# Architecture

[Home](Home.md) · [Technology stack](Technology-Stack.md) · [Request lifecycle](Patterns-and-Request-Lifecycle.md)

AlumniService is a modular ASP.NET Core API organized into domain features. HTTP, GraphQL and gRPC adapters invoke the same Member and Faculty handlers; a shared EF Core context persists their data to PostgreSQL.

## Project boundaries

| Project | Responsibility |
| --- | --- |
| `Alumni.Api` | Startup, transport adapters, OpenAPI, settings and EF migrations |
| `Alumni.Network` | Member, company, exam and further-study use cases, validators, mapping and EF configuration |
| `Alumni.Staff` | Staff/faculty use cases, first-admin bootstrap orchestration, validators, mapping and EF configuration |
| `Core` | Handler execution, results, validation helpers, pagination, email value and record-view attribute |
| `Alumni.Auth` | Identity account/role entities, invitations, sessions, auth EF mappings, reusable account creation and shared permission policies |
| `Infrastructure` | PostgreSQL DbContext, independent domain/auth model composition and database health checks |
| `Generators` | Roslyn generator that produces record properties during compilation |

### Compile-time dependencies

Arrows below mean “references.” Solid arrows are ordinary project references; dotted arrows are analyzer references used during compilation.

```mermaid
flowchart TD
    API[Alumni.Api] --> Infra[Infrastructure]
    Infra --> Auth[Alumni.Auth]
    Infra --> Member[Alumni.Network]
    Infra --> Faculty[Alumni.Staff]
    Infra --> Core[Core]
    Member --> Core
    Faculty --> Auth
    Auth --> Core
    Faculty --> Core
    Member -. analyzer .-> Gen[Generators]
    Faculty -. analyzer .-> Gen
```

Staff owns first-admin provisioning and calls reusable Auth account creation. Auth has no project reference to Staff or Network. Future member provisioning should follow the same direction, with Network calling Auth. Infrastructure implements the shared transaction; transport adapters remain in the API.

The API references Infrastructure directly and receives the domain projects through transitive project references. See the [API project](../Source/Apps/Alumni.Api/Alumni.Api.csproj), [Infrastructure project](../Source/Libraries/Infrastructure/Infrastructure.csproj) and [Member project](../Source/Libraries/Alumni.Network/Alumni.Network.csproj).

## Runtime topology

The root [apphost.cs](../apphost.cs) is a file-based Aspire host. It creates PostgreSQL with a persistent volume, adds pgAdmin, and launches the API after PostgreSQL is ready. It supplies the `alumni-db` connection string to the API. It does not apply EF migrations.

```mermaid
flowchart LR
    Host["apphost.cs / Aspire"] -. starts .-> API[Alumni.Api]
    Host -. creates .-> DB[(PostgreSQL)]
    Host -. creates .-> Admin[pgAdmin]
    Client[Clients] -->|HTTP / GraphQL / gRPC| API
    API -->|EF Core / Npgsql| DB
    Admin --> DB
```

## Composition and persistence

[Program.cs](../Source/Apps/Alumni.Api/Program.cs) is the composition root. It registers Infrastructure, OpenAPI, web API services, gRPC, GraphQL and logging, then maps the transport endpoints. GraphQL is active at `/graphql`.

[ApplicationContext](../Source/Libraries/Infrastructure/ApplicationContext.cs) extends `IdentityDbContext<AuthUser, AuthRole, string>` and implements both domain context interfaces. [Infrastructure registration](../Source/Libraries/Infrastructure/ConfigureServices.cs) exposes those interfaces as scoped adapters to the same underlying context within a scope. Identity base configuration is applied first, followed by feature-owned EF mappings. All auth tables use the `Auth` schema; migrations belong to the API assembly. Login, token issuance and authorization enforcement are deferred.

### Authorization foundation

[ICurrentActor](../Source/Libraries/Core/ICurrentActor.cs) exposes authentication state and the account ID without referencing any transport. The API registers a scoped [CurrentActor](../Source/Apps/Alumni.Api/Services/CurrentActor.cs), reading the `sub` claim from authenticated identities through `IHttpContextAccessor`. REST, GraphQL resolver scopes and gRPC calls share this request principal. Missing contexts or subjects yield a null account ID; use cases must reject operations requiring an account when it is unavailable.

[AuthPermissions](../Source/Libraries/Alumni.Auth/AuthPermissions.cs) names the shared ASP.NET Core policies. `Members.Read` admits all four known roles; `Members.ReadAll` admits all faculty roles; `Members.Write` admits faculty editors and admins; `Members.SelfService` admits members; `Faculty.Manage` and `Invitations.Manage` admit faculty admins. Every policy requires an authenticated caller. These are operation eligibility checks: member reads and self-service still require ownership checks, and self-service commands must restrict editable fields. Registering these policies does not protect endpoints or handlers. Authentication schemes, resource checks and transport enforcement will be added in subsequent steps.

The domain libraries depend on EF Core and expose `DbSet` properties through their context interfaces. These boundaries organize implementation and make handler dependencies explicit; they do not remove persistence technology from the domain libraries.

## Transport boundaries

Classes named `*Controller` implement `IEndpoint` and map minimal API routes. [Endpoint.cs](../Source/Apps/Alumni.Api/Controllers/Endpoint.cs) explicitly registers each class. GraphQL resolvers and gRPC service methods create the same domain handlers and call `Execute`.

Each GraphQL resolver receives its own service scope, so parallel query fields do not share a DbContext. Each handler retains its own save boundary; multiple mutation fields are not one transaction. See [API transports](API-Transports.md) for contracts and error handling.

## Where to make a change

- Add domain behavior beside the relevant Member or Faculty use case.
- Add transport exposure in the API adapter and its explicit registration.
- Update Infrastructure when context composition or persistence registration changes.
- Update source models, generated views and handwritten mappers together when contract properties change.

Continue with [request patterns](Patterns-and-Request-Lifecycle.md), [persistence](Persistence-and-Migrations.md) or [source generation](Source-Generation.md).
