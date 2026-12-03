import { inject, Injectable } from '@angular/core';
import { toUserMessage } from '@application/common/to-user-message';
import { VideoDetails } from '@domain/videos/video-details';
import { VideoVisibility } from '@domain/videos/video-enums';
import { MediaUploader } from './ports/media-uploader';
import { VideoRepository } from './ports/video.repository';
import { MediaUploadError, VideoUploadError } from './video-upload.errors';
import {
  resolveThumbnailContentType,
  resolveVideoContentType,
  validateThumbnailFile,
  validateVideoFile,
} from './video-upload.policy';

export interface VideoUploadDraft {
  readonly videoFile: File;
  readonly thumbnailFile: File;
  readonly title: string;
  readonly description: string | null;
  readonly visibility: VideoVisibility;
  readonly gameId: number | null;
}

export interface VideoUploadProgress {
  readonly video: number;
  readonly thumbnail: number;
  readonly overall: number;
}

export interface VideoUploadOptions {
  readonly onProgress?: (progress: VideoUploadProgress) => void;
  readonly signal?: AbortSignal;
}

@Injectable({ providedIn: 'root' })
export class VideoUploadService {
  private readonly repository = inject(VideoRepository);
  private readonly uploader = inject(MediaUploader);

  /**
   * Creates a presigned ticket, uploads both files straight to storage, then
   * completes the upload. An aborted or failed attempt discards the pending
   * video so the per-user pending quota is not leaked.
   */
  async upload(
    draft: VideoUploadDraft,
    options: VideoUploadOptions = {},
  ): Promise<VideoDetails> {
    assertValidDraft(draft);

    const ticket = await this.repository.createUpload({
      title: draft.title,
      description: draft.description,
      fileName: draft.videoFile.name,
      sizeBytes: draft.videoFile.size,
      contentType: resolveVideoContentType(draft.videoFile.name) ?? draft.videoFile.type,
      thumbnailFileName: draft.thumbnailFile.name,
      thumbnailSizeBytes: draft.thumbnailFile.size,
      thumbnailContentType:
        resolveThumbnailContentType(draft.thumbnailFile.name) ??
        draft.thumbnailFile.type,
      visibility: draft.visibility,
      gameId: draft.gameId,
    });

    const controller = new AbortController();
    const unlinkAbort = forwardAbort(options.signal, controller);
    const videoBytes = draft.videoFile.size;
    const thumbnailBytes = draft.thumbnailFile.size;
    const totalBytes = Math.max(1, videoBytes + thumbnailBytes);
    let videoPercent = 0;
    let thumbnailPercent = 0;

    const report = (): void => {
      options.onProgress?.({
        video: videoPercent,
        thumbnail: thumbnailPercent,
        overall: Math.round(
          (videoBytes * videoPercent + thumbnailBytes * thumbnailPercent) / totalBytes,
        ),
      });
    };

    try {
      if (ticket.expiresAtUtc.getTime() <= Date.now()) {
        throw new VideoUploadError(
          'expired-ticket',
          'The upload link expired. Start the upload again.',
        );
      }

      await Promise.all([
        this.uploader.upload(
          ticket.video,
          draft.videoFile,
          (percent) => {
            videoPercent = percent;
            report();
          },
          controller.signal,
        ),
        this.uploader.upload(
          ticket.thumbnail,
          draft.thumbnailFile,
          (percent) => {
            thumbnailPercent = percent;
            report();
          },
          controller.signal,
        ),
      ]);

      options.onProgress?.({ video: 100, thumbnail: 100, overall: 100 });

      return await this.repository.completeUpload(ticket.publicId);
    } catch (error) {
      await this.discard(ticket.publicId);

      if (controller.signal.aborted) {
        throw new VideoUploadError('cancelled', 'Upload cancelled.');
      }

      if (error instanceof VideoUploadError) {
        throw error;
      }

      if (error instanceof MediaUploadError) {
        throw new VideoUploadError('upload-failed', error.message);
      }

      throw new VideoUploadError(
        'upload-failed',
        toUserMessage(error, 'The upload failed. Please try again.'),
      );
    } finally {
      unlinkAbort();
    }
  }

  private async discard(publicId: string): Promise<void> {
    try {
      await this.repository.delete(publicId);
    } catch {
      // Cleanup is best effort; the API expires pending uploads on its own.
    }
  }
}

function assertValidDraft(draft: VideoUploadDraft): void {
  const videoError = validateVideoFile(draft.videoFile);
  if (videoError) {
    throw new VideoUploadError('invalid-file', videoError);
  }

  const thumbnailError = validateThumbnailFile(draft.thumbnailFile);
  if (thumbnailError) {
    throw new VideoUploadError('invalid-file', thumbnailError);
  }
}

function forwardAbort(
  signal: AbortSignal | undefined,
  controller: AbortController,
): () => void {
  if (!signal) {
    return () => undefined;
  }

  if (signal.aborted) {
    controller.abort();
    return () => undefined;
  }

  const onAbort = (): void => controller.abort();
  signal.addEventListener('abort', onAbort, { once: true });
  return () => signal.removeEventListener('abort', onAbort);
}
