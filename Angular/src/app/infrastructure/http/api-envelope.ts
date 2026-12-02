export interface ApiEnvelope<T> {
  readonly data: T | null;
  readonly success: boolean;
  readonly message: string;
  readonly errors: Record<string, string[]> | null;
}
