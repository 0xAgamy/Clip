import { validateAvatarFile } from './avatar-file.validation';

function file(name: string, size: number, type: string): File {
  return new File([new Uint8Array(size)], name, { type });
}

describe('validateAvatarFile', () => {
  it('accepts a small PNG', () => {
    expect(validateAvatarFile(file('avatar.png', 1024, 'image/png'))).toBeNull();
  });

  it('rejects an empty file', () => {
    expect(validateAvatarFile(file('avatar.png', 0, 'image/png'))).toContain('empty');
  });

  it('rejects a file over 5 MB', () => {
    const big = file('avatar.png', 5 * 1024 * 1024 + 1, 'image/png');

    expect(validateAvatarFile(big)).toContain('5 MB');
  });

  it('rejects unsupported types', () => {
    expect(validateAvatarFile(file('avatar.gif', 10, 'image/gif'))).toContain('JPG, PNG, or WebP');
  });

  it('rejects mismatched extensions', () => {
    expect(validateAvatarFile(file('avatar.txt', 10, 'image/png'))).toContain('.jpg');
  });
});
