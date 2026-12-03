import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthFacade } from '@application/auth/auth.facade';

interface AboutFeature {
  readonly icon: string;
  readonly title: string;
  readonly body: string;
}

interface AboutStep {
  readonly title: string;
  readonly body: string;
}

@Component({
  selector: 'app-about-page',
  standalone: true,
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="page-container py-10 sm:py-14">
      <header
        class="relative overflow-hidden rounded-3xl border border-white/5 bg-[#0b1020] px-6 py-12 sm:px-10 sm:py-16"
      >
        <div
          class="pointer-events-none absolute -right-20 -top-24 h-64 w-64 rounded-full bg-indigo-500/20 blur-3xl"
        ></div>
        <div
          class="pointer-events-none absolute -bottom-28 left-1/3 h-64 w-64 rounded-full bg-fuchsia-500/10 blur-3xl"
        ></div>

        <div class="relative max-w-2xl">
          <span class="badge mb-3">About Clips</span>
          <h1 class="text-3xl font-black leading-[1.05] tracking-tight text-white sm:text-5xl">
            Your best moments, ready to replay.
          </h1>
          <p class="mt-4 max-w-xl text-sm leading-relaxed text-gray-300 sm:text-base">
            Clips is a home for gaming highlights. Upload a moment, tag the game, and share it with
            the community &mdash; or keep it private until it is ready.
          </p>
          <div class="mt-7 flex flex-wrap gap-3">
            <a routerLink="/" class="btn btn-primary">Browse clips</a>
            @if (auth.isAuthenticated()) {
              <a routerLink="/upload" class="btn btn-ghost">Upload a clip</a>
            } @else {
              <a routerLink="/auth/login" class="btn btn-ghost">Sign in to upload</a>
            }
          </div>
        </div>
      </header>

      <div class="mt-8 grid gap-4 sm:grid-cols-3">
        @for (feature of features; track feature.title) {
          <article class="surface-card p-6">
            <span
              class="mb-4 inline-flex h-11 w-11 items-center justify-center rounded-xl bg-indigo-500/20 text-indigo-300"
            >
              <span class="material-icons">{{ feature.icon }}</span>
            </span>
            <h2 class="text-base font-semibold text-white">{{ feature.title }}</h2>
            <p class="muted mt-2 text-sm leading-relaxed">{{ feature.body }}</p>
          </article>
        }
      </div>

      <section class="surface-card mt-8 p-6 sm:p-8">
        <span class="badge mb-3">How it works</span>
        <h2 class="text-2xl font-bold tracking-tight text-white">From capture to community</h2>
        <ol class="mt-6 grid gap-6 sm:grid-cols-3">
          @for (step of steps; track step.title; let index = $index) {
            <li>
              <span
                class="flex h-8 w-8 items-center justify-center rounded-full bg-indigo-500 text-sm font-bold text-white"
              >
                {{ index + 1 }}
              </span>
              <h3 class="mt-3 text-sm font-semibold text-white">{{ step.title }}</h3>
              <p class="muted mt-1 text-sm leading-relaxed">{{ step.body }}</p>
            </li>
          }
        </ol>
      </section>

      <section
        class="mt-8 flex flex-col gap-4 rounded-3xl border border-indigo-400/20 bg-indigo-500/10 p-6 sm:flex-row sm:items-center sm:justify-between sm:p-8"
      >
        <div>
          <h2 class="text-xl font-bold text-white">Ready to share a highlight?</h2>
          @if (auth.isAuthenticated()) {
            <p class="muted mt-1 text-sm">
              Upload a new moment, keep your library organized, and choose who gets to see each
              clip.
            </p>
          } @else {
            <p class="muted mt-1 text-sm">
              Sign in to upload clips, manage your library, and choose who gets to see each clip.
            </p>
          }
        </div>
        @if (auth.isAuthenticated()) {
          <a routerLink="/manage" class="btn btn-primary shrink-0">Open your library</a>
        } @else {
          <a routerLink="/auth/login" class="btn btn-primary shrink-0">Get started</a>
        }
      </section>
    </section>
  `,
})
export class AboutPageComponent {
  protected readonly auth = inject(AuthFacade);

  protected readonly features: readonly AboutFeature[] = [
    {
      icon: 'bolt',
      title: 'Fast, direct uploads',
      body: 'Video and thumbnail files go straight to storage, so publishing does not wait on the API.',
    },
    {
      icon: 'sports_esports',
      title: 'Built around games',
      body: 'Browse the catalog, filter the feed by game, and find clips from the titles you actually play.',
    },
    {
      icon: 'visibility',
      title: 'You set the audience',
      body: 'Publish a clip to the feed or keep it private. Your library keeps both, and you can switch at any time.',
    },
  ];

  protected readonly steps: readonly AboutStep[] = [
    {
      title: 'Upload your moment',
      body: 'Pick a video and a thumbnail, then add a title and an optional description.',
    },
    {
      title: 'Add the context',
      body: 'Choose the game and decide whether the clip is public or private.',
    },
    {
      title: 'Publish and manage',
      body: 'Public clips join the feed. Everything you own stays in your library.',
    },
  ];
}
