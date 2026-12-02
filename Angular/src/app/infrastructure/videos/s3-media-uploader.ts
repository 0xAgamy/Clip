import { Injectable } from '@angular/core';
import { MediaUploader } from '@application/videos/ports/media-uploader';
import { MediaUploadError } from '@application/videos/video-upload.errors';
import { PresignedPost } from '@domain/videos/video-upload';

/**
 * Posts files straight to S3/MinIO with XMLHttpRequest:
 * - FormData is required so the browser adds the multipart boundary.
 * - Signed fields must be sent before the `file` field.
 * - XHR provides upload progress and abort, which HttpClient does not expose
 *   as cleanly for a presigned POST.
 */
@Injectable({ providedIn: 'root' })
export class S3MediaUploader implements MediaUploader {
  upload(
    target: PresignedPost,
    file: File,
    onProgress?: (percent: number) => void,
    signal?: AbortSignal,
  ): Promise<void> {
    return new Promise<void>((resolve, reject) => {
      const form = new FormData();
      for (const [key, value] of Object.entries(target.fields)) {
        form.append(key, value);
      }
      form.append('file', file);

      const xhr = new XMLHttpRequest();
      let settled = false;

      const cleanup = (): void => {
        signal?.removeEventListener('abort', onAbort);
      };

      const fail = (error: MediaUploadError): void => {
        if (settled) {
          return;
        }

        settled = true;
        cleanup();
        reject(error);
      };

      const succeed = (): void => {
        if (settled) {
          return;
        }

        settled = true;
        cleanup();
        resolve();
      };

      const onAbort = (): void => xhr.abort();

      if (signal?.aborted) {
        reject(new MediaUploadError(0, 'Upload cancelled.'));
        return;
      }

      xhr.open('POST', target.url, true);

      if (xhr.upload) {
        xhr.upload.onprogress = (event): void => {
          if (event.lengthComputable && event.total > 0) {
            onProgress?.(
              Math.min(100, Math.round((event.loaded / event.total) * 100)),
            );
          }
        };
      }

      xhr.onload = (): void => {
        if (xhr.status >= 200 && xhr.status < 300) {
          succeed();
          return;
        }

        fail(new MediaUploadError(xhr.status, uploadErrorMessage(xhr.status)));
      };

      xhr.onerror = (): void => {
        fail(
          new MediaUploadError(
            0,
            'Unable to reach file storage. Check your connection and try again.',
          ),
        );
      };

      xhr.onabort = (): void => {
        fail(new MediaUploadError(0, 'Upload cancelled.'));
      };

      signal?.addEventListener('abort', onAbort, { once: true });
      xhr.send(form);
    });
  }
}

function uploadErrorMessage(status: number): string {
  if (status === 400 || status === 413) {
    return 'The file was rejected by storage. Check its type and size.';
  }

  if (status === 403) {
    return 'The upload link is no longer valid. Start the upload again.';
  }

  return 'The file upload failed. Please try again.';
}
