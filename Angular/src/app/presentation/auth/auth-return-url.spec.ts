import { DEFAULT_RETURN_URL, safeReturnUrl, withReturnUrl } from './auth-return-url';

describe('auth return URLs', () => {
  it('keeps safe internal paths', () => {
    expect(safeReturnUrl('/manage?sort=1')).toBe('/manage?sort=1');
  });

  it('rejects external and protocol-relative paths', () => {
    expect(safeReturnUrl('https://example.com')).toBe(DEFAULT_RETURN_URL);
    expect(safeReturnUrl('//example.com')).toBe(DEFAULT_RETURN_URL);
    expect(safeReturnUrl('/\\example.com')).toBe(DEFAULT_RETURN_URL);
    expect(safeReturnUrl(null)).toBe(DEFAULT_RETURN_URL);
  });

  it('adds returnUrl only when it differs from the default', () => {
    expect(withReturnUrl({ email: 'a@b.c' }, '/')).toEqual({ email: 'a@b.c' });
    expect(withReturnUrl({ email: 'a@b.c' }, '/manage')).toEqual({
      email: 'a@b.c',
      returnUrl: '/manage',
    });
  });
});
