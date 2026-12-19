import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { AuthFacade } from '@application/auth/auth.facade';
import { UsersFacade } from '@application/users/users.facade';
import { FollowButtonComponent } from '@presentation/users/components/follow-button/follow-button.component';
import { FormAlertComponent } from '@shared/ui/form-alert/form-alert.component';

@Component({
  selector: 'app-follows-settings',
  standalone: true,
  imports: [FollowButtonComponent, FormAlertComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './follows-settings.component.html',
})
export class FollowsSettingsComponent {
  private readonly users = inject(UsersFacade);
  private readonly auth = inject(AuthFacade);

  protected readonly followers = this.users.followers;
  protected readonly followersLoading = this.users.followersLoading;
  protected readonly followersError = this.users.followersError;
  protected readonly following = this.users.following;
  protected readonly followingLoading = this.users.followingLoading;
  protected readonly followingError = this.users.followingError;

  protected readonly failedAvatarIds = signal<ReadonlySet<string>>(new Set());

  constructor() {
    void this.load();
  }

  protected markAvatarFailed(userId: string): void {
    this.failedAvatarIds.update((current) => new Set([...current, userId]));
  }

  protected hasAvatar(userId: string, profileImageUrl: string | null): boolean {
    return profileImageUrl !== null && !this.failedAvatarIds().has(userId);
  }

  protected async loadMoreFollowers(): Promise<void> {
    const userId = this.currentUserId();
    if (userId === null) {
      return;
    }

    try {
      await this.users.loadMoreFollowers(userId);
    } catch {
      // The followers error signal renders the failure.
    }
  }

  protected async loadMoreFollowing(): Promise<void> {
    const userId = this.currentUserId();
    if (userId === null) {
      return;
    }

    try {
      await this.users.loadMoreFollowing(userId);
    } catch {
      // The following error signal renders the failure.
    }
  }

  protected async retryFollowers(): Promise<void> {
    await this.loadKind('followers');
  }

  protected async retryFollowing(): Promise<void> {
    await this.loadKind('following');
  }

  private currentUserId(): string | null {
    return this.auth.user()?.id ?? this.users.profile()?.userId ?? null;
  }

  private async load(): Promise<void> {
    await this.loadKind('following');
    await this.loadKind('followers');
  }

  private async loadKind(kind: 'following' | 'followers'): Promise<void> {
    const userId = this.currentUserId();
    if (userId === null) {
      return;
    }

    try {
      if (kind === 'following') {
        await this.users.loadFollowing(userId);
      } else {
        await this.users.loadFollowers(userId);
      }
    } catch {
      // The section error signal renders the failure with a retry action.
    }
  }
}
