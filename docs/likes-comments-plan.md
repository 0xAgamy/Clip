# Plan: Likes & Comments (`likes_comments` branch)

> Status: implemented on this branch. Branch created from current `main` (`782a1ec`).
>
> Note on `origin/like-comments`: that remote branch is a stale, pre-refactor
> implementation (flat `API/Controllers`, `Clips_api` naming, Angular `app.module`).
> Do **not** merge or cherry-pick it into the current layered codebase. It is useful
> only as a scope/behaviour reference (idempotent like/unlike, flat comments,
> author-or-video-owner delete). Everything below is designed for the current
> architecture.

## 1. Decisions locked in

| Decision | Choice |
| --- | --- |
| Comment permissions | Author edits/deletes own comments; video owner may also delete comments on their clip. No admin moderation in MVP. |
| Like API style | Separate idempotent `POST …/like` and `DELETE …/like` (safe to retry), each returning `{ liked, likeCount }`. |
| Threading | Flat comments only. `Comment` has no `ParentId`; replies are out of scope. |
| Private / non-Ready clips | Owner may engage with own clips; everyone else gets `404` — identical to the existing `GetByIdAsync` rule in `VideoService`. No existence leak. |
| Comment size | Trim whitespace, 1–1000 chars after trim. |
| Ordering | Comments oldest-first (`CreatedAt`, then `Id`), paginated, "load more" appends. |

## 2. Current state (verified in code)

Backend — the schema already exists; only the feature layer is missing:

- `Clips.Domain/Models/Like.cs` — `Id`, `VideoId`, `UserId`, `CreatedAt`; unique index on
  `(VideoId, UserId)` in `Persistence/EntityMapping/LikeMapping.cs:14`.
- `Clips.Domain/Models/Comment.cs` — `Id`, `VideoId`, `UserId`, `Content`, `CreatedAt`,
  `UpdatedAt`. **No `CommentMapping`** exists; the snapshot infers required `text`
  `Content` and cascade FKs to `User`/`Video` by convention.
- `Videos` table already has denormalised `LikeCount` / `CommentCount`
  (`Models/Video.cs:32`) and both `Like` and `Comment` tables already exist in migrations
  (`initCreate` onwards) — **no new tables needed**.
- Nothing maintains the counters: `VideoService` only reads them
  (`Services/Video/VideoService.cs:919`), so today they are always `0` and the existing
  `most-liked` feed sort (`VideoSort.MostLiked`) is effectively dead.
- `VideoDetailsDto` / `VideoListItemDto` expose `LikeCount`/`CommentCount` but **no
  `LikedByMe`**, so a signed-in client cannot render the current like state.
- Visibility rule to reuse: `GetByIdAsync` (`VideoService.cs:64`) — owner always OK;
  non-owners only when `Status == Ready && Visibility == Public`; soft-deleted
  (`DeletedAt != null`) always `404`. Private detail is handled via the optional
  `ClaimTypes.NameIdentifier` claim (`VideoController.cs:89`).
- Patterns to mirror: `GamesController`/`IGameService` (thin controller →
  `ApiResponseGeneric<T>.ToActionResult()`, `ProducesResponseType`, DI in
  `Extensions/ApplicationServicesExtensions.cs:14`), `VideoSettings` page-size
  normalisation (`VideoService.cs:849`), `[LoggerMessage]` partials
  (`VideoService.cs:1099`), new log-event range needed in
  `Clips.Application/Logging/LogEvents.cs` (5000–5099 free).

Frontend — counts are display-only today:

- `VideoCardComponent` shows views + likes (`presentation/videos/components/video-card/video-card.component.ts:69`);
  comment count is not shown on cards.
- `VideoDetailPageComponent` (`.ts`/`.html`) has an action row (Copy link / Edit / Delete)
  and an `isOwner` computed — no like button, no comment section yet.
- `VideosFacade` (`application/videos/videos.facade.ts`) owns `detail`/`feed`/`mine`
  signal state with a `removeFromFeed` sync helper (`:150`) the engagement work should
  extend for counter sync. `AuthFacade.user()` gives the signed-in user id
  (`application/auth/auth.facade.ts:28`); `presentation/auth/auth-return-url.ts` provides
  `withReturnUrl`/`safeReturnUrl` for login redirects.
- Transport follows `core/providers.ts` ports: `VideoRepository` port →
  `HttpVideoRepository` → `ApiClient` (envelope-unwrapping, `infrastructure/http/api-client.ts`),
  contracts + mappers under `infrastructure/videos/`.

## 3. API contract (new)

All routes address videos by **Guid `publicId`** (current convention), not the int id
used by the stale branch. Responses use the standard envelope (`ApiResponseGeneric<T>`).

| Method | Route | Auth | Success | Errors |
| --- | --- | --- | --- | --- |
| `POST` | `/api/videos/{publicId}/like` | Bearer | `200` `{ liked: true, likeCount }` — idempotent | `401`, `404` not visible |
| `DELETE` | `/api/videos/{publicId}/like` | Bearer | `200` `{ liked: false, likeCount }` — idempotent | `401`, `404` not visible |
| `GET` | `/api/videos/{publicId}/comments?page&pageSize` | Optional | `200` `PagedResult<CommentDto>` oldest-first | `404` not visible |
| `POST` | `/api/videos/{publicId}/comments` | Bearer | `200` `CommentDto` (existing APIs return `200`, not `201`) | `400` validation, `401`, `404` |
| `PUT` | `/api/videos/{publicId}/comments/{commentId}` | Bearer, author | `200` `CommentDto` | `400`, `401`, `403` non-author, `404` |
| `DELETE` | `/api/videos/{publicId}/comments/{commentId}` | Bearer, author **or** video owner | `200` envelope, no body | `401`, `403`, `404` |

Changed existing payload:

- `VideoDetailsDto` gains `LikedByMe: bool` (computed from the optional claim;
  `false` for anonymous). `VideoListItemDto` is unchanged in MVP — cards show counts
  only, interaction happens on the detail page.

New DTOs (`Clips.Application/DTOs/Engagement/`, mirroring `DTOs/Game/`):

- `LikeResultDto { bool Liked; int LikeCount; }`
- `CommentDto { int Id; string Content; DateTime CreatedAt; DateTime? UpdatedAt; CommentAuthorDto Author; }`
  where `CommentAuthorDto { string UserId; string DisplayName; }` mirrors `VideoOwnerDto`.
- `CreateCommentDto` / `UpdateCommentDto { string Content; }` with
  `[Required]` + `[StringLength(1000, MinimumLength = 1)]`; the service additionally
  trims and re-validates (defence in depth, whitespace-only rejected).

## 4. Backend implementation steps

1. **Domain / persistence**
   - Add `Persistence/EntityMapping/CommentMapping.cs` mirroring `LikeMapping`:
     key, `Content` required with `HasMaxLength(1000)`, FKs to `User`/`Video` with
     cascade (matching current snapshot), index on `(VideoId, CreatedAt, Id)` for the
     paginated listing. Confirm `ApplicationDbContext` picks it up via
     `ApplyConfigurationsFromAssembly` (it does — assembly scan, `ApplicationDbContext.cs:18`).
   - Generate a migration (`AddCommentEngagementConstraints`) and check the snapshot
     diff is limited to `Comments`; run `dotnet ef database update`. In `Up()` also
     backfill counters defensively:
     `UPDATE "Videos" SET "LikeCount" = (SELECT COUNT(*) FROM "Likes" …), "CommentCount" = …`
     (tables are expected empty today, but this makes the migration safe on any data).
   - No `DbSet` additions to `ApplicationDbContext` — follow the existing convention
     (`_context.Set<Like>()` / `_context.Set<Comment>()`).

2. **Application layer**
   - `Interfaces/Video/IVideoEngagementService.cs` (single service for the video-scoped
     engagement aggregate, mirroring how `IVideoService` owns all video operations):
     `LikeAsync`, `UnlikeAsync`, `GetCommentsAsync`, `CreateCommentAsync`,
     `UpdateCommentAsync`, `DeleteCommentAsync` — all returning
     `ApiResponseGeneric<T>`/`ApiResponse`, taking `userId`/`currentUserId` + `Guid publicId`.
   - DTOs per §3. Reuse `DTOs/Common/PagedResult<T>` for comment pages.
   - Settings: add `MaxCommentLength = 1000`, `DefaultCommentPageSize = 20`,
     `MaxCommentPageSize = 50` to `Settings/VideoSettings.cs` (same pattern as feed
     paging; avoids a new config section). Document in `config.json.example` only if a
     `Video` section example is added there.

3. **Infrastructure service** — `Services/Video/VideoEngagementService.cs`
   - Private helper `ResolveVisibleVideoAsync(publicId, currentUserId, tracked)`:
     load by `PublicId` where `DeletedAt == null`; `404` if missing, or if not owner
     and (`Status != Ready` or `Visibility != Public`). This is the single gate for
     every endpoint (reads included) so private clips never leak via engagement routes.
   - Like: if no `Like` row for `(VideoId, UserId)` exists, insert one and
     `LikeCount++`, in **one** `SaveChangesAsync` (atomic). Catch the unique-index
     violation (`DbUpdateException`, Postgres `23505`) on the concurrent-insert race →
     treat as already-liked, reload count, return success (idempotency under races;
     InMemory tests can't exercise this — covered by integration tests).
   - Unlike: delete the row if present and `LikeCount = Math.Max(0, LikeCount - 1)`.
   - Comments list: `AsNoTracking`, `Include(User)`, order `CreatedAt` then `Id`,
     normalise `page`/`pageSize` exactly like `VideoService.cs:849`.
   - Create: trim → validate length → insert + `CommentCount++` in one save.
   - Edit: author-only (`403` otherwise), trim/validate, set `UpdatedAt = UtcNow`.
   - Delete: author **or** video owner (`403` otherwise); remove row +
     `CommentCount--` (floor 0) in one save. Hard delete (entity has no `DeletedAt`).
   - Log with new `LogEvents` 5000-range ids (e.g. `LikeAdded/Unliked`,
     `CommentCreated/Updated/Deleted`, `EngagementRejected`) via `[LoggerMessage]`
     partials in the `VideoService` style. Never log comment content.

4. **Video details**
   - `VideoDetailsDto.LikedByMe`; thread `currentUserId` into the private
     `BuildDetailsAsync` (private method — update its 4 call sites; owner flows pass
     the acting user). One `AnyAsync` on `Likes` per detail request.

5. **API host**
   - `Controllers/VideoEngagementController.cs`, `[Route("api/videos/{publicId:guid}")]`,
     actions per §3, `[Authorize]` on mutations only, optional-claim read for
     `GET …/comments`, `TryGetUserId`/`MissingUserId` copied from `VideoController`,
     `ProducesResponseType` + `.ToActionResult()` like `GamesController`.
   - Register `AddScoped<IVideoEngagementService, VideoEngagementService>()` in
     `Extensions/ApplicationServicesExtensions.cs`.

6. **Known counter-drift hazard (must handle or explicitly defer)**
   - Account deletion cascades `Likes`/`Comments` rows (snapshot `Cascade`) but nothing
     decrements `Video.LikeCount`/`CommentCount` → stale counts after a user deletes
     their account. Implementation step: inspect `AuthService` account deletion; either
     recompute affected counters there, or ship a reconciliation SQL statement/job and
     a test documenting current behaviour. Do not silently ship drift.
   - No `RowVersion` on `Video`: concurrent like/comment increments are last-write-wins
     on the counter column. Acceptable for MVP (unique index still protects like rows);
     note as follow-up.

## 5. Frontend implementation steps

Follow the existing layering (`presentation → application → domain`,
`infrastructure` implements ports). Extend the videos feature rather than creating a
parallel one, so counter state stays in one place.

1. **Domain** — `domain/videos/video-engagement.ts`:
   `VideoComment { id, content, createdAt: Date, updatedAt: Date | null, author: { userId, displayName } }`,
   inputs for create/update, `LikeResult { liked, likeCount }`.
   Add `likedByMe: boolean` to `VideoDetails` (`domain/videos/video-details.ts`).
2. **Application port** — extend `application/videos/ports/video.repository.ts`:
   `like(publicId)`, `unlike(publicId)`, `getComments(publicId, page, pageSize)`,
   `createComment`, `updateComment`, `deleteComment`.
3. **Infrastructure** — extend `infrastructure/videos/contracts/video.contracts.ts`
   (`LikeResultContract`, `CommentContract`, `CreateCommentRequestContract`) +
   `video.mapper.ts` (`toVideoComment`, date conversion like existing mappers) +
   `http-video.repository.ts` methods via `ApiClient`
   (`post`/`delete`/`put`/`get` on `/api/videos/${publicId}/…`).
   `core/providers.ts` needs **no change** (existing `VideoRepository` binding).
4. **Facade** — extend `VideosFacade`:
   - comment-page signal state for the open detail (items, page, loading, error,
     `hasMore` from `totalCount`), cleared in `clearDetail()` alongside detail/related;
   - `toggleLike()`: optimistic flip of `detail.likedByMe`/`likeCount`, rollback +
     rethrow on error (page shows toast/`FormAlert` like delete does);
   - create/edit/delete comment actions updating the page list **and** both counters;
   - counter sync helper next to `removeFromFeed` (`videos.facade.ts:150`): apply the
     new `likeCount`/`commentCount` to `detail`, `feed`, and `mine` items matching the
     `publicId`, so leaving and returning to the feed shows fresh counts.
5. **Presentation**
   - Detail page action row (`.html:88`, beside Copy link): like button using
     `favorite`/`favorite_border` icons, `aria-pressed`, formatted count, disabled
     while pending; anonymous click → `router.navigate(['/login'], { queryParams: withReturnUrl({}, '/videos/' + publicId) })`.
   - New standalone `OnPush` components under
     `presentation/videos/components/`:
     - `comment-section/` — composer (`textarea`, `maxlength=1000`, counter, trim-validate,
       disabled when anonymous with "Sign in to comment"), list, empty state,
       skeleton/error+retry mirroring the detail page placeholders, "Load more" button.
     - `comment-item/` — author initial avatar (pattern from `video-card.component.ts:85`),
       display name, `formatRelativeDate` + `formatDate` title (`video-format.ts`),
       "(edited)" marker when `updatedAt` differs, inline edit (author only),
       delete with inline confirm (author or video owner). Permission flags computed
       in the detail page from `AuthFacade.user()` vs `comment.author.userId` /
       `video.owner.userId` and passed as inputs.
   - `video-card`: add comment count next to views/likes
     (`video-card.component.ts:69`) — display only, no card-level like button in MVP.
   - Load comments from the detail page `load()` (`video-detail-page.component.ts:110`)
     after `loadDetail`/`loadRelated`; failures show the section error, not a page error.

## 6. Tests

Backend (`API/tests/Clips.UnitTests/Infrastructure/Services/VideoEngagementServiceTests.cs`,
using `TestDbContextFactory` + `TestData` like `VideoServiceTests.cs`):

- Like → count 1; double-like → still 1 (idempotent); unlike → 0; double-unlike → 0, no error.
- Non-owner on private / `PendingUpload` / soft-deleted video → `NotFound`, counters unchanged.
- Owner on own private clip → like + comment succeed.
- Comment create: whitespace-only → `Validation`; 1001 chars → `Validation`; trimmed content stored.
- Edit by non-author → `Forbidden`; delete by stranger → `Forbidden`; delete by video owner → OK + count decremented.
- Pagination: `page < 1` → 1, `pageSize` clamped to max; oldest-first with `Id` tiebreak.
- Counters never go below 0 on delete/unlike of unknown rows.
- Edit sets `UpdatedAt`; create leaves it `null`.

Integration (PostgreSQL Testcontainers, `Clips.IntegrationTests`):

- Unique `(VideoId, UserId)` violation surfaces (documents the race-handling path).
- Cascade: deleting a user removes their likes/comments (asserts the §4.6 drift hazard
  so the chosen mitigation is covered by a test).
- Migration applies cleanly on an empty DB (`PostgresConstraintTests`/`MigrationTests` style).

Frontend (Vitest, mirroring existing `*.spec.ts`):

- `video.mapper.spec` — `likedByMe` mapping; comment date conversion.
- `videos.facade.spec` — optimistic like + rollback on error; comment append on
  load-more without duplicates; counter sync into feed/mine summaries.
- Component specs — like button `aria-pressed`/disabled/anonymous-redirect;
  composer rejects empty/whitespace; edit/delete affordances shown only for
  author (edit) and author-or-owner (delete).

Run: `dotnet build API/Clips.sln`,
`dotnet test --solution API/Clips.sln --filter-not-trait "Category=Integration"`,
full `dotnet test API/Clips.sln` (Docker) for integration,
`npm test -- --watch=false`, `npm run lint`, `npm run build` in `Angular/`.

## 7. Delivery order on this branch

1. Backend: mapping/migration → DTOs + `VideoSettings` → service → controller → DI →
   `LikedByMe` in details → unit + integration tests.
2. Frontend plumbing: domain models → repository port/impl + contracts/mappers →
   facade state/actions → specs.
3. Frontend UI: like button → comment section/item → card comment count → specs.
4. Docs: add the §3 routes to the README API tables (`README.md` Videos section) and
   note counters/`LikedByMe` under Data Model; update the stale sentence
   "…supporting social entities" (`README.md:429`) if it still reads as unimplemented.

Manual verification matrix: two users + one published clip; anonymous read; like spam
(double-click, two tabs); unlike when not liked; comment CRUD as author / video owner /
stranger; private clip as owner vs stranger (expect `404`); flip clip public↔private
mid-session; delete account and check affected clips' counts; feed `most-liked` sort
now actually reorders.

## 8. Out of scope (follow-ups)

Threaded replies (`ParentId`), likes on comments, notifications on like/comment
(`Notification` entity exists but is unused here), admin moderation/reporting,
dislike, pinning, profanity filtering, real-time updates, "liked videos" library page,
per-card like buttons, migration from stored counters to computed counts.

## 9. Acceptance criteria

- [ ] Signed-in user can like/unlike any visible clip exactly once; counts on detail,
      cards, and `most-liked` sort agree.
- [ ] Anonymous users see counts + comments, `likedByMe: false`, and are prompted to
      sign in to engage.
- [ ] Comments can be created/edited (author) and deleted (author or video owner)
      with validation (trim, 1–1000) enforced server-side.
- [ ] Private/non-Ready/deleted clips return `404` from every engagement route for
      non-owners.
- [ ] Counter behaviour after account deletion is handled or explicitly tested/documented.
- [ ] New tests pass (unit + integration + Vitest); `dotnet build`, `npm run lint`,
      `npm run build` clean; README API table updated.
