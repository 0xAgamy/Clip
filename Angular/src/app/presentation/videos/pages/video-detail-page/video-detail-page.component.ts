import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  effect,
  inject,
  input,
  signal,
  untracked,
} from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AuthFacade } from '@application/auth/auth.facade';
import { toUserMessage } from '@application/common/to-user-message';
import { VideosFacade } from '@application/videos/videos.facade';
import { withReturnUrl } from '@presentation/auth/auth-return-url';
import { FollowButtonComponent } from '@presentation/users/components/follow-button/follow-button.component';
import { CommentSectionComponent } from '@presentation/videos/components/comment-section/comment-section.component';
import { VideoCardComponent } from '@presentation/videos/components/video-card/video-card.component';
import { FormAlertComponent } from '@shared/ui/form-alert/form-alert.component';
import { ToastService } from '@shared/ui/toast/toast.service';
import { formatCount, formatDate, formatDuration, formatRelativeDate } from '../../video-format';

@Component({
  selector: 'app-video-detail-page',
  standalone: true,
  imports: [
    CommentSectionComponent,
    FollowButtonComponent,
    FormAlertComponent,
    RouterLink,
    VideoCardComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './video-detail-page.component.html',
})
export class VideoDetailPageComponent {
  readonly publicId = input.required<string>();

  private readonly videos = inject(VideosFacade);
  private readonly auth = inject(AuthFacade);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly toast = inject(ToastService);

  protected readonly detail = this.videos.detail;
  protected readonly related = this.videos.related;
  protected readonly loading = this.videos.detailLoading;
  protected readonly error = this.videos.detailError;

  protected readonly isOwner = computed(() => {
    const detail = this.detail();
    const user = this.auth.user();
    return detail !== null && user !== null && detail.owner.userId === user.id;
  });
  protected readonly duration = computed(() => formatDuration(this.detail()?.durationSeconds ?? 0));
  protected readonly created = computed(() => {
    const detail = this.detail();
    return detail === null ? '' : formatRelativeDate(detail.createdAt);
  });
  protected readonly createdTitle = computed(() => {
    const detail = this.detail();
    return detail === null ? '' : formatDate(detail.createdAt);
  });
  protected readonly views = computed(() => formatCount(this.detail()?.viewCount ?? 0));
  protected readonly likes = computed(() => formatCount(this.detail()?.likeCount ?? 0));
  protected readonly likedByMe = computed(() => this.detail()?.likedByMe ?? false);

  protected readonly ownerImageFailed = signal(false);
  private trackedOwnerAvatarUrl: string | null | undefined;
  protected readonly hasOwnerAvatar = computed(
    () => this.detail()?.owner.profileImageUrl != null && !this.ownerImageFailed(),
  );

  protected readonly confirmingDelete = signal(false);
  protected readonly likePending = signal(false);
  protected readonly deleting = signal(false);
  protected readonly actionError = signal<string | null>(null);

  constructor() {
    effect(() => {
      const publicId = this.publicId();
      untracked(() => void this.load(publicId));
    });

    effect(() => {
      const url = this.detail()?.owner.profileImageUrl ?? null;

      if (url !== this.trackedOwnerAvatarUrl) {
        this.trackedOwnerAvatarUrl = url;
        untracked(() => this.ownerImageFailed.set(false));
      }
    });

    this.destroyRef.onDestroy(() => this.videos.clearDetail());
  }

  protected async copyLink(): Promise<void> {
    try {
      await navigator.clipboard.writeText(window.location.href);
      this.toast.show('Link copied.', 'success');
    } catch {
      this.toast.show('Could not copy the link.', 'error');
    }
  }

  protected async toggleLike(): Promise<void> {
    const detail = this.detail();

    if (!detail || this.likePending()) {
      return;
    }

    if (!this.auth.isAuthenticated()) {
      await this.router.navigate(['/auth/login'], {
        queryParams: withReturnUrl({}, `/videos/${detail.publicId}`),
      });
      return;
    }

    this.likePending.set(true);
    this.actionError.set(null);

    try {
      await this.videos.toggleLike(detail.publicId);
    } catch (error) {
      this.actionError.set(toUserMessage(error, 'Unable to update your like.'));
    } finally {
      this.likePending.set(false);
    }
  }

  protected async confirmDelete(): Promise<void> {
    const detail = this.detail();
    if (!detail || this.deleting()) {
      return;
    }

    this.deleting.set(true);
    this.actionError.set(null);

    try {
      await this.videos.deleteVideo(detail.publicId);
      this.toast.show('Clip deleted.', 'success');
      await this.router.navigateByUrl('/manage');
    } catch (error) {
      this.actionError.set(toUserMessage(error, 'Unable to delete this clip.'));
      this.confirmingDelete.set(false);
    } finally {
      this.deleting.set(false);
    }
  }

  private async load(publicId: string): Promise<void> {
    try {
      await this.videos.loadDetail(publicId);
      await this.videos.loadRelated(publicId);
    } catch {
      // The facade exposes the error message; the page only renders it.
    }

    try {
      await this.videos.loadComments(publicId);
    } catch {
      // The comment section renders its own error with a retry action.
    }
  }
}
