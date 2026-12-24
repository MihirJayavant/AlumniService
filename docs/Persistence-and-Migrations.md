# Persistence and migrations

[Home](Home.md) · [Domain and data model](Domain-and-Data-Model.md) · [Local development](Local-Development.md)

AlumniService uses Entity Framework Core with the Npgsql PostgreSQL provider. One application context stores the domain records and ASP.NET Core Identity tables. Feature libraries own their EF configurations; the API project owns migrations.

## Context and dependency boundaries

```mermaid
flowchart TD
    SH[Member feature handlers] --> SI[IMemberDbContext]
    FH[Faculty feature handlers] --> FI[IStaffDbContext]
    SI --> AC[ApplicationContext]
    FI --> AC
    ID[ASP.NET Core Identity stores] --> AC
    AC --> PG[(PostgreSQL)]
    SC[Feature entity configurations] --> AC
    MG[Alumni.Api migrations] --> PG
```

[ApplicationContext](../Source/Libraries/Infrastructure/ApplicationContext.cs) derives from `IdentityDbContext<AuthUser, AuthRole, string>` and implements `IApplicationContext`, which combines [IMemberDbContext](../Source/Libraries/Alumni.Network/IMemberDbContext.cs) and [IStaffDbContext](../Source/Libraries/Alumni.Staff/IStaffDbContext.cs). These interfaces expose feature `DbSet` properties and `SaveChangesAsync`; they are direct EF abstractions rather than repository interfaces.

[Infrastructure registration](../Source/Libraries/Infrastructure/ConfigureServices.cs) registers the context as scoped, then resolves both domain interfaces from that same scoped context. It selects PostgreSQL and `MigrationsAssembly("Alumni.Api")`. Each write handler calls `SaveChangesAsync` at its own save boundary. The context applies Identity's base configuration first, then auth and domain configurations. It does not override save methods for audit stamping or apply a global soft-delete filter.

## Schemas and mappings

| Database object | Mapping |
|---|---|
| `Network.members` | Generated integer primary key; unique member GUID and email; two owned addresses in the same table |
| `Network.companies` | Generated integer primary key; unique company GUID; required member foreign key |
| `Network.exams` | Generated integer primary key; unique exam GUID; exam-name index; required member foreign key |
| `Network.further_studies` | Base/derived further-study records share one table with a discriminator; unique public GUID; derived member foreign key (nullable table column for base rows) |
| `Staff.staff_members` | Generated integer primary key; unique faculty GUID and email |
| `Auth.AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserTokens`, `AspNetRoleClaims` | Identity account and role storage; unique normalized email and explicit PendingActivation/Active/Disabled status |
| `Auth.Invitations`, `Sessions` | Hashed invitation secrets targeting pre-created accounts, invitation lifecycle and device sessions with concurrency tokens |
| `Auth.Applications`, `Authorizations`, `Scopes`, `Tokens` | OpenIddict protocol storage; token runtime integration is deferred |

Member and faculty profiles store a nullable, unique `AuthUserId` scalar. No EF relationship or database foreign key crosses between the domain and auth schemas. Null accommodates existing records and the legacy profile creation endpoints; invitation provisioning creates both the account and profile and supplies the identifier immediately. Auth accounts and invitations contain no member/faculty IDs.

Invited accounts start in `PendingActivation` with a null Identity `PasswordHash`. A check constraint prevents setting `Active` without a nonempty password hash. [Invitation acceptance](Invitations.md) sets the password and activates the account atomically; disabled accounts remain a separate state. Runtime login enforcement is still deferred.

Year fields and exam scores use PostgreSQL `SMALLINT`; salaries and faculty mobile numbers use `bigint`. Member mobile numbers and postal codes remain text. Birth dates use `date`, and audit timestamps use `timestamp with time zone`. Current member/faculty configuration requires `UpdatedAt` in the database even though the CLR property is nullable.

The [committed snapshot](../Source/Apps/Alumni.Api/Migrations/ApplicationContextModelSnapshot.cs) records cascade deletion for member-related entities. `CurrentAddress` and `CorrespondenceAddress` are required owned navigations, stored as prefixed columns on `Network.members`.

The [initial migration](../Source/Apps/Alumni.Api/Migrations/20261003093524_InitialCreate.cs) created a required `Discriminator` column and a nullable member foreign key for further studies. The current [entity configuration](../Source/Libraries/Alumni.Network/FurtherStudies/FurtherStudyConfiguration.cs) maps the independent `FurtherStudyEntity` record with a required member relationship. A database built from the committed migrations still requires a discriminator value, so inserts can fail. Before changing the schema, check for rows with a null `MemberId` and decide how to handle them.

## Connection configuration

[SettingService](../Source/Apps/Alumni.Api/Services/SettingService.cs) first reads `ConnectionStrings:alumni-db`; Aspire supplies this complete connection string. Direct execution can supply it through `ConnectionStrings__alumni-db`.

For EF commands launched from a separate terminal, Aspire does not inject the connection string into that process. Set it explicitly in that terminal, using the local database values:

```sh
export ConnectionStrings__alumni-db='Host=localhost;Port=5432;Database=alumni-db;Username=<local-user>;Password=<local-password>'
```

If that value is blank, the service formats `Database:Connection`, substituting its `{0}` placeholder with `Database:Password` when its configured `Environment` is `Development`, or `DATABASE_PASSWORD` otherwise. That `Environment` configuration key defaults to `Development`. The legacy authentication settings are no longer required.

Keep database credentials and JWT secrets in local secret storage or environment configuration. Use local placeholder values when sharing command output; do not publish the dashboard's credential-bearing connection string.

## Create a migration

Run from the repository root. Configure the API's database settings first; the EF startup project builds the API's service configuration.

Restore the repository tool and generate the migration:

```sh
dotnet tool restore
dotnet ef migrations add AddMemberField --project Source/Apps/Alumni.Api --startup-project Source/Apps/Alumni.Api -- --environment Development
```

Replace `AddMemberField` with a descriptive migration name. The equivalent [Cake target](../build.cs) uses those same project paths and environment arguments:

```sh
dotnet build.cs -- --target=Add-Migration --MigrationName=AddMemberField
```

Migration generation writes source files and updates the model snapshot; it does not apply changes to a database. Keep one owner for generation and serialize builds and EF commands in a shared checkout.

Before accepting the generated migration:

1. Check `Up` and `Down`, table/schema names, nullability, indexes and foreign keys.
2. Compare the snapshot with the intended model change, especially generated record properties and further-study inheritance.
3. Review destructive operations and the treatment of existing rows when adding required columns.
4. Build and run the relevant checks described in [Testing and CI](Testing-and-CI.md).

## Apply migrations manually

The `AlignExistingAuthAndStaffModel` migration captures previously un-migrated auth and Staff model changes. It moves Identity tables into `Auth`, adds the auth tables and constraints, and renames the staff table to `Staff.staff_members`. Existing accounts must satisfy the unique normalized-email constraint before applying this migration.

The following `RenameStudentToNetworkMembers` migration moves the four former student-domain tables into `Network`, renames `students` to `members`, and renames public and relational identifiers to `MemberId`. Both forward and rollback operations retain the profile tables and their rows. It changes the seeded role's name to `Member` while retaining its historical `Student` primary key so role assignments and invitations remain valid. Client routes, GraphQL names, protobuf contracts, and authorization policy names now use Member terminology; clients must regenerate protobuf code and update requests.

Both migrations must be applied to an older local database before using the renamed API. They are not applied by generating or reviewing them.

AppHost and API startup do not automatically apply migrations. Once PostgreSQL is running and the API points to the intended local database, apply them explicitly:

```sh
dotnet ef database update --project Source/Apps/Alumni.Api --startup-project Source/Apps/Alumni.Api -- --environment Development
```

For the Aspire database, PostgreSQL binds host port `5432`. Its persistent volume retains data between starts; changing credentials does not recreate or migrate that database. Apply the schema before using endpoints that need tables. `/healthz` includes a PostgreSQL check; inspect configuration and database availability when diagnosing unhealthy results.

## Source guide

- [Member configuration](../Source/Libraries/Alumni.Network/MemberConfiguration.cs)
- [Company configuration](../Source/Libraries/Alumni.Network/Companies/CompanyConfiguration.cs), [exam configuration](../Source/Libraries/Alumni.Network/Exams/ExamConfiguration.cs), [further-study configuration](../Source/Libraries/Alumni.Network/FurtherStudies/FurtherStudyConfiguration.cs)
- [Faculty configuration](../Source/Libraries/Alumni.Staff/StaffMemberConfiguration.cs)
- [Auth model](../Source/Libraries/Alumni.Auth/AuthModelConfiguration.cs) and [database health check](../Source/Libraries/Infrastructure/HealthCheck.cs)

---

Next: [Local development](Local-Development.md) · [Home](Home.md)
