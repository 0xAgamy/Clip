/**
 * Versioned copies of the API's Video settings. The server stays authoritative;
 * these constants only give the user fast, local feedback.
 */
export const MAX_VIDEO_BYTES = 500 * 1024 * 1024;
export const MAX_THUMBNAIL_BYTES = 5 * 1024 * 1024;

const VIDEO_CONTENT_TYPES_BY_EXTENSION: Readonly<Record<string, string>> = {
  '.mp4': 'video/mp4',
  '.webm': 'video/webm',
  '.mov': 'video/quicktime',
};

const THUMBNAIL_CONTENT_TYPES_BY_EXTENSION: Readonly<Record<string, string>> = {
  '.jpg': 'image/jpeg',
  '.jpeg': 'image/jpeg',
  '.png': 'image/png',
};

export function resolveVideoContentType(fileName: string): string | null {
  return VIDEO_CONTENT_TYPES_BY_EXTENSION[extensionOf(fileName)] ?? null;
}

export function resolveThumbnailContentType(fileName: string): string | null {
  return THUMBNAIL_CONTENT_TYPES_BY_EXTENSION[extensionOf(fileName)] ?? null;
}

export function validateVideoFile(file: File): string | null {
  if (!resolveVideoContentType(file.name)) {
    return 'Choose an MP4, WebM, or MOV video.';
  }

  if (file.size <= 0) {
    return 'The selected video is empty.';
  }

  if (file.size > MAX_VIDEO_BYTES) {
    return 'The video must be 500 MB or smaller.';
  }

  return null;
}

export function validateThumbnailFile(file: File): string | null {
  if (!resolveThumbnailContentType(file.name)) {
    return 'Choose a JPEG or PNG thumbnail.';
  }

  if (file.size <= 0) {
    return 'The selected thumbnail is empty.';
  }

  if (file.size > MAX_THUMBNAIL_BYTES) {
    return 'The thumbnail must be 5 MB or smaller.';
  }

  return null;
}

function extensionOf(fileName: string): string {
  const dot = fileName.lastIndexOf('.');
  return dot >= 0 ? fileName.slice(dot).toLowerCase() : '';
}
