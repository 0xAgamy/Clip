import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  input,
  output,
  signal,
  untracked,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { VideoComment } from '@domain/videos/video-engagement';
import { formatDate, formatRelativeDate } from '../../video-format';

export const MAX_COMMENT_LENGTH = 1000;

@Component({
  selector: 'app-comment-item',
  standalone: true,
  imports: [FormsModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <article class="surface-card p-4">
      <div class="flex items-start gap-3">
        @if (hasAvatar()) {
          <img
            [src]="comment().author.profileImageUrl"
            [alt]="comment().author.displayName + ' avatar'"
            class="h-8 w-8 flex-none rounded-full object-cover"
            (error)="imageFailed.set(true)"
          />
        } @else {
          <span
            class="flex h-8 w-8 flex-none items-center justify-center rounded-full bg-indigo-500/20 text-xs font-bold uppercase text-indigo-300"
            aria-hidden="true"
          >
            {{ initial() }}
          </span>
        }

        <div class="min-w-0 flex-1">
          <div class="flex flex-wrap items-baseline gap-x-2 gap-y-0.5">
            <span class="text-sm font-semibold text-white">{{ comment().author.displayName }}</span>
            <span class="text-xs text-gray-500" [title]="createdTitle()">{{ created() }}</span>
            @if (comment().updatedAt) {
              <span class="text-xs text-gray-600">(edited)</span>
            }
          </div>

          @if (editing()) {
            <label class="sr-only" [attr.for]="'comment-edit-' + comment().id">
              Edit comment
            </label>
            <textarea
              [id]="'comment-edit-' + comment().id"
              class="input-field mt-2 resize-y"
              rows="3"
              [attr.maxlength]="maxLength"
              [(ngModel)]="draft"
            ></textarea>
            <p class="mt-1 text-right text-xs text-gray-500">
              {{ draft().trim().length }}/{{ maxLength }}
            </p>
            <div class="mt-2 flex flex-wrap gap-2">
              <button
                type="button"
                class="btn btn-ghost"
                [disabled]="!canSave() || saving()"
                (click)="save()"
              >
                {{ saving() ? 'Saving...' : 'Save' }}
              </button>
              <button
                type="button"
                class="btn btn-ghost"
                [disabled]="saving()"
                (click)="cancelEdit()"
              >
                Cancel
              </button>
            </div>
          } @else {
            <p class="mt-1 whitespace-pre-line break-words text-sm leading-relaxed text-gray-200">
              {{ comment().content }}
            </p>

            @if (canEdit() || canDelete()) {
              <div class="mt-2 flex flex-wrap gap-2">
                @if (canEdit()) {
                  <button type="button" class="btn btn-ghost" (click)="startEdit()">Edit</button>
                }

                @if (canDelete()) {
                  @if (confirmingDelete()) {
                    <button
                      type="button"
                      class="btn btn-danger"
                      [disabled]="deleting()"
                      (click)="confirmDelete()"
                    >
                      {{ deleting() ? 'Deleting...' : 'Confirm delete' }}
                    </button>
                    <button
                      type="button"
                      class="btn btn-ghost"
                      [disabled]="deleting()"
                      (click)="confirmingDelete.set(false)"
                    >
                      Cancel
                    </button>
                  } @else {
                    <button
                      type="button"
                      class="btn btn-ghost"
                      (click)="confirmingDelete.set(true)"
                    >
                      Delete
                    </button>
                  }
                }
              </div>
            }
          }
        </div>
      </div>
    </article>
  `,
})
export class CommentItemComponent {
  readonly comment = input.required<VideoComment>();
  readonly canEdit = input(false);
  readonly canDelete = input(false);
  readonly saving = input(false);
  readonly deleting = input(false);

  readonly saved = output<string>();
  readonly deleted = output<void>();

  protected readonly maxLength = MAX_COMMENT_LENGTH;
  protected readonly imageFailed = signal(false);
  private trackedAvatarUrl: string | null | undefined;
  protected readonly editing = signal(false);
  protected readonly confirmingDelete = signal(false);
  protected readonly draft = signal('');

  protected readonly hasAvatar = computed(
    () => this.comment().author.profileImageUrl !== null && !this.imageFailed(),
  );

  protected readonly initial = computed(() => this.comment().author.displayName.charAt(0) || '?');
  protected readonly created = computed(() => formatRelativeDate(this.comment().createdAt));
  protected readonly createdTitle = computed(() => formatDate(this.comment().createdAt));
  protected readonly canSave = computed(() => {
    const value = this.draft().trim();

    return value.length > 0 && value.length <= MAX_COMMENT_LENGTH;
  });

  constructor() {
    effect(() => {
      // A different comment (or a new avatar URL) gets a fresh load attempt.
      const url = this.comment().author.profileImageUrl;

      if (url !== this.trackedAvatarUrl) {
        this.trackedAvatarUrl = url;
        untracked(() => this.imageFailed.set(false));
      }
    });
  }

  protected startEdit(): void {
    this.draft.set(this.comment().content);
    this.editing.set(true);
  }

  protected cancelEdit(): void {
    this.editing.set(false);
    this.draft.set('');
  }

  protected save(): void {
    if (!this.canSave() || this.saving()) {
      return;
    }

    this.saved.emit(this.draft().trim());
  }

  protected confirmDelete(): void {
    if (this.deleting()) {
      return;
    }

    this.deleted.emit();
  }

  /** Lets the parent close the editor after a successful save. */
  finishEditing(): void {
    this.editing.set(false);
    this.draft.set('');
  }

  /** Lets the parent clear the confirmation after a successful delete. */
  resetDeleteConfirmation(): void {
    this.confirmingDelete.set(false);
  }
}
