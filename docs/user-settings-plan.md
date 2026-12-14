# Plan: User Settings (`usersettings` branch)

> Status: implemented on this branch. Branch created from current `main` (`c0147b1`,
> which includes the merged likes & comments work).
>
> Local `Env` files (`.env.postgres`, `.env.minio`, `config.json`) are gitignored
> dev secrets and are intentionally not part of this work.

## 1. Decisions locked in

| Decision | Choice |
| --- | --- |
| MVP scope | **Profile + security**: display name, bio, avatar, change password, active sessions, delete-account UI. No email change, no public profile page. |
| Email change | Deferred. Email is shown read-only in settings; the existing forgot-password flow remains the only email-touching path. |
| Avatar transport | Multipart upload through the API via the existing `AvatarService` (≤5 MB), mirroring the game-cover flow — not presigned direct-to-S3. |
| Sessions | List active devices/sessions and revoke individually; reuse the existing `POST /api/auth/logout-all` for "sign out everywhere". |

## 2. Current state (verified in code)

Backend — the pieces exist individually; nothing exposes them as settings:

- `User` already has `DisplayName` (required, max 50), `Bio` (max 500, nullable), and
  `AvatarKey` (max 512) — `Clips.Domain/Models/User.cs:7`,
  `Persistence/EntityMapping/UserMapping.cs:13`. **No migration is needed.**
- `IAvatarService` / `AvatarService` (`Infrastructure/Services/Storage/AvatarService.cs`)
  is fully implemented and unit-tested (validate jpg/jpeg/png/webp ≤5 MB per
  `ImageSettings`, store under `avatars/`, replace + delete old object, presigned URL
  on read) — but **no controller endpoint calls it**. It throws `ArgumentException` /
  `InvalidOperationException`, so a new service must translate those into envelope
  errors instead of leaking 500s.
- `IUserService` is an **empty stub interface** (`Application/Interfaces/IUserService.cs:5`)
  — the natural home for the new user service.
- Password change: none. Identity is configured with `RequiredLength = 6`,
  `RequireDigit = false` (`Clips.Api/Extensions/AuthenticationExtensions.cs:88`);
  `UserManager.ChangePasswordAsync` is the obvious primitive. The existing password
  flow is code-based reset (`PasswordService`), separate from this.
- Sessions: `RefreshToken` rows already store `DeviceId`, `DeviceName`, `DeviceType`,
  `CreatedAtUtc`, `LastUsedAtUtc`, `ExpiresAtUtc`, `RevokedAtUtc`
  (`Clips.Domain/Models/RefreshToken.cs`). `IRefreshTokenService` already offers
  `RevokeAsync(userId, deviceId)` and `RevokeAllAsync(userId)`; there is **no list
  operation**. Token rotation revokes the previous row for the same device, so there
  is normally one active row per device. Max-active-devices is enforced on login
  (`RefreshTokenService.cs:51`).
- JWTs carry `device_id` when minted with a device (`Services/JwtService.cs:62`) and
  always carry display name (`ClaimTypes.Name`, `:57`), but **no picture claim** —
  even though the frontend already parses `picture`/`profileImageUrl` claims and
  `LoginResponseDto` includes `ProfileImageUrl`. Presigned avatar URLs expire
  (default 120 min), so they must not be baked into long-lived claims.
- Existing endpoints to reuse as-is: `DELETE /api/auth/account` (password-confirmed
  deletion, with engagement-counter reconciliation added in the likes&comments work)
  and `POST /api/auth/logout-all`.
- Patterns to mirror: thin controller + `ApiResponseGeneric<T>.ToActionResult()`
  (`GamesController`, `VideoEngagementController`), `TryGetUserId` extraction,
  multipart `IFormFile` handling with pre-validation (`GamesController.UpdateCover`),
  `[LoggerMessage]` partials, new log-event range **6000–6099** in
  `Clips.Application/Logging/LogEvents.cs` (update `LogEventsTests` grouping).

Frontend — identity plumbing exists; there is no settings/profile surface at all:

- No settings/profile route or page (`app.routes.ts` has feed/upload/manage/games/
  admin/auth/about only). The app shell shows an initial-letter chip + display name
  and a Sign out button (`app-shell.component.html:112`) — no avatar image, no link
  to any account page.
- `AuthUser` (`domain/auth/auth-user.ts`) is rebuilt **only** from JWT claims on
  login/refresh (`AuthFacade.acceptTokens`, `jwt-claims.mapper.ts`): display name
  refreshes within 15 min via the name claim, but `profileImageUrl` is lost on every
  refresh because the token has no picture claim. `AuthSessionStore` has no
  partial-update method.
- `AuthRepository`/`AuthFacade` already implement `deleteAccount(password)` end to
  end — just no UI calls it. There is no `logoutAll` in the frontend port even though
  the API endpoint exists.
- Multipart precedent: `HttpGameRepository.updateCover` uses `ApiClient.putForm`
  (`infrastructure/http/api-client.ts:33`); client-side file validation precedent:
  `presentation/games/pages/admin-games-page/cover-file.validation.ts` (+ spec).
- Browser device identity is stable (`localStorage` `clips.device.id`,
  `browser-device.identity.ts:4`), consistent with the backend `device_id` claim.

## 3. API contract (new)

All routes require `[Authorize]` and address the **current** user — no user-id in the
path. Responses use the standard envelope.

| Method | Route | Success | Errors |
| --- | --- | --- | --- |
| `GET` | `/api/users/me` | `200` `CurrentUserProfileDto` | `401` |
| `PUT` | `/api/users/me` | `200` updated `CurrentUserProfileDto` | `400` validation, `401` |
| `PUT` | `/api/users/me/avatar` (multipart, field `avatar`) | `200` updated `CurrentUserProfileDto` | `400` empty/oversize/type, `401` |
| `DELETE` | `/api/users/me/avatar` | `200` updated profile (idempotent) | `401` |
| `POST` | `/api/users/me/change-password` | `200` envelope; other sessions revoked | `400` wrong current password / policy, `401` |
| `GET` | `/api/users/me/sessions` | `200` `IReadOnlyList<UserSessionDto>` (active devices, latest first) | `401` |
| `DELETE` | `/api/users/me/sessions/{deviceId}` | `200` envelope (idempotent revoke) | `401` |

Unchanged, reused from auth: `DELETE /api/auth/account` (danger zone) and
`POST /api/auth/logout-all` (sign out everywhere).

New DTOs (`Clips.Application/DTOs/Users/`, mirroring `DTOs/Game/` and
`LoginResponseDto` naming):

- `CurrentUserProfileDto { string UserId; string DisplayName; string Email;
  string? Bio; string? ProfileImageUrl; DateTime CreatedAt; IReadOnlyList<string> Roles; }`
  — `ProfileImageUrl` is a fresh presigned URL, and `null` (not
  `ImageSettings.DefaultAvatarUrl`) when the user has no avatar, so the client never
  renders a dead default path.
- `UpdateUserProfileDto { string DisplayName; string? Bio; }` —
  `[Required][StringLength(50, MinimumLength = 1)]` / `[StringLength(500)]`;
  service trims, whitespace-only display name rejected, empty/whitespace bio → `null`.
  Display names are **not** unique (no unique index today; they are labels, not handles).
- `ChangePasswordDto { string CurrentPassword; string NewPassword; }` — both
  `[Required]`; length/policy enforced by Identity and surfaced from its error list.
- `UserSessionDto { string DeviceId; string? DeviceName; string? DeviceType;
  DateTime CreatedAtUtc; DateTime LastUsedAtUtc; DateTime ExpiresAtUtc; bool IsCurrent; }`
  — `IsCurrent` compares against the `device_id` claim of the calling token.

## 4. Backend implementation steps

1. **Precondition check (step 0):** confirm the `device_id` claim is present on
   tokens from both login and refresh (`JwtService.GenerateAccessTokenAsync`
   callers). `IsCurrent` and change-password session handling depend on it; if the
   refresh path drops it, thread the device id through rotation first.
2. **Application layer**
   - Fill in `Interfaces/IUserService.cs` (existing stub):
     `GetProfileAsync`, `UpdateProfileAsync`, `UploadAvatarAsync`,
     `DeleteAvatarAsync`, `ChangePasswordAsync`, `GetSessionsAsync`,
     `RevokeSessionAsync` — all `ApiResponseGeneric<T>`/`ApiResponse` style, `userId`
     first, mirroring `IGameService`.
   - DTOs per §3 under `DTOs/Users/`.
   - `LogEvents`: add 6000-range ids (`ProfileUpdated` 6001, `AvatarUpdated` 6002,
     `AvatarRemoved` 6003, `PasswordChanged` 6004, `SessionRevoked` 6005,
     `AccountSettingsRejected` 6006) and extend `LogEventsTests` (new group +
     range assertion; `(5000, 5099)` engagement range already exists).
3. **Infrastructure service** — `Services/User/UserService.cs` (`partial`, deps:
   `ApplicationDbContext`, `UserManager<User>`, `IAvatarService`,
   `IRefreshTokenService`, `ILogger<UserService>`):
   - `GetProfileAsync`: load user (`404` if missing — deleted mid-session), map via
     `IAvatarService.GetAvatarUrlAsync` only when `AvatarKey` is set; roles via
     `UserManager.GetRolesAsync`.
   - `UpdateProfileAsync`: trim/validate (reuse a `TryNormalize*` helper in the
     `VideoService`/`GameService` style), `UserManager.UpdateAsync`, map Identity
     failures to `Validation` with joined descriptions. No other-session effects.
   - `UploadAvatarAsync`: pre-check empty file in the controller (as
     `GamesController.UpdateCover` does), then call `IAvatarService.UploadAvatarAsync`
     inside try/catch translating `ArgumentException` → `Validation`,
     `InvalidOperationException` (user gone) → `NotFound`; return refreshed profile.
     Old-object cleanup is already handled inside `AvatarService`.
   - `DeleteAvatarAsync`: delegate to `IAvatarService.DeleteAvatarAsync` with the
     same translation; idempotent when no avatar exists. Return refreshed profile.
   - `ChangePasswordAsync`: `UserManager.ChangePasswordAsync(user, current, new)`;
     on failure return `Validation` (wrong current password and policy errors are
     indistinguishable to the client by design — generic message, details logged
     without password material). On success revoke every **other** active refresh
     token (all devices `!= device_id` claim; if the claim is absent, revoke all and
     let the client re-login — see step 0). Note: already-issued access tokens stay
     valid until expiry (≤15 min, stateless JWT) — documented limitation.
   - `GetSessionsAsync(currentDeviceId)`: query active tokens
     (`RevokedAtUtc == null && ExpiresAtUtc > now`), group by `DeviceId` (take the
     row with the latest `LastUsedAtUtc` per device; normally exactly one active row
     per device after rotation), order by `LastUsedAtUtc` desc, flag `IsCurrent`.
   - `RevokeSessionAsync`: delegate to `IRefreshTokenService.RevokeAsync`; unknown
     device → still `200` (idempotent, consistent with unlike/delete semantics).
   - `[LoggerMessage]` partials in the established style; never log file contents,
     passwords, or presigned URLs.
4. **API host** — `Controllers/UsersController.cs`,
   `[Route("api/users/me")]`, `[Authorize]` at class level, actions per §3,
   `TryGetUserId`/`MissingUserId` copied from `VideoEngagementController`,
   `currentDeviceId = User.FindFirstValue("device_id")` for sessions/change-password.
   Register `AddScoped<IUserService, UserService>()` in
   `Extensions/ApplicationServicesExtensions.cs`.
5. **No migration, no config changes.** Column lengths already match DTO limits;
   avatar limits already live in `ImageSettings` (validated at startup in
   `StorageExtensions`). Account deletion and logout-all stay in `AuthController`.

## 5. Frontend implementation steps

Follow the established layering (`presentation → application → domain`,
`infrastructure` implements ports; register bindings in `core/providers.ts`).

1. **Domain** — `domain/users/user-profile.ts`:
   `UserProfile { userId, displayName, email, bio: string | null,
   profileImageUrl: string | null, createdAt: Date, roles }`,
   `UpdateProfileInput`, `ChangePasswordInput`, and
   `domain/users/user-session.ts`: `UserSession { deviceId, deviceName, deviceType,
   createdAtUtc, lastUsedAtUtc, expiresAtUtc, isCurrent }`.
2. **Session freshness (auth feature)**
   - `AuthSessionStore.updateUser(patch: Partial<AuthUser>)` merging into the
     current session user.
   - `AuthFacade.applyProfileUpdate(profile: UserProfile)` → updates
     `displayName`/`profileImageUrl` in the store (shell + cards react instantly;
     JWT name claim would lag up to 15 min otherwise).
   - `AuthFacade.acceptTokens` merge fix: when re-parsing a refreshed token,
     preserve the previous user's `profileImageUrl` (claims have no picture claim;
     presigned URLs must not be embedded in JWTs).
   - `AuthRepository.logoutAll()` + `HttpAuthRepository` implementation +
     `AuthFacade.logoutAll()` (call API, then `clearSession()` — revoke-all also
     kills the current session server-side).
3. **Users feature (application/infrastructure)**
   - Port `application/users/ports/user.repository.ts`:
     `getProfile`, `updateProfile`, `uploadAvatar(file)`, `deleteAvatar`,
     `changePassword`, `getSessions`, `revokeSession(deviceId)`.
   - `UsersFacade` (`application/users/users.facade.ts`, root singleton like
     `VideosFacade`): `profile`/`profileLoading`/`profileError` and
     `sessions`/`sessionsLoading`/`sessionsError` signal state; actions update the
     profile, apply it to `AuthFacade`, manage the session list (revoke removes the
     row locally), and `revokeAllSessions()` delegating to `AuthFacade.logoutAll()`.
   - `infrastructure/users/`: `contracts/user.contracts.ts`,
     `user.mapper.ts` (date conversion; `email` read-only passthrough),
     `http-user.repository.ts` using `ApiClient`
     (`putForm` with `FormData` field `avatar` for upload, as in
     `HttpGameRepository.updateCover`). Bind `{ provide: UserRepository, useClass: HttpUserRepository }`
     in `core/providers.ts`.
4. **Presentation** — lazy route in `app.routes.ts`:
   `path: 'settings', canActivate: [authGuard], loadComponent: SettingsPageComponent`
   (title "Account settings"), implemented as standalone `OnPush` components under
   `presentation/settings/`:
   - `pages/settings-page/` — loads profile + sessions on init (void-load pattern
     from the edit page), renders the four sections below with per-section error
     isolation, skeleton while loading.
   - `components/profile-settings/` — avatar preview (`<img>` when
     `profileImageUrl`, initial-letter fallback on null/error) with upload
     (`<input type=file accept="image/jpeg,image/png,image/webp">`) and remove
     buttons; reactive form for display name (required, ≤50, trimmed on submit) and
     bio (≤500, counter, empty → `null`); read-only email display.
     Client-side file validation in `avatar-file.validation.ts` mirroring
     `cover-file.validation.ts` (type + ≤5 MB, fast feedback; API stays authoritative).
   - `components/security-settings/` — change-password reactive form
     (current / new / confirm; new ≥6 to match Identity policy, confirm-match
     validator), success note that other sessions were signed out.
   - `components/sessions-settings/` — device list (icon by `deviceType`:
     desktop/phone/tablet, name, `formatRelativeDate(lastUsed)`, "This device"
     badge, expires date), Revoke button on non-current rows, and a confirmed
     "Sign out everywhere" action that clears the local session and navigates to
     `/auth/login`.
   - `components/danger-zone/` — delete-account block: password field + two-step
     confirm, calls the existing `AuthFacade.deleteAccount(password)`, then
     navigates to `/`. Uses `FormAlertComponent`/`ToastService` like other pages.
5. **App shell** — make the user chip a `routerLink="/settings"` link, render the
   avatar image when `profileImageUrl` is present (initial fallback otherwise,
   including `<img>` error), and add a "Settings" nav item for authenticated users
   (the existing responsive `<ul>` covers mobile). No other layout changes.

## 6. Tests

Backend (`Clips.UnitTests/Infrastructure/Services/UserServiceTests.cs`, harness =
`TestDbContextFactory` + `TestUserManagerFactory` for a real `UserManager<User>` +
substituted `IAvatarService`/`IRefreshTokenService`, patterns from
`AvatarServiceTests`/`AuthServiceTests`):

- Get profile: maps fields, presigned URL only when avatar set, `404` unknown user.
- Update profile: trims display name/bio, whitespace-only name → `Validation`,
  51-char name / 501-char bio → `Validation`, empty bio stored as `null`, persists.
- Avatar upload: success returns refreshed profile; `ArgumentException` from
  `IAvatarService` → `Validation` (oversize/type messages preserved);
  `InvalidOperationException` → `NotFound`; no secret/URL in logs.
- Delete avatar: idempotent when none set; returns profile with `null` image.
- Change password: wrong current → `Validation`; policy failure (too short) →
  `Validation`; success revokes other devices' tokens but keeps the current device.
- Sessions: lists one row per active device, latest-used first, `IsCurrent` only
  for the calling device; revoked/expired rows excluded.
- Revoke session: known device revoked; unknown device still succeeds (idempotent).

Integration (`Clips.IntegrationTests/Services/UserServiceIntegrationTests.cs`,
PostgreSQL Testcontainers, `RefreshTokenServiceIntegrationTests` style):

- Profile update persists across contexts; avatar key set through the (substituted
  storage) path round-trips.
- Sessions list/revoke against real `RefreshToken` rows; revoke-all via the
  existing auth endpoint still clears every row.

Frontend (Vitest):

- `user.mapper.spec` — profile/session mapping incl. date parsing and `null` bio/avatar.
- `users.facade.spec` (fake `UserRepository` + fake `AuthFacade`) — profile load,
  update applies to auth user, avatar upload/remove refresh profile, session revoke
  removes the row, revoke-all clears auth session.
- `auth.facade.spec` additions — `updateCurrentUser` patches the store;
  refresh `acceptTokens` preserves previous `profileImageUrl`; `logoutAll` clears
  the local session even when the API call fails after revocation... (match
  `logout()` best-effort semantics).
- `avatar-file.validation.spec` — type/size accept-reject mirroring the cover validator spec.
- Component specs — profile form trims and refuses whitespace-only names; security
  form confirm-mismatch blocks submit; sessions list hides Revoke on the current
  device and shows the badge.

Run: `dotnet build API/Clips.sln`,
`dotnet test --solution API/Clips.sln --filter-not-trait "Category=Integration"`,
full `dotnet test API/Clips.sln` (Docker) for integration,
`npm test -- --watch=false`, `npm run lint`, `npm run build` in `Angular/`.

## 7. Delivery order on this branch

1. Backend: DTOs + `IUserService` → `UserService` → `UsersController` → DI →
   log events → unit + integration tests.
2. Frontend plumbing: domain models → auth store/facade updates → users port/
   facade/repository/mappers → specs.
3. Frontend UI: route + settings page sections → app-shell link/avatar → specs.
4. Docs: add the `/api/users/me` routes to the README (new "Users" subsection +
   settings-page note), update plan status here.

Manual verification matrix: edit name/bio (shell chip updates immediately, survives
token refresh); upload each allowed type + an oversize and a `.gif` (rejected);
remove avatar; change password (wrong current, too short, success → other browser
session signed out on next refresh, current session keeps working); sessions list
from two browsers (correct current badge, revoke the other, sign out everywhere);
delete account from settings (lands on home, signed out).

## 8. Out of scope (follow-ups)

Email change (OTP-to-new-address flow), public profile page (`/users/{id}` +
avatar in video/comment owner payloads), unique usernames/handles, presigned
avatar uploads or cropping, password-policy hardening (currently length ≥6, no
digit — independent decision), 2FA/passkeys, notification or preference storage
(no settings entity exists), propagating avatars into feed/comment author chips.

## 9. Acceptance criteria

- [ ] Signed-in user can view/update display name and bio and upload/remove an
      avatar; the new name/avatar appear in the shell immediately and survive
      token refresh.
- [ ] Avatar validation (type, ≤5 MB) enforced server-side; API errors surface as
      envelope `400`s, never 500s.
- [ ] Change password rejects a wrong current password, enforces Identity policy,
      and revokes all other sessions while keeping the current one.
- [ ] Sessions list shows active devices with the current one flagged; revoke-one
      and sign-out-everywhere work; revoked devices fail their next refresh.
- [ ] Delete-account UI works against the existing endpoint (password-confirmed,
      engagement counters already reconciled by the backend).
- [ ] Email is display-only. No schema migration. New tests pass (unit +
      integration + Vitest); builds and lint clean; README updated.
