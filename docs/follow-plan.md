# Plan: Follow a User (`addfollow` branch)

> Status: **implemented on this branch (uncommitted — awaiting owner review).**
> Branch `addfollow` created from current `main` (`0a0c6bd`, which includes the
> merged user-settings work). All other branches were deleted locally and on
> the remote before this branch was created; only `main` and `addfollow` remain.
>
> Owner decisions applied: notifications deferred to a future feature (§1,
> §10.5); the remaining §10 questions were taken at the proposed defaults —
> no public profile page in this branch, public list reads with auth-only
> writes, banned users ignored (unenforced today), and the self-follow CHECK
> migration included. One semantics clarification vs §3: `FollowResultDto` /
> `FollowStatusDto` counts describe the **target** user (their follower and
> following counts), keeping result and status shapes consistent.

## 1. Decisions proposed for the MVP

| Decision | Proposed choice |
| --- | --- |
| Core actions | **Follow / unfollow**, idempotent, mirroring like/unlike (`POST` + `DELETE` on the same route). Protected accounts, follow requests, block/mute: out of scope. |
| Lists | Paginated **followers** and **following** lists per user. Proposed: readable without auth (like `GET comments`); follow-state flags are computed against the caller when signed in and default to `false` for guests. |
| Where the button lives (MVP) | Video detail page owner row only — the one place today where a viewer sees another user with context. Reusable `FollowButtonComponent` so comment authors / a future public profile can adopt it without rework. |
| Follow state on payloads | Embed `FollowedByMe` + `FollowerCount` in `VideoOwnerDto` (video detail), mirroring `LikedByMe` on `VideoDetailsDto`. Feed cards and comment authors deferred (would need batch lookups). |
| Counts | **Computed** from the `Follows` table (`COUNT` queries) — no denormalised counters on `User`. The existing indexes make this cheap; avoids a second counter to keep in sync on account deletion. |
| Self-follow | Rejected with `400` Validation ("You cannot follow yourself."). Unfollow-self stays idempotent `200` (no row can exist). |
| Idempotency | Double-follow and unfollow-when-not-following both succeed, like like/unlike. Concurrent duplicate follows are absorbed via the unique-violation catch, copied from `LikeAsync`. |
| Notifications | Deferred. The `Notification` entity exists but has no service, mapping consumer, or UI; wiring "X followed you" is a separate feature. |
| Following feed | Deferred. No "clips from people I follow" filter exists in `VideoQuery`; that is its own feature on top of this graph. |

## 2. Current state (verified in code)

Backend — the table is ready; nothing uses it:

- `Follow` already exists with `FollowerId`, `FollowingId`, `CreatedAt` and both
  navigations (`Clips.Domain/Models/Follow.cs`), plus matching nav collections on
  `User` (`User.cs:23`). `FollowMapping` (`Persistence/EntityMapping/FollowMapping.cs`)
  sets the composite key `(FollowerId, FollowingId)`, both FKs
  `DeleteBehavior.Restrict`, applied automatically via
  `ApplyConfigurationsFromAssembly` (`ApplicationDbContext.cs:18`).
- The `Follows` table has been migrated since the initial migration
  (`20261129165435_initCreate`), PK on the pair, index on `FollowingId`
  (the PK prefix itself serves `FollowerId` lookups). **No migration is required
  for the MVP.** One optional hardening migration is proposed in §4.5.
- There is **no follow service, interface, DTO, or controller**. A repo-wide
  search for `Follow` outside the domain/mapping/migrations returns nothing.
- Users have no handle/username: identity is the Identity string id plus a
  non-unique `DisplayName` (`UserSettings` plan, §2). Follow routes therefore
  address the target by user id: `/api/users/{userId}/follow`.
- `User.IsBanned` exists but is **never checked anywhere** in the codebase
  (login, video, engagement). Banned-user semantics for follow are an open
  question (§10), not something to invent silently.
- **Load-bearing gap:** account deletion (`AuthService.DeleteAccountAsync`,
  `Services/Authentication/AuthService.cs:204`) bulk-deletes `RefreshToken`,
  `PasswordReset`, `Like`, and `Comment` rows inside its transaction, but not
  `Follow` rows. Both `Follow` FKs are `Restrict`, so once anyone follows (or is
  followed by) a user, `UserManager.DeleteAsync` will fail on the FK. This
  branch must add the `Follow` cleanup to that transaction (see §4.4) or
  follow will silently break account deletion. No counters need reconciling
  because counts are computed, not denormalised.
- Patterns to mirror: thin controller + `ApiResponseGeneric<T>.ToActionResult()`
  + `TryGetUserId` extraction (`VideoEngagementController.cs:174`),
  idempotent like/unlike with unique-violation absorption
  (`VideoEngagementService.cs:37`), paged comments with page clamping against
  `VideoSettings` defaults/max (`VideoEngagementService.cs:130`), avatar URLs
  only when `AvatarKey` is set (`VideoOwnerDto` mapping in `VideoService.cs:937`),
  `[LoggerMessage]` partials, new log-event range **7000–7099** in
  `Clips.Application/Logging/LogEvents.cs` (update `LogEventsTests` ranges).

Frontend — identity plumbing exists; no social surface at all:

- No `follow` anywhere in `Angular/src`. No public profile route
  (`app.routes.ts` has feed/upload/manage/settings/games/admin/auth/about only)
  and no user search — the only places a signed-in viewer encounters another
  user are the video-detail owner row
  (`video-detail-page.component.html:54`), video cards, and comment items.
- `VideoOwner` (`domain/videos/video-details.ts:3`) carries
  `userId/displayName/profileImageUrl` — the id needed for follow calls is
  already in the payload. `VideoDetails.likedByMe` + `VideosFacade.toggleLike`
  (`videos.facade.ts:186`) is the exact precedent for optimistic
  follow-button state with rollback.
- The users feature (`application/users/users.facade.ts`,
  `infrastructure/users/http-user.repository.ts`, bound in `core/providers.ts:33`)
  is the natural home for the port/repository additions; cross-feature facade
  injection already has precedent (`UsersFacade` injects `AuthFacade`).
- Guest handling precedent: `toggleLike` redirects guests to
  `/auth/login` with a return URL (`video-detail-page.component.ts:107`).
  `ApiClient` + `encodeURIComponent` path params precedent:
  `http-user.repository.ts:60`.

## 3. API contract (new)

The acting user always comes from the JWT (`ClaimTypes.NameIdentifier`); the
target user is addressed by id in the path. Responses use the standard envelope.

| Method | Route | Auth | Success | Errors |
| --- | --- | --- | --- | --- |
| `POST` | `/api/users/{userId}/follow` | required | `200` `FollowResultDto` | `400` self-follow, `401`, `404` target missing |
| `DELETE` | `/api/users/{userId}/follow` | required | `200` `FollowResultDto` (idempotent) | `401` |
| `GET` | `/api/users/{userId}/follow` | optional | `200` `FollowStatusDto` | `404` target missing |
| `GET` | `/api/users/{userId}/followers?page&pageSize` | optional | `200` `PagedResult<FollowUserDto>` (newest follow first) | `404` target missing |
| `GET` | `/api/users/{userId}/following?page&pageSize` | optional | `200` `PagedResult<FollowUserDto>` (newest follow first) | `404` target missing |

New DTOs (`Clips.Application/DTOs/Users/`, mirroring `LikeResultDto` /
`CommentAuthorDto` naming):

- `FollowResultDto { bool Following; int FollowerCount; int FollowingCount; }` —
  returned by both follow and unfollow (target's follower count, caller's
  following count), mirroring `LikeResultDto { Liked, LikeCount }`.
- `FollowStatusDto { bool Following; int FollowerCount; int FollowingCount; }` —
  same shape as the result; a cheap status probe for surfaces that don't embed
  follow state (future comment-author buttons, public profile).
- `FollowUserDto { string UserId; string DisplayName; string? Bio;
  string? ProfileImageUrl; DateTime FollowedAt; bool FollowedByMe; }` —
  one row of a followers/following list; `FollowedAt` is `Follow.CreatedAt`;
  `ProfileImageUrl` is a fresh presigned URL, `null` when no avatar (same rule
  as `CurrentUserProfileDto`).
- `FollowQuery { int Page = 1; int PageSize = 20; }` — mirrors `CommentQuery`;
  the service clamps against new `VideoSettings.DefaultFollowPageSize` /
  `MaxFollowPageSize` (20 / 50) exactly like comment paging.

Embeddings in existing payloads (small, additive):

- `VideoOwnerDto` += `bool FollowedByMe; int FollowerCount;` — populated in the
  video-detail mapping (`VideoService.cs:937`) next to `LikedByMe`. Anonymous
  callers get `FollowedByMe = false` and the real count. Feed
  (`VideoListItemDto`) deliberately unchanged in the MVP.
- `CurrentUserProfileDto` += `int FollowerCount; int FollowingCount;` — mapped
  in `UserService.MapProfileAsync` so the settings page can show both counts
  without extra calls.

## 4. Backend implementation steps

1. **Application layer**
   - New interface `Interfaces/IFollowService.cs` (separate from `IUserService`,
     like `IVideoEngagementService` is separate from `IVideoService` —
     `UserService` is already 446 lines): `FollowAsync`, `UnfollowAsync`,
     `GetStatusAsync`, `GetFollowersAsync`, `GetFollowingAsync` — all
     `ApiResponseGeneric<T>` style, caller id first, `currentUserId` nullable
     on the read methods (mirroring `GetCommentsAsync`).
   - DTOs per §3 under `DTOs/Users/`.
   - `LogEvents`: add 7000-range ids (`UserFollowed` 7001, `UserUnfollowed`
     7002, `FollowRejected` 7003) and extend `LogEventsTests` (new documented
     range `(7000, 7099)` + its grouping test, like the 6000 group).
2. **Infrastructure service** — `Services/User/FollowService.cs` (`partial`,
   deps: `ApplicationDbContext`, `IAvatarService`, `ILogger<FollowService>`):
   - Target resolution shared by all methods: load target `AsNoTracking`;
     missing → `404` "User not found." Self-check (`targetId == callerId`) on
     follow only → `400` Validation + `FollowRejected` warning log.
   - `FollowAsync`: if a `Follow` row already exists, return current counts
     (idempotent). Otherwise insert `{ FollowerId = callerId,
     FollowingId = targetId }`, `SaveChanges`, and on unique violation
     (`PostgresException` 23505, copied `IsUniqueViolation` helper) clear the
     tracker, recount, and return `Following = true` — the concurrent-follow
     path from `LikeAsync` (`VideoEngagementService.cs:63`). A foreign-key
     violation here means the target was deleted mid-flight → `404`.
   - `UnfollowAsync`: load the row, remove if present, idempotent `200` either
     way; recount after save.
   - Counts: `FollowerCount = COUNT(FollowingId == target)`,
     `FollowingCount = COUNT(FollowerId == target)` (target's own following
     count is included so list/profile headers need no extra call).
   - Lists: query `Follows` filtered by target, `Include` the user navigation,
     order `CreatedAt desc` (then `UserId` as a stable tiebreak), clamp paging
     like `GetCommentsAsync`, map with presigned avatar only when `AvatarKey`
     is set. `FollowedByMe` is resolved with **one** extra query for the page:
     load the ids the caller follows among the page's user ids into a set
     (no N+1); `false` for guests.
   - `[LoggerMessage]` partials in the established style; never log emails or
     presigned URLs.
3. **API host** — new `Controllers/FollowController.cs`,
   `[Route("api/users/{userId}")]`: follow/unfollow actions carry `[Authorize]`
   per-action (like `VideoEngagementController`), read actions stay anonymous
   and pass the optional caller id. `TryGetUserId`/`MissingUserId` copied.
   A separate controller (not `UsersController`, whose route is `api/users/me`)
   avoids disturbing the shipped settings routes. No `:guid` constraint —
   Identity ids are strings. Register `AddScoped<IFollowService, FollowService>()`
   in `Extensions/ApplicationServicesExtensions.cs`.
4. **Account deletion fix (required, see §2):** in
   `AuthService.DeleteAccountAsync`, inside the existing transaction and before
   `UserManager.DeleteAsync` (~`AuthService.cs:262`), add:
   `Set<Follow>().Where(f => f.FollowerId == userId || f.FollowingId == userId).ExecuteDeleteAsync(...)`.
   No counter reconciliation needed (counts are computed).
5. **Embeddings:** populate the new `VideoOwnerDto` / `CurrentUserProfileDto`
   fields (§3). In `VideoService` the detail mapping already computes
   `LikedByMe` for the caller, so `FollowedByMe` is one `AnyAsync` and
   `FollowerCount` one `CountAsync` — only when a caller is present for the
   boolean; the count is unconditional.
6. **Optional DB hardening (decide before implementing):** a CHECK constraint
   `FollowerId <> FollowingId` in `FollowMapping` + one migration, so
   self-follow rows are impossible even if a service bug slips through. This is
   the only migration in scope; everything else already exists.

## 5. Frontend implementation steps

Follow the established layering (`presentation → application → domain`,
`infrastructure` implements ports; bindings in `core/providers.ts`).

1. **Domain** — `domain/users/user-follow.ts`:
   `FollowResult { following, followerCount, followingCount }`,
   `FollowStatus` (same fields), `FollowUser { userId, displayName, bio,
   profileImageUrl, followedAt: Date, followedByMe }`. Add
   `followerCount`/`followingCount` to `UserProfile` and
   `followedByMe`/`followerCount` to `VideoOwner` (`video-details.ts:3`).
2. **Users feature (application/infrastructure)** — extend, don't duplicate:
   - Port `application/users/ports/user.repository.ts` +=
     `follow(userId)`, `unfollow(userId)`, `getFollowStatus(userId)`,
     `getFollowers(userId, page, pageSize)`, `getFollowing(userId, page, pageSize)`.
   - `UsersFacade` += actions that call the port and maintain list state
     (followers/following `PagedResult` signals with the existing sequence-guard
     pattern from `loadSessions`), plus `follow`/`unfollow` returning the
     server `FollowResult`. After a successful toggle, patch any loaded list
     row's `followedByMe` for that user id.
   - `infrastructure/users/`: add follow contracts to `contracts/user.contracts.ts`,
     mappers to `user.mapper.ts` (date conversion; `null` avatar passthrough),
     methods to `http-user.repository.ts` using `ApiClient`
     (`post`/`delete`/`get` with `encodeURIComponent(userId)`; paged GETs build
     `?page=&pageSize=` like the comments/feed repositories). No new provider
     binding — `UserRepository` is already bound.
3. **Presentation**
   - New reusable `presentation/users/components/follow-button/` standalone
     `OnPush` component: inputs `userId`, `followedByMe`, `followerCount`
     (optional, renders "`N` followers" when provided), output `changed`.
     Behaviour mirrors `toggleLike`: guests are sent to
     `/auth/login` with the current return URL; the button is hidden when
     `userId` is the signed-in user's own id; clicks flip optimistically via
     `UsersFacade`, roll back on error, and surface errors through the parent
     (`FormAlertComponent`/toast — the component emits, the page owns the alert).
   - **Video detail page** (`video-detail-page.component.html:54` owner row):
     render `app-follow-button` next to the owner name when `!isOwner()`,
     seeded from `video.owner.followedByMe` / `followerCount`; on `changed`,
     keep local component signals for owner follow state/count in sync
     (detail payload is only refetched on navigation).
   - **Settings page**: show follower/following counts in the profile section
     (from the extended `UserProfile`), and add followers/following lists
     (own lists only in the MVP) reusing `FollowButtonComponent` per row —
     "Follow back" on followers, "Following"/unfollow on following.
4. No changes to feed, video cards, or comment items in the MVP (see §8).

## 6. Tests

Backend (`Clips.UnitTests/Infrastructure/Services/FollowServiceTests.cs`,
harness = `TestDbContextFactory` + substituted `IAvatarService`, patterns from
`VideoEngagementServiceTests`):

- Follow: creates the row, returns `Following = true` with correct counts;
  second follow is idempotent (one row, same result); simulated unique
  violation on save → success with recounted values, tracker cleared.
- Follow self → `400` Validation, no row. Follow missing target → `404`.
  Unfollow: removes row; unfollow-when-not-following still `200` idempotent.
- Status: counts correct for follower/following/following-nobody; guest
  (`currentUserId = null`) gets `Following = false` with real counts.
- Lists: newest-follow-first order, paging clamps (`page < 1`, oversize
  `pageSize`), `FollowedByMe` true only for rows the caller follows,
  presigned URL only when avatar set, `404` for missing target user.
- `VideoServiceTests` additions: detail payload embeds `FollowedByMe`/
  `FollowerCount` for a signed-in caller; `false`/real-count for guests.
- `LogEventsTests`: 7000-range group assertions.

Integration (`Clips.IntegrationTests/Services/FollowServiceIntegrationTests.cs`,
PostgreSQL Testcontainers, `VideoEngagementServiceIntegrationTests` style):

- Follow/unfollow round-trips across contexts; duplicate insert violates the
  composite PK; counts agree after interleaved follow/unfollow of several users.
- **Account deletion:** a user with followers and followings can be deleted
  through `DeleteAccountAsync` and both directions of rows are gone (§4.4).
- If the optional CHECK migration (§4.6) is taken: direct self-follow insert
  is rejected by the database.

Frontend (Vitest):

- `user.mapper.spec` additions — follow result/status/user mapping incl. date
  parsing and `null` avatar/bio.
- `users.facade.spec` additions (fake `UserRepository`) — follow/unfollow
  update loaded list rows, list loads replace vs. append, stale-response
  sequence guard.
- `follow-button.component.spec` — hidden for own id, guest click emits the
  login redirect intent, optimistic flip + rollback on API failure,
  follower-count label rendering.

Run: `dotnet build API/Clips.sln`,
`dotnet test --solution API/Clips.sln --filter-not-trait "Category=Integration"`,
full `dotnet test API/Clips.sln` (Docker) for integration,
`npm test -- --watch=false`, `npm run lint`, `npm run build` in `Angular/`.

## 7. Delivery order on this branch

1. Backend core: DTOs → `IFollowService` → `FollowService` → `FollowController`
   → DI → log events → unit + integration tests.
2. Cross-cutting fixes: account-deletion `Follow` cleanup (+ integration test);
   `VideoOwnerDto` / `CurrentUserProfileDto` embeddings (+ `VideoServiceTests`).
3. Optional CHECK-constraint migration (§4.6) if approved.
4. Frontend plumbing: domain models → repository port/facade/repository/mapper
   → specs.
5. Frontend UI: `FollowButtonComponent` → video-detail owner row → settings
   counts/lists → specs.
6. Docs: add the `/api/users/{userId}/follow…` routes to the README API
   overview (`README.md:379` Users section), update this plan's status.

Manual verification matrix: sign in as A, open B's clip → Follow (count +1,
button flips, survives reload); follow again via refresh (no duplicate/error);
unfollow (count −1); self-clip shows no button; guest sees button → login with
return URL → lands back on the clip; concurrent double-clicks settle to one
row; settings shows counts and both lists with working Follow back/Unfollow;
delete A's account while A has followers/followings (succeeds, B's counts drop).

## 8. Out of scope (follow-ups)

Public profile page (`/users/{userId}` with bio, counts, clips, and lists for
*other* users), user search/discovery and suggestions, follow buttons on
comment authors and feed cards (needs `followedByMe` batching in
`CommentAuthorDto` / `VideoListItemDto`), a "Clips from people I follow" feed
filter, follow notifications (entity exists, no notification service/UI),
private accounts and follow requests, block/mute, denormalised follower
counters, unique usernames/handles.

## 9. Acceptance criteria

- [ ] Signed-in user can follow and unfollow another user from a clip's owner
      row; the action is idempotent, race-safe, and reflected immediately
      (optimistic UI with rollback on error) and after reload.
- [ ] Self-follow is rejected (`400`); missing target is `404`; guests are
      redirected to login with return URL from the follow button.
- [ ] Followers/following lists are paginated, newest first, with avatars and
      correct `followedByMe` flags; counts on the video-detail owner and in
      the settings profile match the lists.
- [ ] Account deletion succeeds for users with follow relationships, and the
      other side's counts decrease accordingly.
- [ ] No schema change beyond the optional self-follow CHECK (§4.6); new tests
      pass (unit + integration + Vitest); builds and lint clean; README updated.

## 10. Open questions (answer before implementation)

1. **Public profile page in this branch?** The MVP above lets users follow only
   from a clip's owner row and view only their *own* lists (in settings). A
   minimal `/users/{userId}` page (name, avatar, bio, counts, follow button,
   their public clips, both lists) makes the graph browsable but roughly
   doubles the frontend scope. Recommended: defer to a follow-up branch.
2. **Are followers/following lists public (no auth)?** Proposed yes, mirroring
   public comments, with `followedByMe` degraded to `false` for guests.
   Alternative: auth-only lists. Recommended: public reads, auth-only writes.
3. **Banned users:** `IsBanned` is currently unenforced anywhere. Should a
   banned target 404 on follow (and vanish from lists), or is ban enforcement
   its own future feature and follow ignores it for now? Recommended: ignore
   in this branch, decide with ban enforcement generally.
4. **Self-follow CHECK migration (§4.6):** include the database constraint, or
   rely on the service check only (zero migrations)? Recommended: include —
   one small migration, closes the class of bugs permanently.
5. **Notification on new follower:** defer (proposed), or is "X followed you"
   expected in this branch despite no notification service/UI existing?
   Recommended: defer.
