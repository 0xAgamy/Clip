# CLIP

CLIP is a gaming clip sharing application. Users create an account, verify it by email, upload
clips and thumbnails, publish publicly or keep them private, browse the community feed, and manage
their own library. Admins maintain the game catalog.

The repository contains an Angular 22 frontend and an ASP.NET Core 10 API backed by PostgreSQL,
with MinIO (S3-compatible) storage for video and image files.

## Highlights

- Email-verified registration, login, password reset, account deletion, and refresh-token rotation
- Direct browser-to-storage uploads using presigned S3 POST tickets
- Public feed with search, sorting, game filtering, and related clips
- Likes and flat comments on clips, with per-user like state on the detail page
- Private clips that stay visible in the owner's library but are hidden from public endpoints
- Owner-only editing and deletion
- Game catalog with admin-only create, update, cover upload, and delete
- Account settings at `/settings`: profile (display name, bio, avatar), password change,
  active-session management, and account deletion
- Lazy-loaded Angular routes, standalone components, `OnPush`, signals, and typed facades
- Swagger UI in the Development environment

## Tech Stack

| Layer | Technology |
| --- | --- |
| API | ASP.NET Core 10 (`net10.0`) |
| Application / domain | Layered .NET projects under `API/src` |
| ORM | Entity Framework Core 10 |
| Database | PostgreSQL 16 |
| Object storage | MinIO / S3-compatible API |
| Authentication | ASP.NET Core Identity, JWT access tokens, rotating refresh tokens |
| Email | SMTP through MailKit |
| API docs | Swashbuckle / Swagger |
| Frontend | Angular 22, TypeScript 6, Tailwind CSS 3 |
| Frontend tests | Vitest |
| Code quality | ESLint, angular-eslint, typescript-eslint, Prettier, strict TypeScript |
| Local infrastructure | Docker Compose |

## Repository Layout

```text
API/
  Clips.sln
  docker-compose.yaml
  src/
    Clips.Api/              HTTP host, controllers, DI, configuration
    Clips.Application/      DTOs, service contracts, validation, settings
    Clips.Domain/           entities, enums, domain rules
    Clips.Infrastructure/   EF Core, migrations, JWT, email, S3, services
  tests/
    Clips.UnitTests/        xUnit tests
    Clips.IntegrationTests/ PostgreSQL Testcontainers tests

Angular/
  src/app/
    core/                   composition root, guards, interceptors
    domain/                 framework-free models and enums
    application/            facades, ports, application state
    infrastructure/         HTTP repositories, mappers, S3 uploader, storage
    presentation/           routes, pages, layout, feature components
    shared/                 reusable UI-only components
  ARCHITECTURE.md           detailed frontend architecture notes
```

Dependencies point inward: `presentation -> application -> domain`, with `infrastructure`
implementing the ports declared by `application`. The API follows the same direction across
`Clips.Api`, `Clips.Application`, `Clips.Domain`, and `Clips.Infrastructure`.

## Prerequisites

| Tool | Version / notes |
| --- | --- |
| .NET SDK | 10.0 |
| Node.js | 20.19+, 22.12+, or 24+ (Angular 22 requirement) |
| npm | Ships with Node |
| Docker + Docker Compose | Current release |
| `dotnet-ef` | 10.x, only needed for creating or applying migrations from the CLI |
| SMTP account | Required at API startup for registration and password-reset emails |

Install the EF Core CLI if it is not already available:

```bash
dotnet tool install --global dotnet-ef
```

## Local Setup

### 1. Create the local configuration files

The real files under `API/src/Clips.Api/Env/` are git-ignored. Start from the committed examples:

```bash
cp API/src/Clips.Api/Env/config.json.example API/src/Clips.Api/Env/config.json
cp API/src/Clips.Api/Env/.env.postgres.example API/src/Clips.Api/Env/.env.postgres
cp "API/src/Clips.Api/Env/.env copy.example" API/src/Clips.Api/Env/.env.minio
```

The `config.json.example` is a starting point. The API validates the required sections below at
startup, so make sure the final file includes all of them:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=clip_db;Username=clip_user;Password=clip_password"
  },
  "JWT": {
    "SecretKey": "replace-with-at-least-32-characters",
    "Issuer": "Clips",
    "Audience": "ClipsUsers",
    "AccessTokenExpirationMinutes": 15,
    "RefreshTokenExpirationDays": 30
  },
  "Cors": {
    "AllowedOrigins": ["http://localhost:4200"]
  },
  "S3": {
    "ServiceUrl": "http://localhost:9000",
    "AccessKey": "minio-root-user",
    "SecretKey": "minio-root-password",
    "BucketName": "clips-videos",
    "ForcePathStyle": true,
    "UseHttp": true,
    "PresignExpiryMinutes": 120
  },
  "Email": {
    "Host": "smtp.example.com",
    "Port": 587,
    "Username": "smtp-user",
    "Password": "smtp-password",
    "FromEmail": "no-reply@example.com",
    "FromName": "CLIP",
    "EnableSsl": true
  },
  "PendingRegistration": {
    "OtpHashSecret": "<base64-encoded 32+ byte secret>",
    "RegistrationExpirationHours": 24,
    "OtpLength": 6,
    "OtpExpirationMinutes": 5,
    "OtpResendCooldownSeconds": 60,
    "MaxOtpAttempts": 5,
    "MaxOtpResendCount": 5
  },
  "PasswordReset": {
    "CodeExpirationMinutes": 15,
    "ResendCooldownSeconds": 60,
    "MaxAttempts": 5
  },
  "AdminSeed": {
    "Email": "admin@example.com",
    "Password": "change-this-password",
    "DisplayName": "Platform Admin"
  }
}
```

Generate the two long secrets with:

```bash
openssl rand -base64 32
```

Notes:

- `.env.postgres` must contain the same user, password, and database name as
  `ConnectionStrings:DefaultConnection`.
- `.env.minio` must contain the same credentials as `S3:AccessKey` and `S3:SecretKey`.
- `PendingRegistration:OtpHashSecret` must be valid Base64 and decode to at least 32 bytes.
- The admin user is created on first startup. Changing `AdminSeed:Password` later does not reset an
  existing account.
- Optional tuning sections include `Authentication` (`MaxActiveDevices` defaults to `5`) and
  `Video` (upload limits, page sizes, and cleanup settings).

### 2. Start PostgreSQL and MinIO

From the repository root:

```bash
docker compose -f API/docker-compose.yaml up -d
```

This starts:

- PostgreSQL on `localhost:5432`
- MinIO S3 API on `localhost:9000`
- MinIO console on `localhost:9001`

> The compose health check can report `unhealthy` on MinIO images that do not include the `mc`
> binary. Check the service directly with `curl http://localhost:9000/minio/health/live`.

### 3. Create the storage bucket

The API does not create the bucket. Open <http://localhost:9001>, sign in with the credentials from
`API/src/Clips.Api/Env/.env.minio`, and create a private bucket named `clips-videos` (or the value of
`S3:BucketName`).

Configure a bucket CORS rule that allows `GET`, `POST`, and `HEAD` requests from
`http://localhost:4200`. Presigned browser uploads fail without it. Keep the bucket private; media
access goes through expiring presigned URLs.

### 4. Apply database migrations

From the repository root:

```bash
dotnet ef database update \
  --project API/src/Clips.Infrastructure \
  --startup-project API/src/Clips.Api
```

The API seeds the `USER` and `ADMIN` roles, the configured admin account, and the default games on
startup.

### 5. Run the API

Run from the API project directory so `Env/config.json` is resolved correctly:

```bash
cd API/src/Clips.Api
dotnet run
```

| Endpoint | URL |
| --- | --- |
| HTTPS API | `https://localhost:7120` |
| HTTP API | `http://localhost:5180` |
| Swagger UI | `https://localhost:7120/swagger` |

If you call the API directly from a browser or `curl`, trust the ASP.NET development certificate
once:

```bash
dotnet dev-certs https --trust
```

### 6. Run the Angular frontend

In a separate terminal:

```bash
cd Angular
npm ci
npm start
```

The app runs at <http://localhost:4200>. Development requests go to same-origin `/api/...` paths and
`Angular/proxy.conf.json` forwards them to `https://localhost:7120`, avoiding a browser certificate
prompt for normal development. Use `npm start` rather than serving the production build when relying
on this proxy.

### 7. Sign in

Use the `AdminSeed:Email` and `AdminSeed:Password` values to sign in. That account can manage games
from `/admin/games` and upload or manage clips like any other user.

## Commands

### API

```bash
# Build the solution
dotnet build API/Clips.sln

# Run unit tests without Docker
dotnet test --solution API/Clips.sln --filter-not-trait "Category=Integration" --ignore-exit-code 8

# Run all tests, including PostgreSQL Testcontainers integration tests (Docker required)
dotnet test API/Clips.sln

# Collect unit-test coverage (Docker-free)
dotnet test --project API/tests/Clips.UnitTests/Clips.UnitTests.csproj \
  --coverlet \
  --results-directory API/TestResults

# Collect coverage for every test project (Docker required; one report per project)
dotnet test --solution API/Clips.sln \
  --coverlet \
  --results-directory API/TestResults

# Create a migration after changing the EF model
dotnet ef migrations add <MigrationName> \
  --project API/src/Clips.Infrastructure \
  --startup-project API/src/Clips.Api

# Apply pending migrations
dotnet ef database update \
  --project API/src/Clips.Infrastructure \
  --startup-project API/src/Clips.Api
```

Coverage settings are shared by both test projects in `API/tests/testconfig.json`. Only
`Clips.Api`, `Clips.Application`, `Clips.Domain`, and `Clips.Infrastructure` are measured;
migrations, designers, DTO-only files, and `Program.cs` are excluded. Coverlet.MTP writes a
timestamped Cobertura file per test module, so the solution-wide command produces one report per
test project. The current unit-suite baseline is 67.5% line and 65.1% branch coverage overall. No
coverage threshold is enforced yet.

### Frontend

```bash
cd Angular

npm start                  # dev server with /api proxy on http://localhost:4200
npm run build              # production build into dist/clips/browser
npm test -- --watch=false  # Vitest unit tests
npm run lint               # ESLint
npm run format             # Prettier for src/**/*.{ts,html,css}
```

## Configuration Reference

The API fails fast when required settings are missing or invalid.

| Section | Purpose |
| --- | --- |
| `ConnectionStrings:DefaultConnection` | PostgreSQL connection used by EF Core |
| `JWT` | Token signing key, issuer, audience, and lifetimes |
| `Cors:AllowedOrigins` | Browser origins allowed to call the API directly |
| `S3` | MinIO/S3 endpoint, credentials, bucket, path style, and presign lifetime |
| `Email` | SMTP server used for registration OTPs and password-reset codes |
| `PendingRegistration` | OTP hashing secret, length, expiry, cooldown, and retry limits |
| `PasswordReset` | Reset-code expiry, resend cooldown, and attempt limit |
| `AdminSeed` | Initial admin account created on first startup |
| `Authentication` | Optional active-device and refresh-token rotation tuning |
| `Video` | Optional upload limits, pending-upload policy, and page sizes |

Current defaults include:

| Setting | Default |
| --- | --- |
| Access token lifetime | 15 minutes |
| Refresh token lifetime | 30 days |
| Maximum active devices | 5 |
| Video upload limit | 500 MB |
| Thumbnail upload limit | 5 MB |
| Upload ticket lifetime | 15 minutes |
| Pending upload expiry | 24 hours |
| Maximum pending uploads per user | 3 |
| Feed page size | 20 default, 50 maximum |
| Comment page size | 20 default, 50 maximum |
| Comment length | 1000 characters maximum (after trimming) |
| Presigned media URL lifetime | 120 minutes |

Allowed upload types are MP4, WebM, and MOV for videos, and JPEG or PNG for thumbnails. The frontend
validates files for fast feedback, but the API remains authoritative.

## API Overview

All routes are under `/api`. The API returns an envelope:

```json
{
  "data": {},
  "success": true,
  "message": "OK",
  "errors": null
}
```

### Authentication

| Method | Route | Authentication | Description |
| --- | --- | --- | --- |
| `POST` | `/api/auth/register` | No | Start registration and send an email OTP |
| `POST` | `/api/auth/verify-email` | No | Verify the registration OTP |
| `POST` | `/api/auth/resend-otp` | No | Resend a registration OTP |
| `POST` | `/api/auth/login` | No | Sign in and return an access/refresh token pair |
| `POST` | `/api/auth/refresh-token` | No | Rotate the refresh token and issue a new access token |
| `POST` | `/api/auth/logout` | No | Revoke the supplied refresh token |
| `POST` | `/api/auth/logout-all` | Bearer | Revoke every session for the current user |
| `DELETE` | `/api/auth/account` | Bearer | Delete the current account after password confirmation |
| `POST` | `/api/auth/forgot-password` | No | Send a password-reset code |
| `POST` | `/api/auth/reset-password` | No | Reset the password with a valid code |

Login requires a stable `deviceId`, plus optional `deviceName` and `deviceType` metadata. The
frontend stores the access token in memory and the refresh token in `localStorage`.

### Users (current account)

All routes require a Bearer token and operate on the signed-in user — there is no
user-id in the path. `POST /api/auth/logout-all` and `DELETE /api/auth/account` above
remain the sign-out-everywhere and account-deletion endpoints used by the settings page.

| Method | Route | Description |
| --- | --- | --- |
| `GET` | `/api/users/me` | Current profile: display name, email, bio, avatar URL, roles |
| `PUT` | `/api/users/me` | Update display name (trimmed, 1–50) and bio (trimmed, ≤500, empty clears) |
| `PUT` | `/api/users/me/avatar` | Upload avatar (multipart `avatar` field; JPG/PNG/WebP ≤5 MB) |
| `DELETE` | `/api/users/me/avatar` | Remove avatar (idempotent) |
| `POST` | `/api/users/me/change-password` | Change password; revokes every other session |
| `GET` | `/api/users/me/sessions` | Active devices with the current one flagged (`isCurrent`) |
| `DELETE` | `/api/users/me/sessions/{deviceId}` | Revoke one device's session (idempotent) |

Email is shown read-only in settings and cannot be changed yet. Avatar URLs are
presigned and expire, so they are returned fresh by profile responses rather than
embedded in access tokens.

### Follows

Follow relationships address the target user by id (`{userId}` is the other
user's id, taken from video/comment owner payloads). Follow/unfollow require a
Bearer token and are idempotent; the read endpoints are public, with
`followedByMe` computed against the caller when a token is present. Counts in
follow/status responses describe the target user. Following yourself is
rejected (`400`), and a missing target returns `404`.

| Method | Route | Description |
| --- | --- | --- |
| `POST` | `/api/users/{userId}/follow` | Follow a user (idempotent; `400` when following yourself) |
| `DELETE` | `/api/users/{userId}/follow` | Unfollow a user (idempotent) |
| `GET` | `/api/users/{userId}/follow` | Follow status + target's follower/following counts |
| `GET` | `/api/users/{userId}/followers?page&pageSize` | Paginated followers, newest first |
| `GET` | `/api/users/{userId}/following?page&pageSize` | Paginated following list, newest first |

Video detail payloads embed the owner's `followedByMe` and `followerCount`, and
the current-profile payload includes `followerCount`/`followingCount` for the
signed-in user. Deleting an account also removes its follow relationships in
both directions.

### Notifications

Stored notifications for the signed-in user, pushed live over SignalR at
`/hubs/notifications` (WebSockets with Server-Sent Events fallback; browsers
pass the access token as the `access_token` query parameter on hub
connections only). The only notification type today is `NewVideo`: when a
creator you follow publishes a clip (upload completes as Public, or a Ready
clip is edited from Private to Public), every follower gets a stored
notification and a realtime `NotificationReceived` push. Pushes are
best-effort — the stored row is the source of truth, so missed pushes are
picked up from the list API on the next visit.

| Method | Route | Description |
| --- | --- | --- |
| `GET` | `/api/users/me/notifications?page&pageSize` | My notifications, newest first |
| `GET` | `/api/users/me/notifications/unread-count` | Unread count for the navbar badge |
| `POST` | `/api/users/me/notifications/{id}/read` | Mark one read (idempotent; `404` if not mine) |
| `POST` | `/api/users/me/notifications/read-all` | Mark all mine read |

### Videos

| Method | Route | Authentication | Description |
| --- | --- | --- | --- |
| `GET` | `/api/videos` | No | Paginated public feed |
| `GET` | `/api/videos/{publicId}` | Optional | Clip details; private clips require ownership |
| `GET` | `/api/videos/{publicId}/related` | No | Related public clips |
| `GET` | `/api/videos/users/{userId}` | No | A user's public clips |
| `GET` | `/api/videos/mine` | Bearer | The owner's public and private clips |
| `POST` | `/api/videos/uploads` | Bearer | Create presigned upload tickets |
| `POST` | `/api/videos/{publicId}/complete` | Bearer, owner | Finalize an uploaded clip |
| `PUT` | `/api/videos/{publicId}` | Bearer, owner | Update title, description, game, or visibility |
| `DELETE` | `/api/videos/{publicId}` | Bearer, owner | Soft-delete a clip |
| `POST` | `/api/videos/{publicId}/like` | Bearer | Like a clip (idempotent); returns `{ liked, likeCount }` |
| `DELETE` | `/api/videos/{publicId}/like` | Bearer | Unlike a clip (idempotent); returns `{ liked, likeCount }` |
| `GET` | `/api/videos/{publicId}/comments` | Optional | Paginated comments, oldest first (`page`, `pageSize`) |
| `POST` | `/api/videos/{publicId}/comments` | Bearer | Add a comment (trimmed, 1–1000 characters) |
| `PUT` | `/api/videos/{publicId}/comments/{commentId}` | Bearer, author | Edit your own comment |
| `DELETE` | `/api/videos/{publicId}/comments/{commentId}` | Bearer, author or video owner | Delete a comment |

Engagement follows the same visibility rule as clip details: the owner can engage with
their own clips, while everyone else only reaches public, ready clips (otherwise `404`).
Clip details include `likedByMe` for signed-in callers, and `LikeCount`/`CommentCount`
are maintained transactionally with every like, unlike, comment, and account deletion.

Feed query parameters:

| Parameter | Meaning |
| --- | --- |
| `page`, `pageSize` | Pagination |
| `search` | Case-insensitive title search |
| `sort` | `0` newest, `1` oldest, `2` most viewed, `3` most liked |
| `gameId` | Restrict to one game |
| `tag` | Restrict to one tag |

Upload flow:

1. `POST /api/videos/uploads` with the title, file metadata, visibility, and optional game.
2. Upload the video and thumbnail directly to the returned presigned URLs.
3. `POST /api/videos/{publicId}/complete` to verify the stored objects and mark the clip ready.

Media never passes through the API. `VideoVisibility` is `1` for public and `2` for private. Private
clips remain in `/api/videos/mine` but are excluded from the feed, public user lists, and anonymous
detail requests.

### Games

| Method | Route | Authentication | Description |
| --- | --- | --- | --- |
| `GET` | `/api/games` | No | Paginated game catalog |
| `GET` | `/api/games/{id}` | No | One game |
| `POST` | `/api/games` | `ADMIN` | Create a game |
| `PUT` | `/api/games/{id}` | `ADMIN` | Rename a game |
| `PUT` | `/api/games/{id}/cover` | `ADMIN` | Upload or replace a cover image |
| `DELETE` | `/api/games/{id}/cover` | `ADMIN` | Remove a cover image |
| `DELETE` | `/api/games/{id}` | `ADMIN` | Delete a game that is not in use |

## Data Model

The core entities are:

- `User` — ASP.NET Identity user with display name, avatar, bio, timestamps, and role membership.
- `Video` — public GUID identity, owner, game, storage keys, status, visibility, counters, and
  soft-delete timestamp.
- `Game` — normalized name and optional cover object key.
- `Tag` / `VideoTag` — optional clip tagging.
- `Comment` / `Like` — flat per-clip comments and idempotent per-user likes, with a unique
  `(VideoId, UserId)` index on likes.
- `Playlist`, `PlaylistItem`, `Follow`, `Notification`, and `VideoRendition` —
  supporting social and media entities.
- `RefreshToken`, `PasswordReset`, and `PendingRegistration` — authentication lifecycle records.

Videos are addressed publicly by `PublicId` (a GUID). Internal numeric IDs remain inside the API
except for games, which use numeric IDs in routes.

## Frontend Notes

- New code uses standalone components, `ChangeDetectionStrategy.OnPush`, `inject()`, signals, and
  lazy-loaded feature routes.
- Presentation pages call facades in `application/`; they never call repositories or `HttpClient`
  directly.
- Transport contracts, numeric enum mapping, and date conversion live in `infrastructure/`.
- The access token is memory-only. The refresh token is isolated behind an `AuthTokenStorage` port
  and currently persisted in `localStorage`.
- Presigned uploads use `XMLHttpRequest` so progress and cancellation work correctly.
- The production build points `apiBaseUrl` at `https://localhost:7120`; update
  `Angular/src/environments/environment.ts` before deploying elsewhere.

See [`Angular/ARCHITECTURE.md`](Angular/ARCHITECTURE.md) for the detailed layer rules and feature
migration notes.

## Troubleshooting

| Symptom | Likely cause / fix |
| --- | --- |
| `502 Bad Gateway` on `http://localhost:4200/api/...` | The API is not running on `https://localhost:7120` |
| API exits immediately | Missing or invalid `config.json`, email settings, JWT key, or OTP hash secret |
| `dotnet ef` is not found | Install it with `dotnet tool install --global dotnet-ef` |
| Upload fails before reaching the API | MinIO is down, the bucket is missing, or bucket CORS is incomplete |
| Thumbnails return `404` | The bucket or object is missing; verify MinIO and `S3:BucketName` |
| Registration email never arrives | Check the `Email` section and the API logs; respect the resend cooldown |
| Browser warns about the API certificate | Use `npm start` for the proxy, or trust the development certificate |
| Login reports the active-device limit | Revoke another session, raise `Authentication:MaxActiveDevices`, or use the existing device identity |
| MinIO container reports `unhealthy` | Some images lack `mc`; verify `http://localhost:9000/minio/health/live` |

## Before Deploying

- Replace every development secret, including JWT, OTP hashing, S3, SMTP, PostgreSQL, and the seeded
  admin password.
- Set the production Angular `apiBaseUrl`, API CORS origins, JWT issuer/audience, and S3 settings.
- Serve both applications over HTTPS and tighten the storage bucket policy.
- Consider moving the refresh token from `localStorage` to an `HttpOnly`, `Secure`, `SameSite`
  cookie before production use.
