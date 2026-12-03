import { ApiError } from '@application/common/api-error';
import { toUserMessage } from './to-user-message';

describe('toUserMessage', () => {
  it('returns the API error message', () => {
    expect(toUserMessage(new ApiError(400, 'Invalid verification code.'))).toBe(
      'Invalid verification code.',
    );
  });

  it('falls back when the API error has no message', () => {
    expect(toUserMessage(new ApiError(500, '   '), 'Try again.')).toBe('Try again.');
  });

  it('falls back for unknown errors', () => {
    expect(toUserMessage(new Error('boom'), 'Try again.')).toBe('Try again.');
  });
});
