import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export type FormAlertTone = 'error' | 'success' | 'info';

@Component({
  selector: 'app-form-alert',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (message(); as text) {
      <div
        class="mb-4 rounded-xl px-4 py-3 text-sm ring-1"
        [class]="toneClass()"
        role="alert"
      >
        {{ text }}
      </div>
    }
  `,
})
export class FormAlertComponent {
  readonly message = input<string | null>(null);
  readonly tone = input<FormAlertTone>('error');

  protected readonly toneClass = computed(() => {
    switch (this.tone()) {
      case 'success':
        return 'bg-emerald-500/10 text-emerald-300 ring-emerald-400/30';
      case 'info':
        return 'bg-indigo-500/10 text-indigo-200 ring-indigo-400/30';
      default:
        return 'bg-red-500/10 text-red-300 ring-red-400/30';
    }
  });
}
