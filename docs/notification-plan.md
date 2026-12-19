# Plan: Notifications — New Video from a Followed User (`addnotification` branch)

> Status: **plan only — not implemented yet.** Branch `addnotification` created
> from current `main` (`ef4a6bd`, the merged `addfollow` work). Git does not
> allow spaces in branch names, so `add notification` became `addnotification`,
> matching the `addfollow` / `usersettings` convention.
>
> Implementation should not start until the open questions in §10 are answered.

## 1. Decisions proposed for the MVP

| Decision | Proposed choice |
| --- | --- |
| MVP trigger | **One event only:** a creator you follow publishes a new video. New-follower and other notification types are out of scope (the plumbing is generic, so they are cheap follow-ups). |
| Transport | **SignalR with SSE enabled.** Clarification: SignalR is the framework; SSE (Server-Sent Events) is one of its transports. The hub accepts WebSockets **and** SSE (POST-negotiated), so pushes keep working where WebSockets are blocked. The client uses default negotiation. Single API instance, no Redis backplane in this MVP. |
| Persistence first, push second | Every push is backed by a stored `Notification` row. The row is the source of truth (offline users catch up from the list API); the SignalR send is best-effort and must never fail the upload that triggered it. |
| When "uploaded" fires | When a video first becomes **Ready + Public**: at upload completion (`CompleteUploadAsync` sets `Ready`) and when an edit flips a Ready video from Private → Public. Uploading as Private, or still-processing videos, do not notify. |
| Fan-out | Fan-out on write: one `Notification` row per follower (followers = `Follows` rows where `FollowingId == creator`), inserted in one batch, then one SignalR send per recipient user. |
| Message text | Stored snapshot at creation time (`"{DisplayName} uploaded a new video: {Title}"`) in the existing `Message` column, so notifications stay readable after renames. Actor/video fields are resolved live for linking. |
| UI surface (MVP) | Navbar bell with unread-count badge + dropdown panel (latest notifications, click → open video + mark read, mark-all-read). No dedicated notifications page yet. Live pushes also raise a toast (existing `ToastService`). |

## 2. Current state (verified in code)

Backend — the table is ready; nothing uses it:

- `Notification` already exists: `Id, UserId` (recipient), `Type` (string),
  `Message` (nullable), `ActorUserId` (nullable), `VideoId` (nullable),
  `IsRead`, `CreatedAt`, with navigations `User`, `ActorUser`, `Video`
  (`Clips.Domain/Models/Notification.cs`). `NotificationMapping` maps it with
  **all three FKs `DeleteBehavior.Restrict`** (recipient, actor, video).
- The `Notifications` table has been migrated since the initial migration
  (`20261129165435_initCreate`) and is in the model snapshot. **No migration is
  required for the MVP** unless the optional NOT NULL tightening in §4.6 is taken.
- There is **no notification service, interface, DTO, or controller**, and no
  SignalR anywhere: no `AddSignalR()`/`MapHub` server-side, and no
  `@microsoft/signalr` package in `Angular/package.json`. Server SignalR ships
  in the ASP.NET Core shared framework, so no new NuGet package is needed.
- **Load-bearing gap (same shape as the follow fix):** account deletion
  (`AuthService.DeleteAccountAsync`) cleans up refresh tokens, password resets,
  likes, comments, and follows — but not notifications. With `Restrict` FKs on
  both recipient and actor, deleting a user who has sent or received
  notifications will fail on the FK. This branch must extend that cleanup (see
  §4.5), including detaching any tracked `Notification` entries after the bulk
  delete (the `Follow` detachment pattern from the `addfollow` work).
  Video rows are soft-deleted (`DeletedAt`), so the video FK is not a deletion
  blocker today.
- Video lifecycle: uploads start `PendingUpload`; `CompleteUploadAsync` is the
  single place that sets `Status = Ready` (`VideoService.cs:609`) after
  validating the stored objects, and an already-`Ready` video short-circuits
  (`VideoService.cs:520`) — so notification fan-out hooked after that
  `SaveChanges` cannot double-fire from completion retries. Visibility is
  changed in `UpdateAsync` (`VideoService.cs:711` area) — the Private → Public
  transition on a `Ready` video is the second trigger point.
- Audience query already exists in the follow feature: followers of a creator
  are `Follows` rows with `FollowingId == creatorId`
  (`FollowService.cs:180` pattern).
- Auth/CORS gaps for a browser hub connection:
  - JWT bearer (`AuthenticationExtensions.cs`) has **no query-string token
    handling**. Browsers cannot set `Authorization` headers on WebSocket
    connects, so SignalR's standard `?access_token=` negotiate pattern needs an
    `OnMessageReceived` hook scoped to the hub path.
  - The CORS policy (`WebApiExtensions.cs:76`) allows configured origins with
    any header/method but **no `AllowCredentials()`**, which SignalR's
    cross-origin negotiate requires. The policy must add it (origins are
    already explicit, which is compatible).
  - JWTs always carry the user id (`NameClaimType = NameIdentifier` is
    configured), so the hub can address sends by user id once authorized.
- Patterns to mirror: thin controller + `ApiResponseGeneric<T>.ToActionResult()`
  + `TryGetUserId` (`FollowController`), paged current-user lists
  (`FollowService.GetFollowersAsync` with `VideoSettings` page clamping),
  avatar-URL-only-when-`AvatarKey`-set mapping, `[LoggerMessage]` partials,
  new log-event range **8000–8099** in `Clips.Application/Logging/LogEvents.cs`
  (update `LogEventsTests`), and the established layering — hub and sender in
  Infrastructure (like other services), the Api project only maps the endpoint.

Frontend — toast exists; no notification surface at all:

- `ToastService` (`shared/ui/toast/toast.service.ts`) is ready to surface live
  pushes. No bell, badge, dropdown, or notifications route exists; the navbar
  right side holds the account menu (`app-shell.component.html:102`).
- Access tokens live only in memory: `AuthSessionStore.accessToken`
  (`auth-session.store.ts:12`) is a computed signal but **not exposed on
  `AuthFacade`**; `AuthTokenStorage` persists only the refresh token. The hub
  client's `accessTokenFactory` needs a new read-only `accessToken` signal on
  `AuthFacade` (one-line delegation to the store). Because the factory is
  re-invoked on every (re)negotiate, automatic reconnects after a token refresh
  pick up the fresh token without special handling.
- The users/games/videos features establish the pattern to copy for a new
  notifications feature: `domain → application (facade + port) → infrastructure
  (http repository, contracts, mapper)`, bindings in `core/providers.ts`,
  root-singleton facade with sequence-guarded loads.

## 3. API contract (new)

All routes require `[Authorize]` and address the **current** user — no user-id
in the path. Responses use the standard envelope.

| Method | Route | Success | Errors |
| --- | --- | --- | --- |
| `GET` | `/api/users/me/notifications?page&pageSize` | `200` `PagedResult<NotificationDto>` (newest first) | `401` |
| `GET` | `/api/users/me/notifications/unread-count` | `200` `UnreadCountDto` | `401` |
| `POST` | `/api/users/me/notifications/{id}/read` | `200` `NotificationDto` (idempotent) | `401`, `404` not yours / missing |
| `POST` | `/api/users/me/notifications/read-all` | `200` envelope | `401` |

Realtime endpoint (not a controller action):

| Route | Auth | Notes |
| --- | --- | --- |
| negotiate + connect `/hubs/notifications` | required (JWT via `access_token` query string) | SignalR hub; server → client event `NotificationReceived` carrying a `NotificationDto`. No client-invokable methods in the MVP. |

New DTOs (`Clips.Application/DTOs/Users/` for the query result, mirroring
follow naming; type constants in `Clips.Application/DTOs/Users/NotificationTypes.cs`
or `Clips.Domain` — decide in implementation, string values are the contract):

- `NotificationDto { int Id; string Type; string? Message;
  string? ActorUserId; string? ActorDisplayName; string? ProfileImageUrl;
  Guid? VideoPublicId; string? VideoTitle; bool IsRead; DateTime CreatedAt; }`
  — `Type` is `"NewVideo"` for this MVP. `VideoPublicId` (not the internal int
  `VideoId`) is what the client links to. `Message` is the stored snapshot;
  actor fields are live-resolved and `null` if the actor row is gone.
- `UnreadCountDto { int Count; }`.
- `NotificationQuery { int Page = 1; int PageSize = 20; }` — mirrors
  `FollowQuery`; clamped against `VideoSettings.DefaultNotificationPageSize` /
  `MaxNotificationPageSize` (20 / 50).

Push payload = the same `NotificationDto`, sent as
`Clients.User(recipientId).SendAsync("NotificationReceived", dto)`.

## 4. Backend implementation steps

1. **Application layer**
   - `Interfaces/INotificationService.cs` (separate, like `IFollowService`):
     `NotifyVideoPublishedAsync(video, cancellationToken)` (internal fan-out),
     `GetMineAsync`, `GetUnreadCountAsync`, `MarkReadAsync`, `MarkAllReadAsync`
     — `ApiResponseGeneric<T>` style, caller id first.
   - `Interfaces/IRealTimeNotifier.cs` — one-method abstraction
     `Task NotifyAsync(string userId, NotificationDto notification, CancellationToken)`
     so `NotificationService` stays testable without hub plumbing (substitute
     in unit tests, assert fan-out sends).
   - DTOs + `NotificationTypes` constants (`NewVideo`) per §3.
   - `LogEvents`: 8000 range (`NotificationCreated` 8001,
     `NotificationPushFailed` 8002, `NotificationRead`/`NotificationsReadAll`
     as needed) + `LogEventsTests` range/group updates.
2. **Realtime (Infrastructure)** — `Hubs/NotificationsHub.cs` (`[Authorize]`,
   no client methods) and `Services/Notifications/SignalRNotificationSender.cs`
   implementing `IRealTimeNotifier` via `IHubContext<NotificationsHub>`:
   - Sender catches/logs push failures (`NotificationPushFailed`) and never
     throws to the caller — persistence already succeeded.
   - In `Clips.Api`: `AddSignalR()` (in `WebApiExtensions.AddApiServices`),
     `app.MapHub<NotificationsHub>("/hubs/notifications")` in `UseApiPipeline`
     with transports WebSockets + ServerSentEvents; add `AllowCredentials()` to
     the CORS policy; add `JwtBearerEvents.OnMessageReceived` in
     `AuthenticationExtensions` copying `access_token` into the token **only**
     when the path starts with `/hubs` (never for regular API routes).
   - Register `INotificationService` ( scoped) and `IRealTimeNotifier` in
     `ApplicationServicesExtensions`. Single-instance assumption documented in
     code (no backplane; scale-out would add Redis later).
3. **Fan-out service** — `Services/User/NotificationService.cs` (partial,
   deps: `ApplicationDbContext`, `IAvatarService`, `IRealTimeNotifier`,
   `ILogger<NotificationService>`):
   - `NotifyVideoPublishedAsync(video)`: load follower ids
     (`Follows.Where(FollowingId == video.UserId)`), actor display name/avatar;
     build one `Notification { UserId = follower, Type = NewVideo,
     Message = snapshot, ActorUserId = creator, VideoId = video.Id }` per
     follower; `AddRange` + single `SaveChanges`; then push the mapped DTO to
     each recipient via the sender. Zero followers → no-op. Never called for
     non-Public or non-Ready videos (callers enforce, service re-checks cheaply).
   - List/count/mark-read: query by `UserId == caller` only. Mark-read loads by
     `(Id, UserId)` — someone else's notification is a plain `404`. Both marks
     are idempotent. Mapping resolves actor avatar (only when `AvatarKey` set)
     and the video's `PublicId`/`Title` via the navigations already loaded
     with `Include`.
   - `[LoggerMessage]` partials; never log tokens, emails, or presigned URLs.
4. **Trigger hooks (VideoService)**
   - `CompleteUploadAsync`: after the existing `SaveChanges` + `LogUploadCompleted`
     (`VideoService.cs:609`), if `Visibility == Public`, call
     `NotifyVideoPublishedAsync`. Post-save ordering means a notification
     failure can never roll back the completed upload.
   - `UpdateAsync`: capture `previousVisibility` before assignment; after save,
     if `previous == Private && new == Public && Status == Ready`, notify.
     Re-publishing after flipping back to Private notifies again — accepted
     MVP semantics, documented; a `NotifiedAt` column is the follow-up if it
     ever matters.
   - Dependencies: inject `INotificationService` into `VideoService`
     (constructor + update its test harness). No circularity: notification
     fan-out reads `Follows` directly, it does not call `FollowService`.
5. **Account deletion fix (required, see §2):** in
   `AuthService.DeleteAccountAsync`, inside the existing transaction before
   user deletion, bulk-delete `Notifications` where
   `UserId == userId || ActorUserId == userId`, then detach tracked
   `Notification` entries (the `Follow` pattern from `addfollow`). Other
   users' counters are unaffected (no denormalised notification counters).
6. **No migration required.** Optional tightening only if wanted: make
   `Type`/`Message` required via FluentValidation-style mapping + migration —
   not proposed; the snapshot message is always written by the fan-out.

Controller: extend `UsersController` (`api/users/me`) with the four actions in
§3, reusing its `TryGetUserId`/`MissingUserId` and passing the current user to
the service — no new controller needed.

## 5. Frontend implementation steps

Follow the established layering; notifications get their own feature folder
(like `games`/`users`/`videos`), not an extension of the users feature.

1. **Package + domain**
   - Add `@microsoft/signalr` to `Angular/package.json`.
   - `domain/users/user-notification.ts`:
     `UserNotification { id, type: 'NewVideo' | string, message: string | null,
     actorUserId: string | null, actorDisplayName: string | null,
     profileImageUrl: string | null, videoPublicId: string | null,
     videoTitle: string | null, isRead: boolean, createdAt: Date }`,
     `NotificationType` constants mirroring the backend strings.
2. **Auth token exposure** — add `readonly accessToken = this.store.accessToken`
   to `AuthFacade` (read-only signal delegation; no storage changes).
3. **Application/infrastructure**
   - Port `application/notifications/ports/notification.repository.ts`:
     `getMine(page, pageSize)`, `getUnreadCount()`, `markRead(id)`,
     `markAllRead()`.
   - `NotificationsFacade` (root singleton): `notifications`/`unreadCount`/
     `loading`/`error` signals with sequence-guarded loads (users-facade
     pattern); `loadInitial()` (first page + unread count), `markRead(id)`
     (optimistic local patch + count decrement, rollback not needed beyond
     refetch-on-error simplicity — mirror sessions revoke), `markAllRead()`;
     `applyPush(notification)` prepends (dedupe by id), increments unread, and
     raises the toast via an injected `ToastService` or an output the shell
     subscribes to (facade-side toast is the simpler precedent-free choice —
     decide in code review if the shell should own it).
   - `infrastructure/notifications/`: `contracts`, `mapper` (date parsing,
     `?? null` passthroughs), `http-notification.repository.ts` via `ApiClient`
     (same `/api/users/me/notifications…` routes; `PagedResultContract` mapping
     like follow lists). Bind in `core/providers.ts`.
   - `infrastructure/notifications/notifications-hub.service.ts`: owns the
     `HubConnection` lifecycle — `start()` idempotent (no-op if started),
     `withUrl(\`${apiBaseUrl}/hubs/notifications\`, { accessTokenFactory: () =>
     auth.accessToken() ?? '' })`, `withAutomaticReconnect()`, registers
     `connection.on('NotificationReceived', handler)`, `stop()` on logout.
     Started when a session exists at startup and on login; stopped on logout
     (subscribe to `AuthFacade` session changes — the shell already reacts to
     the user signal for profile loading, mirror that).
4. **Presentation (app shell)**
   - Bell button in the header right cluster (signed-in only), next to the
     account menu: `notifications` icon, unread badge (hidden at 0,
     `99+` cap), `aria-label` with count. Clicking toggles a dropdown panel
     (reuse the account-menu panel styling/behaviour; close on outside click
     and route change like the account menu).
   - Panel: latest notifications (load first page on open), each row = actor
     avatar/initial, snapshot message, relative time (`formatRelativeDate`),
     unread dot; click → `markRead`, navigate to
     `/videos/{videoPublicId}` when present, close panel. Footer: "Mark all
     read" button. Empty state text when there are none.
   - Live push while signed in: facade prepends + badge bumps + toast
     ("{Actor} uploaded a new video — {Title}"). No toast duplication for
     notifications already in the loaded list (dedupe by id covers reconnect
     replays, of which SignalR has none by default — pushes are fire-and-forget;
     the badge/list refetch on panel open is the catch-up path).

## 6. Tests

Backend (`Clips.UnitTests/Infrastructure/Services/NotificationServiceTests.cs`,
harness = `TestDbContextFactory` + substituted `IAvatarService` and
`IRealTimeNotifier`, patterns from `FollowServiceTests`):

- Fan-out: video published → one row per follower with correct
  recipient/actor/video/type/message snapshot; zero followers → zero rows, no
  sends; non-followers receive nothing; creator receives nothing.
- Sends: sender invoked once per recipient with that recipient's id and a DTO
  carrying the video's `PublicId`; sender throwing does not fail the fan-out
  (rows still persisted).
- List: only the caller's notifications, newest first, paging clamps
  (`page < 1`, oversize `pageSize`), actor avatar mapped only when set.
- Unread count + mark-read: count decrements on mark, double-mark idempotent,
  marking someone else's notification → `404` and row untouched; mark-all
  zeroes the count and only affects the caller.
- Triggers (in `VideoServiceTests`): completing a Public upload notifies once
  (repeat complete call does not re-notify — the `Ready` short-circuit);
  completing a Private upload does not notify; Edit Private → Public on a
  Ready video notifies; Public → Private does not.
- Account deletion (in `AuthServiceTests`, mirroring the follow test): user
  with notifications as recipient and as actor can be deleted; rows gone both
  ways.
- `LogEventsTests`: 8000-range group assertions.

Integration (`Clips.IntegrationTests/Services/NotificationServiceIntegrationTests.cs`,
PostgreSQL Testcontainers, `FollowServiceIntegrationTests` style):

- End-to-end on real Postgres: seed creator + followers, run the fan-out,
  verify rows across contexts; uniqueness is not required (duplicate pushes
  would create duplicate rows — the service-level guards above are the
  protection, covered by unit tests).
- SignalR hub transport itself is not integration-tested against a live
  client in this suite (no hub test host precedent in the repo); the sender
  abstraction is verified by substitution, and manual verification (§7)
  covers the wire path.

Frontend (Vitest):

- `notification.mapper.spec` — dto mapping incl. date parsing and null
  actor/video fields.
- `notifications.facade.spec` (fake repository + fake hub service) — initial
  load sets list/count, `applyPush` prepends + bumps unread + dedupes,
  mark-read patches locally, mark-all zeroes.
- Hub service spec — start is idempotent, `accessTokenFactory` reads the
  current token, received event forwards to the registered handler, stop
  closes (fake `HubConnection` via the library's builder is awkward; keep the
  connection creation behind a small factory seam for substitution if needed).
- Bell/panel component spec — badge hidden at 0, shows count, panel lists
  entries and click emits mark-read/navigate intent (follow the
  sessions-settings spec fakes pattern).

Run: `dotnet build API/Clips.sln`,
`dotnet test --solution API/Clips.sln --filter-not-trait "Category=Integration"`,
full `dotnet test API/Clips.sln` (Docker) for integration,
`npm test -- --watch=false`, `npm run lint`, `npm run build` in `Angular/`.

## 7. Delivery order on this branch

1. Backend: DTOs/types → `INotificationService` + `IRealTimeNotifier` →
   hub + sender → `NotificationService` → trigger hooks in `VideoService` →
   `UsersController` actions → DI/CORS/JWT-hub-token wiring → log events →
   account-deletion cleanup → unit + integration tests.
2. Frontend plumbing: `@microsoft/signalr` → domain models → `AuthFacade`
   token exposure → notifications port/facade/repository/mapper/hub service →
   providers → specs.
3. Frontend UI: navbar bell + dropdown panel + toast wiring → specs.
4. Docs: notifications routes + hub endpoint in the README API overview
   (extend the Follows section), plan status update here.

Manual verification matrix: two browsers — A follows B; B uploads a Public
clip (complete it) → A gets toast + badge bump within a second, panel lists
it, click opens the clip and clears the dot; B uploads a Private clip → no
notification; B edits it to Public → A notified; A offline during B's upload →
badge/list catch up on next login/open (push missed, rows present); A marks
all read; A deletes account with notifications in both directions (succeeds);
forced WS block (devtools) still delivers via SSE transport.

## 8. Out of scope (follow-ups)

New-follower / like / comment notification types (plumbing is generic),
email/push-device delivery, notification preferences or muting a creator,
deduping repeat Private↔Public publish cycles (`NotifiedAt` column),
dedicated `/notifications` page with full history pagination UI, SignalR
Redis backplane / multi-instance scale-out, pruning old notifications,
notification payloads for deleted videos beyond leaving the stored row.

## 9. Acceptance criteria

- [ ] When a followed creator's video becomes Ready+Public, each follower
      receives exactly one stored notification and a live SignalR push
      (WebSocket or SSE) without refreshing.
- [ ] Uploading as Private and processing states never notify; the edit
      Private → Public transition on a Ready video notifies once; re-running
      upload completion does not duplicate.
- [ ] Navbar bell shows the correct unread count on load, live pushes bump it,
      and opening/clicking/mark-all-read keep list, badge, and server in sync.
- [ ] Offline followers catch up from `GET /api/users/me/notifications`
      (missed pushes are not lost; they are simply not live).
- [ ] Push failures never fail an upload; account deletion succeeds for users
      with notification history in either direction.
- [ ] No schema migration. New tests pass (unit + integration + Vitest);
      builds and lint clean; README updated.

## 10. Open questions (answer before implementation)

1. **Transports:** client default negotiation with WebSockets + SSE both
   enabled server-side (proposed), or force SSE-only on the client
   (`skipNegotiation`) to match "SignalR with SSE" literally? Proposed:
   negotiate normally — same user-visible behaviour, better defaults, SSE
   still carries the push where WebSockets are blocked.
2. **Edit-trigger:** notify on Private → Public edits of Ready videos too
   (proposed yes), or only at upload completion? Proposed: both transitions,
   via the §4.4 rule.
3. **Panel vs page:** navbar dropdown panel only (proposed), or also a
   dedicated `/notifications` page in this branch? Proposed: panel only.
4. **Repeat publish cycles:** accept a fresh notification each time a video
   flips Private → Public (proposed MVP), or add a `NotifiedAt` column now
   to notify only on first publish (one small migration)?
5. **Scale-out:** single API instance without a SignalR backplane is fine
   for now (proposed yes — document the limitation in code)?
