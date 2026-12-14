import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { toUserMessage } from '@application/common/to-user-message';
import { UsersFacade } from '@application/users/users.facade';
import { UserSession } from '@domain/users/user-session';
import { FormAlertComponent } from '@shared/ui/form-alert/form-alert.component';
import { formatDate, formatRelativeDate } from '../../../videos/video-format';

@Component({
  selector: 'app-sessions-settings',
  standalone: true,
  imports: [FormAlertComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './sessions-settings.component.html',
})
export class SessionsSettingsComponent {
  private readonly users = inject(UsersFacade);
  private readonly router = inject(Router);

  protected readonly sessions = this.users.sessions;
  protected readonly loading = this.users.sessionsLoading;
  protected readonly error = this.users.sessionsError;

  protected readonly actionError = signal<string | null>(null);
  protected readonly revokingAll = signal(false);
  protected readonly confirmingRevokeAll = signal(false);
  protected readonly revokingDeviceId = signal<string | null>(null);

  protected deviceIcon(session: UserSession): string {
    switch (session.deviceType?.toLowerCase()) {
      case 'mobile':
        return 'smartphone';
      case 'tablet':
        return 'tablet_mac';
      case 'desktop':
        return 'computer';
      default:
        return 'devices';
    }
  }

  protected lastUsed(session: UserSession): string {
    return formatRelativeDate(session.lastUsedAtUtc);
  }

  protected lastUsedTitle(session: UserSession): string {
    return formatDate(session.lastUsedAtUtc);
  }

  protected expiresTitle(session: UserSession): string {
    return formatDate(session.expiresAtUtc);
  }

  protected async retry(): Promise<void> {
    try {
      await this.users.loadSessions();
    } catch {
      // The sessions error signal renders the failure.
    }
  }

  protected async revoke(session: UserSession): Promise<void> {
    if (this.revokingDeviceId() !== null) {
      return;
    }

    this.revokingDeviceId.set(session.deviceId);
    this.actionError.set(null);

    try {
      await this.users.revokeSession(session.deviceId);
    } catch (error) {
      this.actionError.set(toUserMessage(error, 'Unable to revoke that session.'));
    } finally {
      this.revokingDeviceId.set(null);
    }
  }

  protected async revokeAll(): Promise<void> {
    if (this.revokingAll()) {
      return;
    }

    this.revokingAll.set(true);
    this.actionError.set(null);

    try {
      await this.users.revokeAllSessions();
      await this.router.navigate(['/auth/login']);
    } catch (error) {
      this.actionError.set(toUserMessage(error, 'Unable to sign out of every session.'));
      this.confirmingRevokeAll.set(false);
    } finally {
      this.revokingAll.set(false);
    }
  }
}
