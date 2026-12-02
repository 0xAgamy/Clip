# Clips Angular Architecture

Status: Proposed  
Date: 2026-12-02  
Applies to: `Angular/` (Angular 22.2)

## 1. Purpose

The Angular client must be a clean-architecture counterpart to the API:

- `Clips.Domain` is the center.
- `Clips.Application` defines use cases and contracts.
- `Clips.Infrastructure` implements external concerns.
- `Clips.Api` is the delivery mechanism.

The frontend mirrors that dependency direction. The goal is not to copy C# folder names, but to preserve the same rule: **source dependencies point inward**.

## 2. Architectural drivers

- Replace the stale `/api/Account/*` and `/api/Video` client.
- Use `PublicId` (GUID) for video identity and numeric IDs only for games.
- Unwrap `ApiResponseGeneric<T>` / `ApiResponse` in one place.
- Keep video and thumbnail bytes off the API: upload directly to S3/MinIO using presigned POST tickets.
- Support access/refresh token rotation, including single-flight refresh.
- Keep the existing Tailwind visual language.
- Migrate incrementally; do not keep two auth or video implementations alive at once.

## 3. Layer model

### 3.1 Backend-to-frontend mapping

| Backend layer | Angular layer | Responsibility | May depend on |
|---|---|---|---|
| `Clips.Domain` | `src/app/domain` | Entities, value types, enums, pure business rules | Nothing app-specific |
| `Clips.Application` | `src/app/application` | Use-case facades, ports, application state | `domain` |
| `Clips.Infrastructure` | `src/app/infrastructure` | HTTP repositories, contract DTOs, mappers, token/device storage, S3 uploader | `application`, `domain` |
| `Clips.Api` | `src/app/presentation` | Pages, components, forms, routes, layout | `application`, `domain`, `shared` |
| `Program.cs` / DI wiring | `src/app/core` | Bootstrap, providers, interceptors, guards, global notifications | All layers |
| Shared kernel | `src/app/shared` | Dumb UI, directives, pipes | Angular only |

### 3.2 Dependency rule

```text
presentation ───────► application ───────► domain
      │                    ▲
      │                    │ implements ports
      └────► core ─────────┤
                │          │
                └──► infrastructure
```

- `domain` knows nothing about Angular, HTTP, routing, or storage.
- `application` defines ports. It must not import HTTP, routing, or UI code.
- `infrastructure` implements those ports and depends inward on `application`.
- `presentation` calls facades, never repositories or `HttpClient`.
- `core` is the composition root and framework glue. It is the only place that wires infrastructure to application ports.
- `shared` contains no feature or layer imports.

### 3.3 Allowed imports

| Layer | Allowed | Forbidden |
|---|---|---|
| `domain` | Plain TypeScript | `@angular/*`, all app layers |
| `application` | `domain`, `@angular/core` (DI/signals only) | `@angular/common/http`, `@angular/router`, `@angular/forms`, `infrastructure`, `presentation`, `core`, `shared` |
| `infrastructure` | `domain`, `application`, `@angular/common/http`, `@angular/core` (DI) | `presentation`, `core`, feature UI |
| `presentation` | `domain`, `application`, `shared`, `core` guards/notifications | `infrastructure` |
| `core` | All layers, but only for wiring/guards/interceptors | Feature pages/components |
| `shared` | `@angular/common`, `@angular/core` | `domain`, `application`, `infrastructure`, `presentation`, `core` |

`core` is allowed to know everything because it is the composition root, but it must not become a second feature layer.

## 4. Target folder structure

```text
Angular/src/app/
├── core/
│   ├── auth/
│   │   ├── auth.guard.ts
│   │   ├── admin.guard.ts
│   │   └── guest.guard.ts
│   ├── http/
│   │   ├── auth.interceptor.ts
│   │   └── refresh-token.interceptor.ts
│   ├── notifications/
│   │   └── notification.service.ts
│   └── providers.ts
├── domain/
│   ├── auth/
│   │   ├── auth-session.ts
│   │   ├── auth-user.ts
│   │   └── role.ts
│   ├── common/
│   │   └── paged-result.ts
│   ├── games/
│   │   └── game.ts
│   └── videos/
│       ├── video-summary.ts
│       ├── video-details.ts
│       ├── video-query.ts
│       ├── video-upload.ts
│       └── video-enums.ts
├── application/
│   ├── common/
│   │   ├── api-base-url.token.ts
│   │   └── api-error.ts
│   ├── auth/
│   │   ├── ports/
│   │   │   ├── auth.repository.ts
│   │   │   ├── auth-token-storage.ts
│   │   │   └── device-identity.ts
│   │   ├── auth-session.store.ts
│   │   └── auth.facade.ts
│   ├── games/
│   │   ├── ports/game.repository.ts
│   │   └── games.facade.ts
│   └── videos/
│       ├── ports/
│       │   ├── video.repository.ts
│       │   └── media-uploader.ts
│       ├── videos.facade.ts
│       ├── video-upload.policy.ts
│       └── video-upload.service.ts
├── infrastructure/
│   ├── http/
│   │   ├── api-client.ts
│   │   ├── api-envelope.ts
│   │   └── api-error.mapper.ts
│   ├── auth/
│   │   ├── contracts/auth.contracts.ts
│   │   ├── auth.mapper.ts
│   │   ├── jwt-claims.mapper.ts
│   │   ├── http-auth.repository.ts
│   │   ├── local-auth-token.storage.ts
│   │   └── browser-device.identity.ts
│   ├── games/
│   │   ├── contracts/game.contracts.ts
│   │   ├── game.mapper.ts
│   │   └── http-game.repository.ts
│   └── videos/
│       ├── contracts/video.contracts.ts
│       ├── video.mapper.ts
│       ├── http-video.repository.ts
│       └── s3-media-uploader.ts
├── presentation/
│   ├── layout/
│   │   └── app-shell/
│   ├── auth/
│   │   ├── auth.routes.ts
│   │   └── pages/
│   ├── games/
│   │   ├── games.routes.ts
│   │   └── pages/
│   ├── videos/
│   │   ├── videos.routes.ts
│   │   ├── pages/
│   │   └── components/
│   ├── home/
│   ├── about/
│   └── not-found/
├── shared/
│   ├── ui/
│   ├── directives/
│   └── pipes/
├── app.component.ts
├── app.config.ts
└── app.routes.ts
```

A feature slice is repeated at each layer:

```text
application/videos/
  ports/video.repository.ts
  ports/media-uploader.ts
  videos.facade.ts

infrastructure/videos/
  contracts/video.contracts.ts
  video.mapper.ts
  http-video.repository.ts
  s3-media-uploader.ts

presentation/videos/
  videos.routes.ts
  pages/feed-page/
  pages/video-detail-page/
  pages/upload-page/
  pages/manage-page/
  pages/edit-video-page/
  components/video-card/
  components/video-player/
```

## 5. Feature slices and routes

| Route | Feature | Guard | Notes |
|---|---|---|---|
| `/` | videos | Public | Feed using `GET /api/videos` |
| `/videos/:publicId` | videos | Public | Details using `GET /api/videos/{publicId}` |
| `/upload` | videos | `authGuard` | Presigned upload flow |
| `/manage` | videos | `authGuard` | Current user's videos |
| `/videos/:publicId/edit` | videos | `authGuard` | Owner check is enforced by the API |
| `/games` | games | Public | Game catalog |
| `/admin/games` | games | `adminGuard` | `ADMIN` only |
| `/auth/login` | auth | `guestGuard` | Login |
| `/auth/register` | auth | `guestGuard` | Registration |
| `/auth/verify-email` | auth | Public | OTP verification |
| `/auth/forgot-password` | auth | Public | Request reset code |
| `/auth/reset-password` | auth | Public | Reset password |
| `/about` | shell | Public | Existing about page |
| `**` | shell | Public | Not found |

The old auth modal is replaced by auth routes so deep links, refresh, and `returnUrl` work correctly.

`app.routes.ts` should lazy-load each feature and keep the shell as the parent route:

```ts
export const routes: Routes = [
  {
    path: '',
    component: AppShellComponent,
    children: [
      {
        path: '',
        loadComponent: () =>
          import('./presentation/videos/pages/feed-page/feed-page.component')
            .then((m) => m.FeedPageComponent),
      },
      {
        path: 'videos',
        loadChildren: () =>
          import('./presentation/videos/videos.routes').then((m) => m.VIDEO_ROUTES),
      },
      {
        path: 'games',
        loadChildren: () =>
          import('./presentation/games/games.routes').then((m) => m.GAME_ROUTES),
      },
      {
        path: 'auth',
        loadChildren: () =>
          import('./presentation/auth/auth.routes').then((m) => m.AUTH_ROUTES),
      },
      { path: 'about', loadComponent: /* ... */ },
      { path: '**', loadComponent: /* ... */ },
    ],
  },
];
```

## 6. API boundary

### 6.1 One envelope, one unwrap point

The API always returns:

```ts
interface ApiEnvelope<T> {
  data: T | null;
  success: boolean;
  message: string;
  errors: Record<string, string[]> | null;
}
```

`ApiErrorType` is `[JsonIgnore]` on the server, so the frontend must derive the error kind from the HTTP status.

`ApiClient` is the only code that knows about the envelope. Components and facades never see `{ success, message, data }`.

`API_BASE_URL` is an `InjectionToken` in `application/common`, so `infrastructure` can import it without depending on `core`. `core/providers.ts` supplies it from the Angular environment.

```ts
@Injectable({ providedIn: 'root' })
export class ApiClient {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = inject(API_BASE_URL);

  get<T>(path: string, params?: QueryParams): Promise<T> {
    return this.request(() =>
      this.http.get<ApiEnvelope<T>>(this.url(path), { params: toHttpParams(params) }),
    );
  }

  post<T>(path: string, body: unknown): Promise<T> {
    return this.request(() =>
      this.http.post<ApiEnvelope<T>>(this.url(path), body),
    );
  }

  put<T>(path: string, body: unknown): Promise<T> {
    return this.request(() =>
      this.http.put<ApiEnvelope<T>>(this.url(path), body),
    );
  }

  async delete(path: string): Promise<void> {
    await this.request(() =>
      this.http.delete<ApiEnvelope<unknown>>(this.url(path)),
    );
  }

  private async request<T>(
    factory: () => Observable<ApiEnvelope<T>>,
  ): Promise<T> {
    try {
      return this.unwrap(await firstValueFrom(factory()));
    } catch (error) {
      throw toApiError(error);
    }
  }

  private unwrap<T>(envelope: ApiEnvelope<T>): T {
    if (!envelope.success) {
      throw new ApiError(200, envelope.message, envelope.errors ?? {});
    }
    return envelope.data as T;
  }
}
```

`ApiError` is an application-level type:

```ts
export type ApiErrorKind =
  | 'validation'
  | 'unauthorized'
  | 'forbidden'
  | 'not-found'
  | 'conflict'
  | 'rate-limit'
  | 'network'
  | 'server'
  | 'unknown';

export class ApiError extends Error {
  constructor(
    readonly status: number,
    message: string,
    readonly fieldErrors: Readonly<Record<string, readonly string[]>> = {},
  ) {
    super(message);
    this.name = 'ApiError';
  }

  get kind(): ApiErrorKind {
    // derive from status: 400 -> validation, 401 -> unauthorized, etc.
  }
}
```

`api-error.mapper.ts` converts `HttpErrorResponse` and the API envelope into `ApiError`. A network failure (`status === 0`) maps to `network`; an unparsable error body maps to `server`. It returns an existing `ApiError` unchanged so the envelope-failure path is not wrapped twice.

### 6.2 Contracts and mappers

Transport contracts live in `infrastructure/<feature>/contracts/`. They mirror the .NET DTOs exactly, including camelCase names, GUID strings, ISO date strings, and numeric enums.

Domain models live in `domain/<feature>/`. They use types that are safe for the UI:

```ts
export type VideoStatus = 'pending-upload' | 'processing' | 'ready' | 'failed';
export type VideoVisibility = 'public' | 'private';

export interface VideoSummary {
  publicId: string;
  title: string;
  thumbnailUrl: string;
  durationSeconds: number;
  viewCount: number;
  likeCount: number;
  commentCount: number;
  createdAt: Date;
  ownerDisplayName: string;
}
```

Mappers are pure functions:

```ts
export function toVideoSummary(contract: VideoListItemContract): VideoSummary {
  return {
    publicId: contract.publicId,
    title: contract.title,
    thumbnailUrl: contract.thumbnailUrl,
    durationSeconds: contract.durationSeconds,
    viewCount: contract.viewCount,
    likeCount: contract.likeCount,
    commentCount: contract.commentCount,
    createdAt: new Date(contract.createdAt),
    ownerDisplayName: contract.ownerDisplayName,
  };
}
```

Rules:

- API DTOs never leak into a component.
- Numeric .NET enums are mapped to string unions at the boundary.
- Dates are converted to `Date` in mappers.
- `PublicId` remains a string in transport and domain. Never convert it to a number.
- Games keep numeric IDs because the backend uses `int` for games.

### 6.3 Current numeric enums

The API does not configure `JsonStringEnumConverter`, so requests and responses use numbers:

```ts
// VideoStatus
0 = PendingUpload
1 = Processing
2 = Ready
3 = Failed

// VideoVisibility
1 = Public
2 = Private

// VideoSort
0 = Newest
1 = Oldest
2 = MostViewed
3 = MostLiked
```

The mapper layer is the only place that knows these numbers.

## 7. Authentication and session

### 7.1 Storage decision

- **Access token:** memory only, inside `AuthSessionStore`.
- **Refresh token:** `localStorage` via `AuthTokenStorage`, namespaced as `clips.auth.refresh`.
- **Device ID:** `localStorage`, namespaced as `clips.device.id`.

The access token is never persisted. This keeps normal XSS from reading it from storage, though it can still be stolen from memory. The refresh token is persisted because the API returns it in JSON and the session must survive a reload.

This is a deliberate compatibility trade-off. The `AuthTokenStorage` port isolates it. The recommended hardening later is an `HttpOnly`, `Secure`, `SameSite` refresh-token cookie issued by the API; at that point only the access token stays in memory and the storage adapter disappears.

### 7.2 Login and device identity

`POST /api/auth/login` requires a stable `deviceId` plus optional device metadata:

```ts
interface LoginRequest {
  email: string;
  password: string;
  deviceId: string;
  deviceName?: string;
  deviceType?: string;
}
```

`DeviceIdentity` generates a UUID once with `crypto.randomUUID()` and persists it. Device name/type can come from `navigator.userAgent` and a simple browser/OS parser; they are informational only.

`LoginResponseDto` is mapped to `AuthSession`:

```ts
interface AuthTokens {
  accessToken: string;
  accessTokenExpiresAtUtc: Date;
  refreshToken: string;
  refreshTokenExpiresAtUtc: Date;
}

interface AuthUser {
  id: string;
  displayName: string;
  email: string;
  roles: string[];
  profileImageUrl?: string | null;
}

interface AuthSession {
  tokens: AuthTokens;
  user: AuthUser;
}
```

### 7.3 Start-up restore

`provideAppInitializer` calls `AuthFacade.restoreSession()` before routing:

1. If no refresh token exists, complete as anonymous.
2. If a refresh token exists, call `POST /api/auth/refresh-token`.
3. Persist the rotated refresh token.
4. Decode the new access token to rebuild `AuthUser` and roles.
5. On an invalid/expired refresh token, clear storage and continue anonymously.
6. On a transient network error, keep the stored refresh token and continue anonymously; the next request can retry.

The refresh endpoint returns only tokens, not the user. The frontend must decode the access token claims for display and role checks. This is not a security decision: the API still authorizes every request. The decoded claims are only for UI state.

### 7.4 Single-flight refresh

Refresh-token rotation is stateful. Two parallel refreshes with the same token can revoke the session. `AuthFacade.refreshSession()` must share one in-flight promise:

```ts
private refreshPromise?: Promise<boolean>;

refreshSession(): Promise<boolean> {
  this.refreshPromise ??= this.performRefresh().finally(() => {
    this.refreshPromise = undefined;
  });
  return this.refreshPromise;
}
```

`refresh-token.interceptor.ts` should:

- Catch `401` responses from API calls.
- Skip `/api/auth/login`, `/api/auth/register`, `/api/auth/refresh-token`, and S3 URLs.
- Call `AuthFacade.refreshSession()` once.
- Retry the original request with the new access token.
- If refresh fails, clear the session and redirect to `/auth/login?returnUrl=...`.

The retry must use the new token directly. Do not rely on the auth interceptor running again for the retried request.

### 7.5 Guards

- `authGuard`: `AuthSessionStore.isAuthenticated()`; otherwise redirect to login with `returnUrl`.
- `adminGuard`: authenticated and `roles.includes('ADMIN')`.
- `guestGuard`: redirect authenticated users away from login/register.

Guards are UX only. The API is the authority for authorization.

## 8. Video upload architecture

Video bytes must never pass through `Clips.Api`.

### 8.1 Flow

1. User selects a video and a thumbnail.
2. Client validates extension, MIME type, and size against `application/videos/video-upload.policy.ts`.
3. `VideosFacade.createUpload(draft)` calls `POST /api/videos/uploads`.
4. The API returns:

```ts
interface VideoUploadTicket {
  publicId: string;
  video: PresignedPost;
  thumbnail: PresignedPost;
  expiresAtUtc: Date;
}

interface PresignedPost {
  url: string;
  fields: Record<string, string>;
  expiresAtUtc: Date;
}
```

5. `S3MediaUploader` posts each file directly to MinIO using `multipart/form-data`.
6. The video and thumbnail can upload in parallel.
7. After both succeed, call `POST /api/videos/{publicId}/complete`.
8. On success, navigate to `/videos/{publicId}` or `/manage`.

The `CreateVideoUploadDto` requires metadata for both files:

```ts
interface CreateVideoUploadInput {
  title: string;
  description?: string;
  fileName: string;
  sizeBytes: number;
  contentType: string;
  thumbnailFileName: string;
  thumbnailSizeBytes: number;
  thumbnailContentType: string;
  visibility: VideoVisibility;
  gameId?: number;
}
```

### 8.2 Direct S3 uploader

Use `XMLHttpRequest`, not `HttpClient`:

- Presigned POST requires all signed fields, then the `file` field last.
- `HttpClient` would add API auth headers it does not need and makes raw upload progress harder.
- XHR gives `upload.onprogress` and supports `abort()`.

```ts
async upload(
  target: PresignedPost,
  file: File,
  onProgress?: (percent: number) => void,
  signal?: AbortSignal,
): Promise<void> {
  const form = new FormData();
  for (const [key, value] of Object.entries(target.fields)) {
    form.append(key, value);
  }
  form.append('file', file);

  // POST form to target.url with XHR; do not set Content-Type manually.
  // Report progress from xhr.upload.onprogress.
}
```

Do not set the `Content-Type` header on the `FormData` request. The browser adds the multipart boundary. The S3 `Content-Type` is a signed form field, not a request header.

### 8.3 Failure handling

- If the ticket expires before upload, show a retry action that creates a new ticket.
- If one upload succeeds and the other fails, retry the failed file or start over with a new ticket.
- If the user abandons the upload, call `DELETE /api/videos/{publicId}` best-effort so the pending upload can be cleaned up.
- `complete` is idempotent for an already-ready video; safe to retry.
- S3 errors are XML, not `ApiEnvelope`. `S3MediaUploader` maps them to a dedicated upload error with the HTTP status and a user-safe message.

### 8.4 Local MinIO

The MinIO bucket must allow browser `POST` requests from the Angular origin. This is infrastructure configuration, not frontend code. Without bucket CORS, presigned uploads fail before reaching the API.

## 9. State management

Use Angular signals plus async facade methods. Do not add NgRx for the initial rebuild.

- `AuthSessionStore` is the only application-wide state that must be global.
- `VideosFacade` owns feed state, current video state, and upload progress state.
- `GamesFacade` owns the catalog and caches it; invalidate after admin create/update/delete.
- Page-local UI state stays in the page component as signals.
- Facade methods return `Promise<T>`; components set local loading/error state or read facade signals.
- RxJS remains at Angular edges: `HttpClient` inside `ApiClient`, HTTP interceptors, and form `valueChanges` for debounced search.
- For search, use a request sequence number so a slow earlier response cannot overwrite a newer query.

Example facade shape:

```ts
@Injectable({ providedIn: 'root' })
export class VideosFacade {
  private readonly repository = inject(VideoRepository);

  readonly feed = signal<PagedResult<VideoSummary> | null>(null);
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);

  async loadFeed(query: VideoQuery): Promise<void> {
    this.loading.set(true);
    this.error.set(null);
    try {
      this.feed.set(await this.repository.getFeed(query));
    } catch (error) {
      this.error.set(toUserMessage(error));
      throw error;
    } finally {
      this.loading.set(false);
    }
  }
}
```

This is still clean architecture: the facade is the use-case boundary, the repository is a port, and the HTTP implementation is replaceable.

## 10. UI composition

- New code uses standalone components, `ChangeDetectionStrategy.OnPush`, and `inject()`.
- Existing NgModule components stay temporarily and are removed as each feature is replaced.
- The root switches to `bootstrapApplication(AppComponent, appConfig)`.
- Feature routes are lazy-loaded.
- `AppShellComponent` owns the header, navigation, and router outlet.
- Header reads `AuthFacade.user()` and `AuthFacade.isAdmin()` signals.
- Auth is a route flow, not a modal.
- Shared UI components are dumb: button, modal, spinner, empty state, error state.
- Feature components such as `VideoCard`, `VideoPlayer`, and `GameForm` stay inside their feature.
- Keep the Tailwind tokens and utility classes already in `styles.css`; do not introduce Angular Material.

## 11. Testing strategy

| Area | Test type | What to verify |
|---|---|---|
| `domain` | Pure unit tests | Invariants, query defaults, enum mapping helpers |
| `infrastructure` mappers | Pure unit tests | Contract -> domain, dates, numeric enums, nulls |
| `infrastructure` repositories | `HttpTestingController` | URL, method, params, envelope unwrap, error mapping |
| `application` facades | Unit tests with fake ports | Loading/error state, single-flight refresh, upload orchestration |
| `presentation` pages | Component tests with facade stubs | Form validation, loading/error rendering, navigation |
| Upload flow | Unit test with fake XHR/uploader | Field order, progress, abort, failure cleanup |

Vitest is already configured. No new test runner is needed.

## 12. Enforcement

### 12.1 TypeScript path aliases

Add aliases to `tsconfig.json` so layer boundaries are visible in imports:

```json
{
  "compilerOptions": {
    "paths": {
      "@core/*": ["./src/app/core/*"],
      "@domain/*": ["./src/app/domain/*"],
      "@application/*": ["./src/app/application/*"],
      "@infrastructure/*": ["./src/app/infrastructure/*"],
      "@presentation/*": ["./src/app/presentation/*"],
      "@shared/*": ["./src/app/shared/*"],
      "@env/*": ["./src/environments/*"]
    }
  }
}
```

### 12.2 ESLint boundary rules

Add `no-restricted-imports` overrides per layer:

- `domain`: forbid `@angular/*`, `@application/*`, `@infrastructure/*`, `@presentation/*`, `@core/*`, `@shared/*`.
- `application`: forbid `@angular/common/http`, `@angular/router`, `@angular/forms`, `@infrastructure/*`, `@presentation/*`, `@core/*`, `@shared/*`.
- `infrastructure`: forbid `@presentation/*`, `@core/*`.
- `presentation`: forbid `@infrastructure/*`.
- `shared`: forbid all app layers.

If the rule set grows, add `eslint-plugin-boundaries` or `dependency-cruiser`; do not rely on convention alone.

## 13. Migration plan

### Current code mapping

| Current code | Target |
|---|---|
| `app.module.ts` | `app.config.ts` + `app.routes.ts` + standalone `AppComponent` |
| `app.component.ts` | `presentation/layout/app-shell` + standalone root component |
| `user/services/user-services.service.ts` | `application/auth/auth.facade.ts` + `infrastructure/auth/http-auth.repository.ts` |
| `user/models/*` | `domain/auth/*` + `infrastructure/auth/contracts/*` |
| `shared/interceptors/auth.interceptor.ts` | `core/http/auth.interceptor.ts` |
| `shared/interceptors/error.interceptor.ts` | `infrastructure/http/api-client.ts` + `api-error.mapper.ts` |
| `guards/auth-guard.ts` | `core/auth/auth.guard.ts` |
| `user/*` components | `presentation/auth/pages/*` |
| `video/services/video.service.ts` | `application/videos/videos.facade.ts` + `infrastructure/videos/http-video.repository.ts` |
| `video/model/*` | `domain/videos/*` + `infrastructure/videos/contracts/*` |
| `video/upload/*` | `presentation/videos/pages/upload-page` + `infrastructure/videos/s3-media-uploader.ts` |
| `video/manage/*` | `presentation/videos/pages/manage-page` |
| `video/edit/*` | `presentation/videos/pages/edit-video-page` |
| `clips-list/*` | `presentation/videos/pages/feed-page` |
| `clip/:id` | `/videos/:publicId` |
| `edit/:id` | `/videos/:publicId/edit` |

### Phase 0 — Architecture

- Add this document.
- Add path aliases.
- Add boundary lint rules.

### Phase 1 — Shell and API foundation

- Switch `main.ts` to `bootstrapApplication`.
- Add `app.config.ts`, `app.routes.ts`, standalone `AppComponent`, and `AppShellComponent`.
- Add `ApiClient`, `ApiEnvelope`, `ApiError`, interceptors.
- Add `AuthSessionStore`, `AuthFacade`, auth ports, token storage, device identity.
- Add `authGuard`, `adminGuard`, `guestGuard`.
- Keep the app compiling with placeholder pages.

### Phase 2 — Auth feature

- Build login, register, verify-email, forgot-password, and reset-password pages.
- Wire `returnUrl`.
- Remove `UserModule`, `UserServices`, old auth models, and the auth modal.
- Verify login -> refresh -> logout -> refresh-after-logout failure.

### Phase 3 — Games feature

- Build the public game catalog.
- Build the `ADMIN` game management page.
- Add the game filter to the video feed.
- Remove any hard-coded game lists.

### Phase 4 — Videos feature

- Build feed, detail, manage, and edit pages using `PublicId`.
- Build the presigned upload flow with progress and abort.
- Remove `VideoModule`, old `VideoService`, old `IVideo`/`IVideoVm` models, and multipart uploads.
- Verify direct-to-MinIO upload end to end.

### Phase 5 — Cleanup and hardening

- Delete stale components/services/routes that are no longer referenced.
- Update navigation and responsive styles.
- Add mapper/facade tests and upload tests.
- Add the admin-only navigation state.
- Re-run lint, tests, and production build.

## 14. Backend contract notes and integration risks

These are current API behaviors the frontend must account for:

1. **Numeric enums.** `VideoStatus`, `VideoVisibility`, and `VideoSort` serialize as numbers. Map them at the boundary.
2. **`RegisterRequestDto` typo.** The backend property is `confirmPasswod`, not `confirmPassword`. The frontend must either mirror the typo or the backend should be corrected before implementation. Recommended: fix the backend property to `ConfirmPassword` and keep the frontend clean.
3. **Refresh response has no user.** Decode the access token for `userId`, display name, email, and roles after refresh.
4. **`ApiErrorType` is not serialized.** Derive the error kind from HTTP status.
5. **`UpdateVideoDto.Visibility` defaults to `Public`.** Always send `visibility` explicitly in update requests.
6. **Stale game in update response.** The backend may return a stale `Game` from `PUT /api/videos/{publicId}`. Refetch video details after a successful update until that backend issue is fixed.
7. **Upload limits are server settings.** `MaxVideoBytes` (500 MB), `MaxThumbnailBytes` (5 MB), and allowed MIME types are not exposed by the API. Keep matching constants in `application/videos/video-upload.policy.ts` and treat the server as authoritative.
8. **Upload ticket lifetime.** The API issues 15-minute tickets. Handle expiry explicitly.
9. **Pending upload quota.** The API allows a limited number of pending uploads per user. Surface the API message when the quota is hit.
10. **No view increment / duration is always 0.** Treat `durationSeconds === 0` as unknown in the UI until the backend supplies real values.
11. **Video identity.** All video routes use `publicId` as a GUID string. Never use numeric IDs for videos.
12. **Admin role is `ADMIN`.** Check the exact uppercase role in UI guards.
13. **Route casing.** The auth controller is `api/[controller]`, currently exposed as `/api/Auth/...`. ASP.NET routing is case-insensitive; the frontend standardizes on lowercase `/api/auth/...`.
14. **MinIO CORS.** Presigned POST uploads require bucket CORS for the Angular origin.

## 15. Decisions

| ID | Decision | Rationale |
|---|---|---|
| ADR-001 | Layer-first structure with feature slices inside each layer | Mirrors the backend dependency direction and makes boundaries explicit |
| ADR-002 | New code is standalone; migrate feature by feature | Angular 22 default, simpler DI, no big-bang NgModule rewrite |
| ADR-003 | Signals + async facades; no NgRx initially | Enough for auth, feed, catalog, and upload state; avoids global-store overhead |
| ADR-004 | Envelope-aware `ApiClient`, contract DTOs, pure mappers | One place to handle the API shape and errors |
| ADR-005 | Access token in memory, refresh token in `localStorage` | Compatible with current API; isolated behind a port for future cookie hardening |
| ADR-006 | Presigned S3 POST via XHR | Keeps video bytes off the API and gives progress/abort |
| ADR-007 | Keep Tailwind and the existing visual language | No UI framework migration in the same effort |

## 16. Open questions

1. Should we fix the backend `confirmPasswod` typo now, or mirror it in the frontend contract?
2. Should refresh tokens move to an `HttpOnly` cookie now, or defer until after the feature rebuild?
3. Should the admin game page live at `/admin/games` or inside `/games` with an admin-only section?
4. Should the frontend expose upload limits through a small public config endpoint, or keep them as versioned constants?
5. Do we need a public user/profile page? The current API exposes user videos only through `/api/videos/users/{userId}`; there is no profile endpoint.

Recommended defaults: fix the typo, defer cookie hardening, use `/admin/games`, keep upload limits as constants for now, and skip public profiles until the API supports them.
