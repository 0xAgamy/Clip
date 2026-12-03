import { Location } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthFacade } from '@application/auth/auth.facade';

@Component({
  selector: 'app-not-found-page',
  standalone: true,
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="page-container flex min-h-[70vh] items-center py-12 sm:py-16">
      <div
        class="relative mx-auto w-full max-w-3xl overflow-hidden rounded-3xl border border-white/5 bg-[#0b1020] px-6 py-14 text-center sm:px-12"
      >
        <div
          class="pointer-events-none absolute -left-24 -top-24 h-64 w-64 rounded-full bg-indigo-500/20 blur-3xl"
        ></div>
        <div
          class="pointer-events-none absolute -bottom-24 -right-20 h-64 w-64 rounded-full bg-fuchsia-500/10 blur-3xl"
        ></div>

        <div class="relative">
          <p
            class="bg-gradient-to-br from-indigo-300 via-indigo-400 to-fuchsia-400 bg-clip-text text-7xl font-black tracking-tight text-transparent sm:text-8xl"
          >
            404
          </p>
          <span class="badge mt-4">Off the map</span>
          <h1 class="mt-4 text-3xl font-black tracking-tight text-white sm:text-4xl">
            This page is not here
          </h1>
          <p class="muted mx-auto mt-3 max-w-md text-sm leading-relaxed">
            The page may have moved, been deleted, or the link may be mistyped. The good stuff is
            still one click away.
          </p>

          <div class="mt-8 flex flex-wrap justify-center gap-3">
            <a routerLink="/" class="btn btn-primary">Browse clips</a>
            <a routerLink="/games" class="btn btn-ghost">Game catalog</a>
            <button type="button" class="btn btn-ghost" (click)="goBack()">Go back</button>
          </div>

          <p class="mt-8 text-xs text-gray-500">
            @if (auth.isAuthenticated()) {
              Looking for your uploads?
              <a routerLink="/manage" class="text-indigo-300 transition hover:text-indigo-200">
                Open your library
              </a>
            } @else {
              New here?
              <a routerLink="/about" class="text-indigo-300 transition hover:text-indigo-200">
                Learn what Clips is about
              </a>
            }
          </p>
        </div>
      </div>
    </section>
  `,
})
export class NotFoundPageComponent {
  private readonly location = inject(Location);
  protected readonly auth = inject(AuthFacade);

  protected goBack(): void {
    this.location.back();
  }
}
