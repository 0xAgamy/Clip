import { formatCount, formatDate, formatDuration } from './video-format';

describe('video formatting', () => {
  it('formats known durations', () => {
    expect(formatDuration(65)).toBe('1:05');
    expect(formatDuration(3725)).toBe('1:02:05');
  });

  it('treats a zero duration as unknown', () => {
    expect(formatDuration(0)).toBe('--:--');
    expect(formatDuration(-5)).toBe('--:--');
  });

  it('formats large counts compactly', () => {
    expect(formatCount(1500)).toMatch(/^1[.,]?5K$/i);
  });

  it('formats dates without throwing', () => {
    expect(formatDate(new Date('2026-01-02T03:04:05Z')).length).toBeGreaterThan(0);
  });
});
