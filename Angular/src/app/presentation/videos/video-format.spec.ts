import {
  formatCount,
  formatDate,
  formatDuration,
  formatRelativeDate,
} from './video-format';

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

  it('formats recent dates relative to now', () => {
    const now = new Date('2026-12-02T12:00:00Z');

    expect(formatRelativeDate(new Date('2026-12-02T11:59:30Z'), now)).toBe('just now');
    expect(formatRelativeDate(new Date('2026-12-02T11:55:00Z'), now)).toMatch(/5 minutes ago/);
    expect(formatRelativeDate(new Date('2026-12-02T09:00:00Z'), now)).toMatch(/3 hours ago/);
    expect(formatRelativeDate(new Date('2026-11-29T12:00:00Z'), now)).toMatch(/3 days ago/);
  });

  it('falls back to an absolute date for older clips', () => {
    const now = new Date('2026-12-02T12:00:00Z');
    const old = new Date('2026-01-02T00:00:00Z');

    expect(formatRelativeDate(old, now)).toBe(formatDate(old));
  });
});
