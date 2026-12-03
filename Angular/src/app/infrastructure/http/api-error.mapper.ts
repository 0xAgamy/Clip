import { HttpErrorResponse } from '@angular/common/http';
import { ApiError } from '@application/common/api-error';

interface ErrorEnvelope {
  readonly message?: unknown;
  readonly errors?: unknown;
}

const NETWORK_MESSAGE = 'Unable to reach the server. Check your connection and try again.';
const UNKNOWN_MESSAGE = 'Something went wrong. Please try again.';

export function toApiError(error: unknown): ApiError {
  if (error instanceof ApiError) {
    return error;
  }

  if (error instanceof HttpErrorResponse) {
    if (error.status === 0) {
      return new ApiError(0, NETWORK_MESSAGE);
    }

    const envelope = readErrorEnvelope(error.error);
    return new ApiError(
      error.status,
      readMessage(envelope) ?? fallbackMessage(error.status),
      readFieldErrors(envelope),
    );
  }

  return new ApiError(-1, error instanceof Error ? error.message : UNKNOWN_MESSAGE);
}

function readErrorEnvelope(body: unknown): ErrorEnvelope | null {
  if (typeof body === 'string') {
    try {
      return readErrorEnvelope(JSON.parse(body));
    } catch {
      return null;
    }
  }

  return typeof body === 'object' && body !== null ? (body as ErrorEnvelope) : null;
}

function readMessage(envelope: ErrorEnvelope | null): string | null {
  return typeof envelope?.message === 'string' && envelope.message.trim().length > 0
    ? envelope.message
    : null;
}

function readFieldErrors(
  envelope: ErrorEnvelope | null,
): Readonly<Record<string, readonly string[]>> {
  if (typeof envelope?.errors !== 'object' || envelope.errors === null) {
    return {};
  }

  const fieldErrors: Record<string, readonly string[]> = {};
  for (const [field, messages] of Object.entries(envelope.errors)) {
    if (Array.isArray(messages)) {
      fieldErrors[field] = messages.filter(
        (message): message is string => typeof message === 'string',
      );
    }
  }

  return fieldErrors;
}

function fallbackMessage(status: number): string {
  switch (status) {
    case 401:
      return 'Your session has expired. Please sign in again.';
    case 403:
      return 'You do not have permission to perform this action.';
    case 404:
      return 'The requested resource was not found.';
    case 409:
      return 'The request conflicts with the current state.';
    case 429:
      return 'Too many requests. Please wait and try again.';
    default:
      return status >= 500 ? 'The server could not complete the request.' : UNKNOWN_MESSAGE;
  }
}
