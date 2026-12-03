import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { ToastService, ToastTone } from './toast.service';

@Component({
  selector: 'app-toast-host',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div
      class="pointer-events-none fixed inset-x-4 bottom-4 z-[70] flex flex-col items-end gap-2 sm:left-auto sm:w-96"
      role="status"
      aria-live="polite"
    >
      @for (toast of service.toasts(); track toast.id) {
        <div
          [class]="
            'pointer-events-auto flex w-full items-start gap-3 rounded-xl px-4 py-3 text-sm shadow-2xl ring-1 ' +
            toneClass(toast.tone)
          "
        >
          <span class="material-icons text-base">{{ icon(toast.tone) }}</span>
          <p class="flex-1 leading-snug">{{ toast.message }}</p>
          <button
            type="button"
            class="rounded p-0.5 opacity-70 transition hover:opacity-100"
            aria-label="Dismiss notification"
            (click)="service.dismiss(toast.id)"
          >
            <span class="material-icons text-base">close</span>
          </button>
        </div>
      }
    </div>
  `,
})
export class ToastHostComponent {
  protected readonly service = inject(ToastService);

  protected toneClass(tone: ToastTone): string {
    switch (tone) {
      case 'success':
        return 'bg-emerald-500/15 text-emerald-100 ring-emerald-400/30';
      case 'error':
        return 'bg-red-500/15 text-red-100 ring-red-400/30';
      default:
        return 'bg-[#283046] text-gray-100 ring-white/10';
    }
  }

  protected icon(tone: ToastTone): string {
    switch (tone) {
      case 'success':
        return 'check_circle';
      case 'error':
        return 'error';
      default:
        return 'info';
    }
  }
}
