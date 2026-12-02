import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-about-page',
  standalone: true,
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="page-container py-10 sm:py-14">
      <article class="surface-card mx-auto max-w-3xl p-8 sm:p-10">
        <span class="badge mb-4">About</span>
        <h1 class="text-3xl font-bold tracking-tight text-white sm:text-4xl">
          Clips, rebuilt on a clean boundary
        </h1>
        <p class="muted mt-4 leading-relaxed">
          The Angular client mirrors the API architecture: domain models and use cases stay inward,
          transport adapters stay at the edge, and the presentation layer only talks to facades.
        </p>
        <p class="muted mt-4 leading-relaxed">
          Video bytes upload directly to S3/MinIO with presigned POST tickets, so the API never
          proxies media. Sessions use an in-memory access token and a rotated refresh token.
        </p>
        <div class="mt-8 flex flex-wrap gap-3">
          <a routerLink="/" class="btn btn-primary">Browse clips</a>
          <a routerLink="/games" class="btn btn-ghost">Game catalog</a>
        </div>
      </article>
    </section>
  `,
})
export class AboutPageComponent {}
