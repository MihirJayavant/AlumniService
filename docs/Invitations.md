# Invitations and account activation

[Home](Home.md) · [Architecture](Architecture.md) · [Persistence and migrations](Persistence-and-Migrations.md)

**Current status:** staff administrator bootstrap is implemented. The invitation provisioning and acceptance sections below describe the intended workflow; their services and endpoints are not present in the current source.

Member and faculty accounts will be provisioned by invitation. A profile and a pending auth account are created in one PostgreSQL transaction. The profile receives the account's `AuthUserId` scalar; no foreign key crosses between the domain and auth schemas. The account has no password and stays `PendingActivation` until the invitation is accepted. The first administrator uses the separate bootstrap API below.

## Planned provisioning

Member and staff provisioning belongs in `Alumni.Network` and `Alumni.Staff`, calling reusable account/invitation operations in `Alumni.Auth`. Auth must not reference either domain project. Member/faculty profile inputs use the existing domain validation. The service rejects an email already used by any account or either kind of profile. Invitations require the initiating account to be an active faculty administrator; the role is checked in the database. Faculty invitations accept only `FacultyReader`, `FacultyEditor` or `FacultyAdmin`.

Issuance returns an `InvitationIssued` result to the trusted internal caller, including its one-time token for out-of-band delivery. No invitation-creation endpoint, email sender, GraphQL mutation or gRPC method is exposed yet. Admin HTTP endpoints will follow authentication setup. The existing domain creation endpoints are unchanged and still bypass account provisioning until authorization enforcement is implemented.

Tokens contain 32 cryptographically random bytes encoded as base64url. Only their SHA-256 digest is persisted. Invitations expire after 48 hours. Do not put tokens or passwords into application logs; request/result `ToString()` implementations omit these secrets.

## Bootstrap the first administrator

Apply the existing migrations before using this workflow; see [Persistence and migrations](Persistence-and-Migrations.md). This refactor changes no persisted model and requires no new migration. Configure the API's PostgreSQL connection as for direct API startup.

Send an anonymous HTTPS `POST /staff/bootstrap` with a JSON body:

```json
{
  "email": "admin@example.com",
  "password": "<new-password>",
  "firstName": "Admin",
  "lastName": "Example",
  "extension": "+91",
  "mobileNo": 9876543210
}
```

`Alumni.Staff.BootstrapStaffAdminHandler` validates the credentials and staff profile, rejects an existing `FacultyAdmin` assignment or duplicate staff email, and prepares the staff profile. It calls `Alumni.Auth.CreateAuthUserHandler.Execute` to create the active account and assign the admin role, then links the returned account ID through `StaffMemberEntity.AuthUserId`.

`Infrastructure.StaffBootstrapTransaction` wraps the checks and all profile/account/role writes in one PostgreSQL transaction. It takes advisory transaction lock `71422024001`, so concurrent bootstrap requests cannot both create the first admin. Any existing admin assignment blocks bootstrap, including pending or disabled accounts. Identity's intermediate saves roll back if account creation, role assignment or profile persistence fails. The transaction owns a dedicated scoped unit of work and clears tracked state after completion; unrelated pending changes or an existing transaction are rejected. Future invitation and account-role/status writes must use the same lock.

Success returns HTTP 201 with `{"facultyId":"<staff-profile-id>","userId":"<account-id>","email":"admin@example.com"}`. Existing admin/profile/account conflicts return HTTP 409. Invalid input returns HTTP 400. The endpoint allows five attempts per minute per directly observed remote IP and returns 429 when exceeded.

Staff fields follow the existing staff validation: valid email up to 100 characters, required first/last names up to 100 characters, required extension up to 10 characters, and a positive mobile number. Passwords accept 8–256 characters and must also pass the configured Identity validators (including uppercase, lowercase, digit and non-alphanumeric requirements). Profile text is trimmed and email is normalized.

Email remains unconfirmed because this anonymous request does not establish email ownership. Bootstrap creates no invitation or access/refresh tokens. There is no command-line bootstrap or bootstrap-recovery bypass. The previous `/auth/bootstrap` route is removed; clients must submit the full staff request to `/staff/bootstrap`.

## Planned invitation acceptance

Send an HTTPS JSON POST to `/auth/invitations/accept`:

```json
{
  "token": "<issued-token>",
  "password": "<new-password>"
}
```

The invitation token is the credential for this anonymous endpoint. Passwords and tokens belong in the JSON body, not query parameters. The endpoint allows ten attempts per minute per directly observed remote IP, with no request queue; excess attempts return 429. Behind a reverse proxy, forwarded-header trust must be configured before relying on per-client IP partitioning.

Acceptance verifies expiry, revocation, prior acceptance, account state, email binding and the assigned role. Passwords use ASP.NET Core Identity validation and hashing: minimum 8 characters, with the default uppercase, lowercase, digit and non-alphanumeric requirements, and a maximum input length of 256 characters. A successful transaction sets `PasswordHash`, confirms the account email, changes status to `Active` and records `AcceptedAt`.

Success returns HTTP 200 with `{"userId":"<account-id>"}`. Unavailable links return the same generic HTTP 400 response whether missing, expired, revoked or already consumed. Invalid passwords return HTTP 400 with validation feedback. Activation does not issue access or refresh tokens; login and token issuance are the next step.

## Planned resend, revoke and consistency

Planned auth invitation operations include resend and revoke. Both require an active faculty administrator. Resending keeps the account/profile and invalidates outstanding links before issuing a fresh 48-hour invitation. Revoking invalidates the account's outstanding links and leaves the pending account and profile intact. Active accounts cannot be reactivated through invitation acceptance.

All invitation writes acquire the same transaction-level PostgreSQL advisory lock, serializing bootstrap, acceptance, resend and revocation. Identity concurrency stamps and invitation `xmin` concurrency provide additional checks. Password and account/profile changes roll back together on failure. These operations own their scoped unit of work; do not call them while unrelated changes are pending in the same DbContext. Failed operations clear tracked state before the scope can be reused. Future account-role/status administration must coordinate with the same lock.

Bootstrap unit tests cover validation, secret-safe formatting, endpoint binding and service registration. PostgreSQL integration tests cover linked creation, rollback, existing-admin/duplicate-profile rejection and concurrent first-admin bootstrap; they require a Docker-compatible container runtime. Planned invitation concurrency and activation behavior need separate coverage when implemented.
