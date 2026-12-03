import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { GamesFacade } from '@application/games/games.facade';
import { VideoUploadError } from '@application/videos/video-upload.errors';
import {
  validateThumbnailFile,
  validateVideoFile,
} from '@application/videos/video-upload.policy';
import {
  VideoUploadProgress,
  VideoUploadService,
} from '@application/videos/video-upload.service';
import { VideoVisibility } from '@domain/videos/video-enums';
import { FormAlertComponent } from '@shared/ui/form-alert/form-alert.component';
import { ToastService } from '@shared/ui/toast/toast.service';

type UploadPhase = 'selecting' | 'ready' | 'uploading' | 'failed';

@Component({
  selector: 'app-upload-page',
  standalone: true,
  imports: [FormAlertComponent, ReactiveFormsModule, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './upload-page.component.html',
})
export class UploadPageComponent {
  private readonly uploadService = inject(VideoUploadService);
  private readonly catalog = inject(GamesFacade);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(NonNullableFormBuilder);
  private readonly destroyRef = inject(DestroyRef);
  private readonly toast = inject(ToastService);
  private readonly videoPlayer = viewChild<ElementRef<HTMLVideoElement>>('videoPlayer');

  protected readonly games = this.catalog;
  protected readonly phase = signal<UploadPhase>('selecting');
  protected readonly videoFile = signal<File | null>(null);
  protected readonly thumbnailFile = signal<File | null>(null);
  protected readonly videoPreviewUrl = signal<string | null>(null);
  protected readonly thumbnailPreviewUrl = signal<string | null>(null);
  protected readonly isDragOver = signal(false);
  protected readonly progress = signal<VideoUploadProgress | null>(null);
  protected readonly formError = signal<string | null>(null);
  protected readonly uploading = computed(() => this.phase() === 'uploading');
  protected readonly form = this.formBuilder.group({
    title: ['', [Validators.required, Validators.maxLength(200)]],
    description: ['', [Validators.maxLength(5000)]],
    visibility: this.formBuilder.control<VideoVisibility>('public'),
    gameId: this.formBuilder.control<number | null>(null),
  });

  private abortController?: AbortController;
  private videoObjectUrl: string | null = null;
  private thumbnailObjectUrl: string | null = null;

  constructor() {
    void this.loadGames();

    this.destroyRef.onDestroy(() => {
      this.abortController?.abort();
      this.revokeObjectUrls();
    });
  }

  protected selectVideo(event: Event): void {
    if (this.uploading()) {
      return;
    }

    const file = readFile(event);
    if (!file) {
      return;
    }

    const error = validateVideoFile(file);
    if (error) {
      this.formError.set(error);
      return;
    }

    this.setVideoFile(file);
    this.formError.set(null);
    this.phase.set('ready');

    if (!this.form.controls.title.getRawValue().trim()) {
      this.form.controls.title.setValue(file.name.replace(/\.[^/.]+$/, ''));
    }
  }

  protected onDrop(event: DragEvent): void {
    event.preventDefault();
    this.isDragOver.set(false);
    this.selectVideo(event);
  }

  protected onDragOver(event: DragEvent): void {
    event.preventDefault();
    this.isDragOver.set(true);
  }

  protected selectThumbnail(event: Event): void {
    if (this.uploading()) {
      return;
    }

    const file = readFile(event);
    if (!file) {
      return;
    }

    const error = validateThumbnailFile(file);
    if (error) {
      this.formError.set(error);
      return;
    }

    this.setThumbnailFile(file);
    this.formError.set(null);
  }

  protected onVideoLoaded(): void {
    if (!this.thumbnailFile()) {
      void this.captureThumbnail();
    }
  }

  protected async captureThumbnail(): Promise<void> {
    const element = this.videoPlayer()?.nativeElement;
    if (!element || !element.videoWidth) {
      return;
    }

    try {
      const file = await captureThumbnailFile(element);
      if (file) {
        this.setThumbnailFile(file);
      }
    } catch {
      this.formError.set('Could not capture a thumbnail. Choose an image instead.');
    }
  }

  protected back(): void {
    if (this.uploading()) {
      return;
    }

    this.revokeObjectUrls();
    this.videoFile.set(null);
    this.thumbnailFile.set(null);
    this.progress.set(null);
    this.formError.set(null);
    this.form.reset({ title: '', description: '', visibility: 'public', gameId: null });
    this.phase.set('selecting');
  }

  protected async submit(): Promise<void> {
    if (this.uploading()) {
      return;
    }

    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const videoFile = this.videoFile();
    const thumbnailFile = this.thumbnailFile();
    if (!videoFile || !thumbnailFile) {
      this.formError.set('Choose a video and a thumbnail before uploading.');
      return;
    }

    const value = this.form.getRawValue();
    this.abortController = new AbortController();
    this.progress.set({ video: 0, thumbnail: 0, overall: 0 });
    this.formError.set(null);
    this.phase.set('uploading');

    try {
      const detail = await this.uploadService.upload(
        {
          videoFile,
          thumbnailFile,
          title: value.title.trim(),
          description: value.description.trim() || null,
          visibility: value.visibility,
          gameId: value.gameId,
        },
        {
          signal: this.abortController.signal,
          onProgress: (progress) => this.progress.set(progress),
        },
      );

      this.toast.show('Clip published.', 'success');
      await this.router.navigate(['/videos', detail.publicId]);
    } catch (error) {
      if (error instanceof VideoUploadError && error.kind === 'cancelled') {
        this.progress.set(null);
        this.phase.set('ready');
        return;
      }

      this.progress.set(null);
      this.phase.set('failed');
      this.formError.set(
        error instanceof VideoUploadError
          ? error.message
          : 'Upload failed. Please try again.',
      );
    } finally {
      this.abortController = undefined;
    }
  }

  protected cancel(): void {
    this.abortController?.abort();
  }

  private setVideoFile(file: File): void {
    if (this.videoObjectUrl) {
      URL.revokeObjectURL(this.videoObjectUrl);
    }

    this.videoObjectUrl = URL.createObjectURL(file);
    this.videoFile.set(file);
    this.videoPreviewUrl.set(this.videoObjectUrl);

    // A new video invalidates any thumbnail captured from the previous one.
    if (this.thumbnailObjectUrl) {
      URL.revokeObjectURL(this.thumbnailObjectUrl);
    }

    this.thumbnailObjectUrl = null;
    this.thumbnailFile.set(null);
    this.thumbnailPreviewUrl.set(null);
  }

  private setThumbnailFile(file: File): void {
    if (this.thumbnailObjectUrl) {
      URL.revokeObjectURL(this.thumbnailObjectUrl);
    }

    this.thumbnailObjectUrl = URL.createObjectURL(file);
    this.thumbnailFile.set(file);
    this.thumbnailPreviewUrl.set(this.thumbnailObjectUrl);
  }

  private revokeObjectUrls(): void {
    if (this.videoObjectUrl) {
      URL.revokeObjectURL(this.videoObjectUrl);
    }

    if (this.thumbnailObjectUrl) {
      URL.revokeObjectURL(this.thumbnailObjectUrl);
    }

    this.videoObjectUrl = null;
    this.thumbnailObjectUrl = null;
    this.videoPreviewUrl.set(null);
    this.thumbnailPreviewUrl.set(null);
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
  if (event instanceof DragEvent) {
    return event.dataTransfer?.files.item(0) ?? null;
  }

  const input = event.target as HTMLInputElement;
  const file = input.files?.item(0) ?? null;
  input.value = '';
  return file;
}

async function captureThumbnailFile(video: HTMLVideoElement): Promise<File | null> {
  if (!video.duration) {
    return null;
  }

  // 30% into the video usually lands on a representative frame.
  await seekTo(video, video.duration * 0.3);

  const maxWidth = 640;
  const scale = Math.min(1, maxWidth / video.videoWidth);
  const canvas = document.createElement('canvas');
  canvas.width = Math.round(video.videoWidth * scale);
  canvas.height = Math.round(video.videoHeight * scale);

  const context = canvas.getContext('2d');
  if (!context) {
    return null;
  }

  context.drawImage(video, 0, 0, canvas.width, canvas.height);

  const blob = await new Promise<Blob | null>((resolve) =>
    canvas.toBlob(resolve, 'image/jpeg', 0.85),
  );

  return blob ? new File([blob], 'thumbnail.jpg', { type: 'image/jpeg' }) : null;
}

function seekTo(video: HTMLVideoElement, seconds: number): Promise<void> {
  return new Promise((resolve) => {
    const onSeeked = (): void => {
      video.removeEventListener('seeked', onSeeked);
      resolve();
    };

    video.addEventListener('seeked', onSeeked);
    video.currentTime = seconds;
  });
}
