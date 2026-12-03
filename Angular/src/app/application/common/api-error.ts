export type ApiErrorKind =
  | 'validation'
  | 'unauthorized'
  | 'forbidden'
  | 'not-found'
  | 'conflict'
  | 'rate-limit'
  | 'network'
  | 'server'
  | 'unknown';

export class ApiError extends Error {
  constructor(
    readonly status: number,
    message: string,
    readonly fieldErrors: Readonly<Record<string, readonly string[]>> = {},
    private readonly explicitKind?: ApiErrorKind,
  ) {
    super(message);
    this.name = 'ApiError';
  }

  get kind(): ApiErrorKind {
    if (this.explicitKind) {
      return this.explicitKind;
    }

    switch (this.status) {
      case 0:
        return 'network';
      case 400:
      case 422:
        return 'validation';
      case 401:
        return 'unauthorized';
      case 403:
        return 'forbidden';
      case 404:
        return 'not-found';
      case 409:
        return 'conflict';
      case 429:
        return 'rate-limit';
      default:
        return this.status >= 500 ? 'server' : 'unknown';
    }
  }
}
