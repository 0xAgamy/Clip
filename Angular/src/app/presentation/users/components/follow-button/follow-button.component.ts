import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { Router } from '@angular/router';
import { AuthFacade } from '@application/auth/auth.facade';
import { toUserMessage } from '@application/common/to-user-message';
import { UsersFacade } from '@application/users/users.facade';
import { FollowResult } from '@domain/users/user-follow';
import { withReturnUrl } from '@presentation/auth/auth-return-url';
import { ToastService } from '@shared/ui/toast/toast.service';
import { formatCount } from '../../../videos/video-format';

@Component({
  selector: 'app-follow-button',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (!isSelf()) {
      <button
        type="button"
        class="btn btn-ghost"
        [class.btn-primary]="following()"
        [attr.aria-pressed]="following()"
        [attr.aria-label]="
          following()
            ? 'Unfollow ' + displayName()
            : 'Follow ' + displayName()
        "
        [disabled]="pending()"
        (click)="toggle()"
      >
        <span class="material-icons text-base">{{
          following() ? 'person_remove' : 'person_add'
        }}</span>
        {{ following() ? 'Following' : 'Follow' }}
        @if (followerCount() !== null) {
          <span class="text-gray-400">&middot; {{ formattedCount() }} followers</span>
        }
      </button>
    }
  `,
})
export class FollowButtonComponent {
  readonly userId = input.required<string>();
  readonly displayName = input('');
  readonly followedByMe = input(false);
  readonly followerCount = input<number | null>(null);

  readonly changed = output<FollowResult>();

  private readonly users = inject(UsersFacade);
  private readonly auth = inject(AuthFacade);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);

  private readonly followingState = signal(false);
  private readonly followerCountState = signal<number | null>(null);
  protected readonly pending = signal(false);

  protected readonly following = this.followingState.asReadonly();
  protected readonly isSelf = computed(
    () => this.userId() !== '' && this.auth.user()?.id === this.userId(),
  );
  protected readonly formattedCount = computed(() =>
    formatCount(this.followerCountState() ?? 0),
  );

  constructor() {
    effect(() => {
      this.followingState.set(this.followedByMe());
    });

    effect(() => {
      const count = this.followerCount();
      if (count !== null) {
        this.followerCountState.set(count);
      }
    });
  }

  protected async toggle(): Promise<void> {
    if (this.pending() || this.isSelf()) {
      return;
    }

    if (!this.auth.isAuthenticated()) {
      await this.router.navigate(['/auth/login'], {
        queryParams: withReturnUrl({}, this.router.url),
      });
      return;
    }

    const targetUserId = this.userId();
    const previousFollowing = this.followingState();
    const previousCount = this.followerCountState();
    const optimisticFollowing = !previousFollowing;

    this.followingState.set(optimisticFollowing);
    if (previousCount !== null) {
      this.followerCountState.set(
        Math.max(0, previousCount + (optimisticFollowing ? 1 : -1)),
      );
    }
    this.pending.set(true);

    try {
      const result = optimisticFollowing
        ? await this.users.follow(targetUserId)
        : await this.users.unfollow(targetUserId);

      this.followingState.set(result.following);
      if (previousCount !== null) {
        this.followerCountState.set(result.followerCount);
      }
      this.changed.emit(result);
    } catch (error) {
      this.followingState.set(previousFollowing);
      this.followerCountState.set(previousCount);
      this.toast.show(
        toUserMessage(error, 'Unable to update your follow.'),
        'error',
      );
    } finally {
      this.pending.set(false);
    }
  }
}
