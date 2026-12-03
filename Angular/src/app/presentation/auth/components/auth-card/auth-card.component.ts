import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-auth-card',
  standalone: true,
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="page-container py-10 sm:py-14">
      <div class="surface-card mx-auto w-full max-w-lg p-6 sm:p-8">
        <a
          routerLink="/"
          class="mb-6 inline-flex items-center gap-2 text-sm font-bold uppercase tracking-[0.2em] text-white"
        >
          <span
            class="inline-flex h-7 w-7 items-center justify-center rounded-md bg-indigo-500 text-xs font-black tracking-normal text-white"
            >C</span
          >
          Clip
        </a>

        <span class="badge mb-4">Account</span>
        <h1 class="text-2xl font-bold tracking-tight text-white sm:text-3xl">{{ title() }}</h1>
        @if (subtitle(); as description) {
          <p class="muted mt-2 text-sm leading-relaxed">{{ description }}</p>
        }

        <div class="mt-6">
          <ng-content />
        </div>

        <div class="mt-6 border-t border-white/5 pt-4 text-sm text-gray-400">
          <ng-content select="[auth-footer]" />
        </div>
      </div>
    </section>
  `,
})
export class AuthCardComponent {
  readonly title = input.required<string>();
  readonly subtitle = input<string>('');
}
