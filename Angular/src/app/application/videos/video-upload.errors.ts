export type VideoUploadErrorKind =
  | 'invalid-file'
  | 'expired-ticket'
  | 'upload-failed'
  | 'cancelled';

export class VideoUploadError extends Error {
  constructor(
    readonly kind: VideoUploadErrorKind,
    message: string,
  ) {
    super(message);
    this.name = 'VideoUploadError';
  }
}

export class MediaUploadError extends Error {
  constructor(
    readonly status: number,
    message: string,
  ) {
    super(message);
    this.name = 'MediaUploadError';
  }
}
