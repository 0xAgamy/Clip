const MAX_AVATAR_BYTES = 5 * 1024 * 1024;
const ALLOWED_AVATAR_TYPES: readonly string[] = ['image/jpeg', 'image/png', 'image/webp'];
const ALLOWED_AVATAR_EXTENSIONS: readonly string[] = ['.jpg', '.jpeg', '.png', '.webp'];

/** Matches the server-side ImageSettings accepted by the avatar endpoint. */
export const AVATAR_FILE_ACCEPT = ALLOWED_AVATAR_TYPES.join(',');

export function validateAvatarFile(file: File): string | null {
  if (file.size <= 0) {
    return 'The avatar image is empty.';
  }

  if (file.size > MAX_AVATAR_BYTES) {
    return 'The avatar image must not exceed 5 MB.';
  }

  if (!ALLOWED_AVATAR_TYPES.includes(file.type.toLowerCase())) {
    return 'Choose a JPG, PNG, or WebP image.';
  }

  const name = file.name.toLowerCase();
  if (!ALLOWED_AVATAR_EXTENSIONS.some((extension) => name.endsWith(extension))) {
    return 'The avatar file must end in .jpg, .jpeg, .png, or .webp.';
  }

  return null;
}
