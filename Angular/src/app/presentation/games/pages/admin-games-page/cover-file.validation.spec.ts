import { COVER_FILE_ACCEPT, validateCoverFile } from './cover-file.validation';

describe('validateCoverFile', () => {
  it('accepts the supported image types', () => {
    for (const [name, type] of [
      ['cover.jpg', 'image/jpeg'],
      ['cover.jpeg', 'image/jpeg'],
      ['cover.png', 'image/png'],
      ['cover.webp', 'image/webp'],
    ] as const) {
      expect(validateCoverFile(file(name, type, 1024))).toBeNull();
    }
  });

  it('rejects an empty file', () => {
    expect(validateCoverFile(file('cover.png', 'image/png', 0))).toBe(
      'The cover image is empty.',
    );
  });

  it('rejects a file over five megabytes', () => {
    expect(
      validateCoverFile(file('cover.png', 'image/png', 5 * 1024 * 1024 + 1)),
    ).toBe('The cover image must not exceed 5 MB.');
  });

  it('rejects an unsupported content type', () => {
    expect(validateCoverFile(file('cover.gif', 'image/gif', 1024))).toBe(
      'Choose a JPG, PNG, or WebP image.',
    );
  });

  it('rejects a supported type with the wrong extension', () => {
    expect(validateCoverFile(file('cover.txt', 'image/png', 1024))).toBe(
      'The cover file must end in .jpg, .jpeg, .png, or .webp.',
    );
  });

  it('offers the same types in the file picker', () => {
    expect(COVER_FILE_ACCEPT).toBe('image/jpeg,image/png,image/webp');
  });
});

function file(name: string, type: string, size: number): File {
  return { name, type, size } as File;
}
