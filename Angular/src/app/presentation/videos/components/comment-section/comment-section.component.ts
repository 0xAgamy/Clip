import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  input,
  signal,
  viewChildren,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthFacade } from '@application/auth/auth.facade';
import { toUserMessage } from '@application/common/to-user-message';
import { VideosFacade } from '@application/videos/videos.facade';
import { FormAlertComponent } from '@shared/ui/form-alert/form-alert.component';
import { CommentItemComponent, MAX_COMMENT_LENGTH } from '../comment-item/comment-item.component';

@Component({
  selector: 'app-comment-section',
  standalone: true,
  imports: [CommentItemComponent, FormAlertComponent, FormsModule, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './comment-section.component.html',
})
export class CommentSectionComponent {
  readonly publicId = input.required<string>();
  readonly videoOwnerId = input.required<string>();

  private readonly videos = inject(VideosFacade);
  private readonly auth = inject(AuthFacade);
  private readonly itemComponents = viewChildren(CommentItemComponent);

  protected readonly comments = this.videos.comments;
  protected readonly loading = this.videos.commentsLoading;
  protected readonly error = this.videos.commentsError;
  protected readonly hasMore = this.videos.commentsHasMore;
  protected readonly maxLength = MAX_COMMENT_LENGTH;

  protected readonly currentUserId = computed(() => this.auth.user()?.id ?? null);
  protected readonly isAuthenticated = computed(() => this.auth.isAuthenticated());
  protected readonly count = computed(() => {
    const comments = this.comments();

    return comments === null ? 0 : comments.totalCount;
  });

  protected readonly draft = signal('');
  protected readonly submitting = signal(false);
  protected readonly actionError = signal<string | null>(null);
  protected readonly savingCommentId = signal<number | null>(null);
  protected readonly deletingCommentId = signal<number | null>(null);

  protected readonly canSubmit = computed(() => {
    const value = this.draft().trim();

    return value.length > 0 && value.length <= MAX_COMMENT_LENGTH && !this.submitting();
  });

  protected canEditComment(authorId: string): boolean {
    return this.currentUserId() === authorId;
  }

  protected canDeleteComment(authorId: string): boolean {
    const userId = this.currentUserId();

    return userId !== null && (userId === authorId || userId === this.videoOwnerId());
  }

  protected async submit(): Promise<void> {
    const content = this.draft().trim();

    if (content.length === 0 || content.length > MAX_COMMENT_LENGTH || this.submitting()) {
      return;
    }

    this.submitting.set(true);
    this.actionError.set(null);

    try {
      await this.videos.createComment(this.publicId(), content);
      this.draft.set('');
    } catch (error) {
      this.actionError.set(toUserMessage(error, 'Unable to post your comment.'));
    } finally {
      this.submitting.set(false);
    }
  }

  protected async onCommentSaved(commentId: number, content: string): Promise<void> {
    this.savingCommentId.set(commentId);
    this.actionError.set(null);

    try {
      await this.videos.updateComment(this.publicId(), commentId, content);
      this.itemComponent(commentId)?.finishEditing();
    } catch (error) {
      this.actionError.set(toUserMessage(error, 'Unable to update your comment.'));
    } finally {
      this.savingCommentId.set(null);
    }
  }

  protected async onCommentDeleted(commentId: number): Promise<void> {
    this.deletingCommentId.set(commentId);
    this.actionError.set(null);

    try {
      await this.videos.deleteComment(this.publicId(), commentId);
    } catch (error) {
      this.actionError.set(toUserMessage(error, 'Unable to delete this comment.'));
      this.itemComponent(commentId)?.resetDeleteConfirmation();
    } finally {
      this.deletingCommentId.set(null);
    }
  }

  protected async loadMore(): Promise<void> {
    try {
      await this.videos.loadMoreComments(this.publicId());
    } catch {
      // The facade exposes the error on the comments signal.
    }
  }

  protected async retry(): Promise<void> {
    try {
      await this.videos.loadComments(this.publicId());
    } catch {
      // The facade exposes the error on the comments signal.
    }
  }

  private itemComponent(commentId: number): CommentItemComponent | undefined {
    return this.itemComponents().find((item) => item.comment().id === commentId);
  }
}
