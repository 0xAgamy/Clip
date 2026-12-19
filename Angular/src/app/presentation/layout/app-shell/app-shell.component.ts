import {
  ChangeDetectionStrategy,
  Component,
  effect,
  HostListener,
  inject,
  signal,
  untracked,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  NavigationCancel,
  NavigationEnd,
  NavigationError,
  NavigationStart,
  Router,
  RouterLink,
  RouterLinkActive,
  RouterOutlet,
} from '@angular/router';
import { AuthFacade } from '@application/auth/auth.facade';
import { NotificationsFacade } from '@application/notifications/notifications.facade';
import { UsersFacade } from '@application/users/users.facade';
import { NotificationBellComponent } from '@presentation/notifications/components/notification-bell/notification-bell.component';
import { ToastHostComponent } from '@shared/ui/toast/toast-host.component';
import { ToastService } from '@shared/ui/toast/toast.service';
import { filter } from 'rxjs';

@Component({
  selector: 'app-shell',
  standalone: true,
  imports: [
    NotificationBellComponent,
    RouterLink,
    RouterLinkActive,
    RouterOutlet,
    ToastHostComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './app-shell.component.html',
})
export class AppShellComponent {
  protected readonly auth = inject(AuthFacade);
  private readonly users = inject(UsersFacade);
  private readonly notifications = inject(NotificationsFacade);
  private readonly toast = inject(ToastService);
  private readonly router = inject(Router);

  /** URL of an avatar that failed to load; falls back to the initial chip. */
  protected readonly avatarFailedFor = signal<string | null>(null);

  private profileRequestedForUserId: string | null = null;

  protected readonly menuOpen = signal(false);
  protected readonly accountMenuOpen = signal(false);
  protected readonly navigating = signal(false);

  constructor() {
    this.router.events
      .pipe(
        filter(
          (event) =>
            event instanceof NavigationStart ||
            event instanceof NavigationEnd ||
            event instanceof NavigationCancel ||
            event instanceof NavigationError,
        ),
        takeUntilDestroyed(),
      )
      .subscribe((event) => {
        if (event instanceof NavigationStart) {
          this.navigating.set(true);
          return;
        }

        this.navigating.set(false);
        if (event instanceof NavigationEnd) {
          this.menuOpen.set(false);
          this.accountMenuOpen.set(false);
        }
      });

    // The session user is rebuilt from JWT claims (which carry no avatar), so
    // load the profile once per signed-in user to surface name/avatar here.
    effect(() => {
      const userId = this.auth.user()?.id ?? null;

      untracked(() => {
        if (userId === null) {
          this.profileRequestedForUserId = null;
          void this.notifications.disconnect();
          return;
        }

        if (this.profileRequestedForUserId !== userId) {
          this.profileRequestedForUserId = userId;
          void this.users.loadProfile().catch(() => undefined);
          void this.notifications.loadInitial().catch(() => undefined);
          void this.notifications.connect();
        }
      });
    });

    effect(() => {
      const push = this.notifications.lastPush();

      if (push !== null) {
        untracked(() =>
          this.toast.show(push.message ?? 'You have a new notification.', 'info'),
        );
      }
    });
  }

  protected toggleAccountMenu(event: Event): void {
    event.stopPropagation();
    this.accountMenuOpen.update((open) => !open);
  }

  protected closeAccountMenu(): void {
    this.accountMenuOpen.set(false);
  }

  @HostListener('document:click', ['$event'])
  protected onDocumentClick(event: Event): void {
    if (!this.accountMenuOpen()) {
      return;
    }

    const target = event.target as HTMLElement | null;

    if (target?.closest('[data-account-menu]') === null) {
      this.accountMenuOpen.set(false);
    }
  }

  @HostListener('document:keydown.escape')
  protected onEscape(): void {
    this.accountMenuOpen.set(false);
    this.menuOpen.set(false);
  }

  protected async logout(): Promise<void> {
    this.menuOpen.set(false);
    this.accountMenuOpen.set(false);
    await this.auth.logout();
    await this.router.navigateByUrl('/');
  }
}
