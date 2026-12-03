import { ApiError } from './api-error';

const DEFAULT_MESSAGE = 'Something went wrong. Please try again.';

export function toUserMessage(error: unknown, fallback = DEFAULT_MESSAGE): string {
  if (error instanceof ApiError) {
    const message = error.message.trim();
    return message.length > 0 ? message : fallback;
  }

  return fallback;
}
