import { Injectable, signal } from '@angular/core';

export type ToastTone = 'success' | 'error' | 'info';

export interface Toast {
  readonly id: number;
  readonly message: string;
  readonly tone: ToastTone;
}

const DEFAULT_DURATION_MS = 4000;

@Injectable({ providedIn: 'root' })
export class ToastService {
  private readonly nextId = signal(1);
  private readonly toastState = signal<readonly Toast[]>([]);

  readonly toasts = this.toastState.asReadonly();

  show(message: string, tone: ToastTone = 'info', durationMs = DEFAULT_DURATION_MS): void {
    const trimmed = message.trim();
    if (trimmed.length === 0) {
      return;
    }

    const id = this.nextId();
    this.nextId.set(id + 1);
    this.toastState.update((toasts) => [...toasts, { id, message: trimmed, tone }]);

    if (durationMs > 0) {
      setTimeout(() => this.dismiss(id), durationMs);
    }
  }

  dismiss(id: number): void {
    this.toastState.update((toasts) => toasts.filter((toast) => toast.id !== id));
  }
}
