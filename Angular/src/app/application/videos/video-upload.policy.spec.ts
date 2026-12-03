import {
  MAX_THUMBNAIL_BYTES,
  MAX_VIDEO_BYTES,
  resolveThumbnailContentType,
  resolveVideoContentType,
  validateThumbnailFile,
  validateVideoFile,
} from './video-upload.policy';

describe('video upload policy', () => {
  it('resolves content types from extensions', () => {
    expect(resolveVideoContentType('CLIP.MP4')).toBe('video/mp4');
    expect(resolveVideoContentType('clip.mov')).toBe('video/quicktime');
    expect(resolveVideoContentType('clip.avi')).toBeNull();
    expect(resolveThumbnailContentType('thumb.JPEG')).toBe('image/jpeg');
    expect(resolveThumbnailContentType('thumb.gif')).toBeNull();
  });

  it('accepts a supported video within the size limit', () => {
    expect(validateVideoFile(file('clip.mp4', 1024))).toBeNull();
    expect(validateVideoFile(file('clip.webm', 1024))).toBeNull();
  });

  it('rejects unsupported or oversized videos', () => {
    expect(validateVideoFile(file('clip.avi', 1024))).toContain('MP4');
    expect(validateVideoFile(file('clip.mp4', MAX_VIDEO_BYTES + 1))).toContain('500 MB');
  });

  it('accepts a supported thumbnail within the size limit', () => {
    expect(validateThumbnailFile(file('thumb.png', 1024))).toBeNull();
  });

  it('rejects unsupported or oversized thumbnails', () => {
    expect(validateThumbnailFile(file('thumb.gif', 1024))).toContain('JPEG');
    expect(validateThumbnailFile(file('thumb.jpg', MAX_THUMBNAIL_BYTES + 1))).toContain('5 MB');
  });
});

function file(name: string, size: number): File {
  const created = new File([new Uint8Array(Math.min(size, 8))], name);
  Object.defineProperty(created, 'size', { value: size });
  return created;
}
