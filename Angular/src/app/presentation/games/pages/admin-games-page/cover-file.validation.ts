const MAX_COVER_BYTES = 5 * 1024 * 1024;
const ALLOWED_COVER_TYPES: readonly string[] = [
  'image/jpeg',
  'image/png',
  'image/webp',
];
const ALLOWED_COVER_EXTENSIONS: readonly string[] = [
  '.jpg',
  '.jpeg',
  '.png',
  '.webp',
];

/** Matches the server-side ImageSettings accepted by the cover endpoint. */
export const COVER_FILE_ACCEPT = ALLOWED_COVER_TYPES.join(',');

export function validateCoverFile(file: File): string | null {
  if (file.size <= 0) {
    return 'The cover image is empty.';
  }

  if (file.size > MAX_COVER_BYTES) {
    return 'The cover image must not exceed 5 MB.';
  }

  if (!ALLOWED_COVER_TYPES.includes(file.type.toLowerCase())) {
    return 'Choose a JPG, PNG, or WebP image.';
  }

  const name = file.name.toLowerCase();
  if (!ALLOWED_COVER_EXTENSIONS.some((extension) => name.endsWith(extension))) {
    return 'The cover file must end in .jpg, .jpeg, .png, or .webp.';
  }

  return null;
}
