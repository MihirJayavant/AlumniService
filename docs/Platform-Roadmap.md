# Alumni social platform roadmap

The first release (phases 1–6) should let someone register independently, verify a connection to an institution, follow people and participate in a feed. Add private chat and institution stores in separate releases. The questions below are product decisions to settle before each phase. The proposed defaults give us a starting point.

## Architecture and clean start

Keep the ASP.NET Core host, PostgreSQL, EF Core and existing handler pattern. Organize the application as a modular monolith. Each domain owns its writes and exposes operations to other domains through explicit contracts. Start with one deployment and one database. Use transactions for changes that must succeed together. For notifications and external payment calls, persist pending work with the business change and retry delivery safely.

The platform is pre-production. Replace the existing schema with a fresh EF Core baseline once the identity and institution model is agreed. Use an empty development database and seed fictional accounts and institutions. Skip legacy imports, backfills and compatibility adapters. Redesign the HTTP, GraphQL and gRPC contracts together. Check all three entry points because the current host maps each of them.

The existing [auth roadmap](Auth-Roadmap.md) assumes invitation-only membership and global faculty roles. Replace those assumptions with the decisions below. Reuse Identity, OpenIddict and the account provisioning code where applicable. The current member contract requires academic details and addresses, and the current staff bootstrap grants FacultyAdmin. Both need replacement.

## Phase 1 — Accounts, organizations and role design

**Decided** — Each account has exactly one role. Network members use personal email. Platform staff use the operating company's email domain. Institution staff use their own institution's email domain. These rules apply to admins and ordinary staff alike.

Keep the operating company distinct from institutions and from employers recorded in employment history. Model a single required role on each account. Require exactly one institution ID for institution roles and prohibit it for other roles. Enforce these combinations in the database and in account provisioning. A member's educational affiliations never grant staff access.

Proposed account lifecycle — A person who also works for an organization uses a separate work login. Changing employers requires a new staff account. Promotion or demotion replaces the role within the same organization and revokes existing sessions.

| Actor | Proposed authority |
| --- | --- |
| Platform admin | Manage platform staff, approve institutions, suspend or delete institutions and members |
| Platform staff | Handle reports and support cases. Grant destructive permissions explicitly if required |
| Institution admin | Manage their institution, staff, affiliation approvals and store permissions |
| Institution staff | Perform assigned tasks within their institution |
| Network member | Manage their own profile, affiliations and social activity |

Keep a registry of verified staff email domains and their owning organizations. Compare normalized domains exactly. Check email eligibility at registration, invitation, acceptance and login-email changes. Require both a verified mailbox and an authorized invitation for staff, with a controlled exception for first platform admin setup. Retire anonymous staff bootstrap.

**Decide before implementation**

1. How should we recognize personal email? Should we allow only approved personal providers or also accept personal custom domains? How do we handle a domain that later becomes a registered staff domain?
2. Can both platform roles delete members and institutions? Who can grant those powers or remove the last platform admin?
3. Who creates an institution and verifies its first admin? Can an institution register itself?
4. Which tasks can ordinary institution staff perform, and who grants those permissions?

**Release check** — A fresh database rejects overlapping roles and invalid institution scopes. Member registration rejects registered staff domains. Staff invitations reject personal addresses and addresses belonging to another organization.

## Phase 2 — Authentication and account recovery

The current application has Identity and OpenIddict storage, account creation and session entities. Implement sign-in, token issuance and validation in the API. Use shared HTTP authentication endpoints for clients of all three transports. Keep the account ID in the authenticated subject claim and use a separate session ID for revocation.

- Support independent member registration, email verification and staff invitations. Bind each invitation to the intended work email, role and organization. Recheck the domain and verify mailbox ownership at acceptance. Make acceptance single-use and transactional. Expire invitations and invalidate earlier links on resend or revocation.
- Provision the first platform admin once through an operator-controlled process. Define how that admin verifies their email and completes initial sign-in.
- Implement login throttling, lockout, password change and reset, login-email changes and recovery. Keep login credentials separate from public profile fields. Deliver activation and recovery links without logging secrets.
- Configure issuer, audience, signing keys, key rotation and expiry. Rotate refresh tokens and revoke the affected session on reuse. Check account and session status on protected requests so logout and disablement take effect immediately.

**Decide before implementation**

1. Which clients launch first? For browser and mobile clients, should we use authorization code with PKCE? Where will each client keep its session credentials?
2. Which sign-in methods should members use? Should staff require multifactor authentication, and how can they recover access?
3. How long should sessions last? Should users see active devices and sign out everywhere?
4. Who provisions the first platform admin? Who verifies an institution's domain before its first invitation?

**Release check** — Concurrent setup attempts create one initial admin. A verified member can sign in and recover access. Pending or disabled accounts, expired invitations, reused refresh tokens and revoked sessions fail. A failed invitation acceptance leaves no partial assignment.

## Phase 3 — Authorization and staff administration

Apply authentication and authorization middleware before exposing domain operations. Require authentication by default and explicitly allow public operations such as registration. Replace global faculty policies with permissions derived from the active account's single role and scope. Use the same actor and resource checks in shared handlers for HTTP routes, GraphQL queries and mutations, and gRPC methods.

- Resolve ownership from the authenticated account and the stored resource. For institution staff, match the resource's institution to the account's institution ID. Filter lists, searches and counts by the same rules as individual records.
- Limit self-service updates to approved fields. Check ownership of employment, exams and further studies through their parent member. Restrict direct profile creation to the approved onboarding paths.
- Implement staff invitations, role changes, suspension and removal under the permission matrix. Prevent self-escalation and protect the last active platform admin even during concurrent changes. Apply revocations immediately and audit changes.
- Return transport-appropriate errors for missing credentials and denied access. Carry these checks into every later phase, including live chat connections and store operations.

**Decide before implementation**

1. Which information is public to guests, and which actions require a verified member or verified affiliation?
2. Can institution staff see private member fields? Which platform support actions require explicit approval and an audit record?
3. Who can grant or revoke each permission? Should sensitive actions such as deletion require fresh authentication?
4. Who triggers staff offboarding? How should we handle staff access when an organization changes its email domain?

**Release check** — Test every role, anonymous access and revoked access across all three transports. An admin at A cannot read or change B's records by substituting an ID. Members cannot edit another member's data. Concurrent changes cannot remove the final platform admin.

## Phase 4 — Profiles and institutional affiliation

Allow a member to start with a display name and verified login. Store contact details privately. Move branch, admission year and passing year into an education record. A member can have zero or more records. Link each to an institution when known and track verification separately from public visibility. Keep employment, exams and further studies as optional profile data with explicit access rules.

**Decide before implementation**

1. Who can register independently? Are current students and people without a degree eligible?
2. Can a member list multiple institutions or multiple qualifications from one institution?
3. What proves attendance? Who can approve, reject or revoke a link, and how can a member dispute a decision?
4. Which fields can other members see? Can an institution see a member's contact details or unrelated education history?

**Release check** — A new member can join without an institution. Verification at A confers no privileges at B. Removing a link preserves the member's account.

## Phase 5 — Platform management and deletion

Separate suspension, removal from an institution and permanent deletion. Record the operator, target, reason and outcome of administrative actions. Suspend access immediately and run permanent cleanup as a resumable operation. Define retention per data type before accepting real users or orders.

**Decide before implementation**

1. Should deletion have a recovery period or require a second approval?
2. When an institution closes, what happens to affiliations, staff access, posts, open orders and refunds?
3. When a member is deleted, what should other people see in old comments, conversations and orders?
4. Who can restore a suspended account? Should restoration require fresh email verification?

**Release check** — Removing an institution disables its staff accounts and revokes their sessions while independent member accounts remain usable. Retrying deletion produces the same outcome and preserves required transaction records.

## Phase 6 — Following, posts and comments

Use one directed follow relationship per pair. Derive followers and following from that relationship. Start with a chronological feed and cursor pagination. Apply audience and blocking rules to feeds, search, direct links, comments and notifications. Add reporting and moderation before opening the feed.

**Decide before implementation**

1. Can members follow institutions? Can staff publish as an institution, and who approves those posts?
2. Are follows immediate or subject to approval? Can guests read posts?
3. Which audiences are supported — all members, followers, verified alumni of one institution or selected groups?
4. Can people reply to comments, edit posts or upload media? Who can moderate each audience?

**Release check** — A blocked viewer cannot retrieve a restricted post or comment through any entry point. Duplicate follow requests produce one relationship.

## Phase 7 — One-to-one chat

Start with one conversation per member pair. Persist messages before notifying connected clients through SignalR. Authorize both conversation history and live delivery. Use client message IDs to deduplicate retries and a cursor to retrieve missed messages after reconnecting.

**Decide before implementation**

1. Who can initiate a chat? Should strangers send requests first? Can staff message members officially?
2. Is end-to-end encryption required? What evidence can a recipient submit when reporting abuse?
3. What happens to history after blocking or deletion? Can a sender retract a message for both participants?
4. Are attachments, read receipts and offline notifications needed at launch?

**Release check** — A third party cannot read or subscribe to a conversation. Reconnecting recovers missed messages without duplicates. Blocking stops new delivery.

## Phase 8 — Institution stores

Give each institution its own catalog, inventory and order queue. Start with a single institution per checkout. Save purchase-time prices and product descriptions on the order. Reserve stock atomically and confirm payment through verified provider events. Handle duplicate events, failed payments and refunds explicitly.

**Decide before implementation**

1. What can institutions sell? Can all members buy or only verified alumni?
2. Who collects payment, issues invoices, receives payouts and handles disputes? Does the platform charge a fee?
3. Which countries, currencies and fulfillment methods are required?
4. Who can edit inventory, fulfill orders and authorize refunds? What happens to pending purchases when a store closes?

**Release check** — Two buyers cannot purchase the same last unit. Repeated payment events produce one order confirmation. Staff can access only their own store's orders.

## Phase 9 — Pilot and rollout

Pilot with at least two institutions and independent members. Test role boundaries across transports, session recovery, browser credential handling, HTTPS, CORS, request forgery protection for cookie-based flows, rate limits behind the deployment proxy, backup restoration, moderation workflows and account recovery. Measure feed queries, chat delivery and checkout under the expected load before deciding whether any module needs independent deployment.

**Decide before implementation**

1. Which clients and regions launch first? How many active members, concurrent chats and orders should the pilot support?
2. Who handles support, moderation and payment disputes, and within what response times?
3. What availability, recovery time and acceptable data loss targets apply?
4. Which metrics determine whether to expand the pilot?

**Release check** — The pilot meets agreed targets and operators can restore data, revoke access and resolve a reported incident.
