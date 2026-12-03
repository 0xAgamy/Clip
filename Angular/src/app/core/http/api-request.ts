/**
 * True when the URL targets the Clips API rather than an S3/MinIO presigned
 * upload or another third-party endpoint.
 */
export function isApiUrl(url: string, baseUrl: string): boolean {
  const normalizedBase = baseUrl.replace(/\/+$/, '');
  if (normalizedBase) {
    if (!url.startsWith(normalizedBase)) {
      return false;
    }

    const path = url.slice(normalizedBase.length);
    return path === '/api' || path.startsWith('/api/');
  }

  return /^\/?api(\/|$)/.test(url);
}
