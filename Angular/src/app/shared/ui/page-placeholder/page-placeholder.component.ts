import { ChangeDetectionStrategy, Component, input } from '@angular/core';

@Component({
  selector: 'app-page-placeholder',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="page-container py-10 sm:py-14">
      <div class="surface-card mx-auto max-w-2xl p-8 text-center sm:p-10">
        @if (eyebrow(); as label) {
          <span class="badge mb-4">{{ label }}</span>
        }
        <h1 class="text-3xl font-bold tracking-tight text-white">{{ title() }}</h1>
        <p class="muted mx-auto mt-3 max-w-lg leading-relaxed">{{ description() }}</p>
        <div class="mt-7 flex flex-wrap justify-center gap-3">
          <ng-content />
        </div>
      </div>
    </section>
  `,
})
export class PagePlaceholderComponent {
  readonly title = input.required<string>();
  readonly description = input.required<string>();
  readonly eyebrow = input<string | null>(null);
}
