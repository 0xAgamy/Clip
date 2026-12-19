import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  effect,
  inject,
  input,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { toUserMessage } from '@application/common/to-user-message';
import { GamesFacade } from '@application/games/games.facade';
import { VideosFacade } from '@application/videos/videos.facade';
import { validateThumbnailFile } from '@application/videos/video-upload.policy';
import { VideoStatus, VideoVisibility } from '@domain/videos/video-enums';
import { FormAlertComponent } from '@shared/ui/form-alert/form-alert.component';
import { ToastService } from '@shared/ui/toast/toast.service';
import { formatCount, formatDuration, formatRelativeDate } from '../../video-format';
import { captureThumbnailFile } from '../../video-thumbnail-capture';

@Component({
  selector: 'app-edit-video-page',
  standalone: true,
  imports: [FormAlertComponent, ReactiveFormsModule, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './edit-video-page.component.html',
})
export class EditVideoPageComponent {
  readonly publicId = input.required<string>();

  private readonly videos = inject(VideosFacade);
  private readonly catalog = inject(GamesFacade);
  private readonly formBuilder = inject(NonNullableFormBuilder);
  private readonly toast = inject(ToastService);
  private readonly videoPlayer = viewChild<ElementRef<HTMLVideoElement>>('videoPlayer');

  protected readonly detail = this.videos.detail;
  protected readonly loading = this.videos.detailLoading;
  protected readonly error = this.videos.detailError;
  protected readonly games = this.catalog;

  protected readonly saving = signal(false);
  protected readonly thumbnailUploading = signal(false);
  protected readonly formError = signal<string | null>(null);
  protected readonly gameSearch = signal('');
  protected readonly form = this.formBuilder.group({
    title: ['', [Validators.required, Validators.maxLength(200)]],
    description: ['', [Validators.maxLength(5000)]],
    visibility: this.formBuilder.control<VideoVisibility>('public'),
    gameId: this.formBuilder.control<number | null>(null),
  });

  protected readonly filteredGames = computed(() => {
    const search = this.gameSearch().trim().toLowerCase();

    if (search.length === 0) {
      return this.games.games();
    }

    return this.games.games().filter((game) => game.name.toLowerCase().includes(search));
  });
  protected readonly selectedVisibility = computed(() => this.form.controls.visibility.value);

  constructor() {
    void this.loadGames();

    effect(() => {
      const publicId = this.publicId();
      untracked(() => void this.load(publicId));
    });
  }

  protected duration(seconds: number): string {
    return formatDuration(seconds);
  }

  protected created(date: Date): string {
    return formatRelativeDate(date);
  }

  protected count(value: number): string {
    return formatCount(value);
  }

  protected statusLabel(status: VideoStatus): string {
    switch (status) {
      case 'pending-upload':
        return 'Still uploading';
      case 'processing':
        return 'Processing';
      case 'failed':
        return 'Failed';
      default:
        return 'Ready';
    }
  }

  protected selectVisibility(visibility: VideoVisibility): void {
    const control = this.form.controls.visibility;
    control.setValue(visibility);
    control.markAsDirty();
  }

  protected selectGame(gameId: number | null): void {
    const control = this.form.controls.gameId;
    control.setValue(gameId);
    control.markAsDirty();
  }

  protected onGameSearch(event: Event): void {
    this.gameSearch.set((event.target as HTMLInputElement).value);
  }

  protected async onThumbnailSelected(event: Event): Promise<void> {
    const file = readFile(event);

    if (!file) {
      return;
    }

    const error = validateThumbnailFile(file);
    if (error) {
      this.toast.show(error, 'error');
      return;
    }

    await this.uploadThumbnail(file);
  }

  protected async captureThumbnail(): Promise<void> {
    const element = this.videoPlayer()?.nativeElement;

    if (!element) {
      this.toast.show('Play the clip first, then capture a frame.', 'error');
      return;
    }

    try {
      const file = await captureThumbnailFile(element);

      if (!file) {
        this.toast.show('Could not capture a thumbnail. Choose an image instead.', 'error');
        return;
      }

      await this.uploadThumbnail(file);
    } catch {
      this.toast.show('Could not capture a thumbnail. Choose an image instead.', 'error');
    }
  }

  private async uploadThumbnail(file: File): Promise<void> {
    const detail = this.detail();

    if (!detail || this.thumbnailUploading()) {
      return;
    }

    this.thumbnailUploading.set(true);

    try {
      await this.videos.replaceThumbnail(detail.publicId, file);
      this.toast.show('Thumbnail updated.', 'success');
    } catch (error) {
      this.toast.show(toUserMessage(error, 'Unable to update the thumbnail.'), 'error');
    } finally {
      this.thumbnailUploading.set(false);
    }
  }

  protected async save(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const detail = this.detail();
    if (!detail || this.saving()) {
      return;
    }

    const value = this.form.getRawValue();
    this.saving.set(true);
    this.formError.set(null);

    try {
      await this.videos.updateVideo(detail.publicId, {
        title: value.title.trim(),
        description: value.description.trim() || null,
        visibility: value.visibility,
        gameId: value.gameId,
      });

      this.toast.show('Clip updated.', 'success');
      this.form.markAsPristine();
    } catch (error) {
      this.formError.set(toUserMessage(error, 'Unable to update this clip.'));
    } finally {
      this.saving.set(false);
    }
  }

  private async load(publicId: string): Promise<void> {
    try {
      await this.videos.loadDetail(publicId);
      const detail = this.videos.detail();
      if (detail) {
        this.form.reset({
          title: detail.title,
          description: detail.description ?? '',
          visibility: detail.visibility,
          gameId: detail.game?.id ?? null,
        });
      }
    } catch {
      // The facade exposes the error message; the page only renders it.
    }
  }

  private async loadGames(): Promise<void> {
    try {
      await this.catalog.load();
    } catch {
      // The game selector simply renders without options.
    }
  }
}

function readFile(event: Event): File | null {
  const input = event.target as HTMLInputElement;
  const file = input.files?.item(0) ?? null;
  input.value = '';
  return file;
}
