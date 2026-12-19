import {
  captureThumbnailFile,
  resolveFiniteDuration,
  seekVideoTo,
} from './video-thumbnail-capture';

class FakeVideoElement {
  duration = 10;
  readyState = 4;
  videoWidth = 640;
  videoHeight = 360;
  autoSeek = true;
  onSeek: ((seconds: number) => void) | null = null;

  private currentTimeValue = 0;
  private readonly listeners = new Map<string, Set<() => void>>();

  get currentTime(): number {
    return this.currentTimeValue;
  }

  set currentTime(seconds: number) {
    this.currentTimeValue = seconds;
    this.onSeek?.(seconds);
    if (this.autoSeek) {
      queueMicrotask(() => this.emit('seeked'));
    }
  }

  addEventListener(type: string, callback: () => void): void {
    const listeners = this.listeners.get(type) ?? new Set<() => void>();
    listeners.add(callback);
    this.listeners.set(type, listeners);
  }

  removeEventListener(type: string, callback: () => void): void {
    this.listeners.get(type)?.delete(callback);
  }

  emit(type: string): void {
    for (const callback of [...(this.listeners.get(type) ?? [])]) {
      callback();
    }
  }

  asVideo(): HTMLVideoElement {
    return this as unknown as HTMLVideoElement;
  }
}

describe('video thumbnail capture helpers', () => {
  afterEach(() => {
    vi.useRealTimers();
  });

  it('seekVideoTo resolves when the seek completes', async () => {
    const video = new FakeVideoElement();

    await seekVideoTo(video.asVideo(), 3);

    expect(video.currentTime).toBe(3);
  });

  it('seekVideoTo resolves immediately when already at the target', async () => {
    const video = new FakeVideoElement();
    video.autoSeek = false;
    video.currentTime = 3;

    await expect(seekVideoTo(video.asVideo(), 3)).resolves.toBeUndefined();
  });

  it('seekVideoTo rejects instead of hanging when seeked never fires', async () => {
    vi.useFakeTimers();
    const video = new FakeVideoElement();
    video.autoSeek = false;

    const pending = seekVideoTo(video.asVideo(), 5, 1000);
    const assertion = expect(pending).rejects.toThrow('Timed out seeking');

    vi.advanceTimersByTime(1000);
    await assertion;
  });

  it('seekVideoTo rejects when the video errors', async () => {
    const video = new FakeVideoElement();
    video.autoSeek = false;

    const pending = seekVideoTo(video.asVideo(), 5);
    const assertion = expect(pending).rejects.toThrow('Video seek failed');

    video.emit('error');
    await assertion;
  });

  it('resolveFiniteDuration returns a finite duration directly', async () => {
    const video = new FakeVideoElement();
    video.duration = 42;

    await expect(resolveFiniteDuration(video.asVideo())).resolves.toBe(42);
  });

  it('resolveFiniteDuration recovers the duration of infinite-duration videos', async () => {
    const video = new FakeVideoElement();
    video.duration = Infinity;
    video.onSeek = (seconds) => {
      if (seconds > 1e12) {
        video.duration = 12.5;
        queueMicrotask(() => video.emit('durationchange'));
      }
    };

    await expect(resolveFiniteDuration(video.asVideo())).resolves.toBe(12.5);
  });

  it('captureThumbnailFile waits for frame data before drawing the current frame', async () => {
    const video = new FakeVideoElement();
    video.readyState = 1;

    const pending = captureThumbnailFile(video.asVideo());
    video.emit('loadeddata');

    // jsdom has no canvas 2d context, so capture ends as null — but only
    // after loadeddata instead of hanging or drawing an empty frame.
    await expect(pending).resolves.toBeNull();
  });

  it('resolveFiniteDuration gives up with null instead of hanging', async () => {
    vi.useFakeTimers();
    const video = new FakeVideoElement();
    video.duration = Infinity;
    video.autoSeek = false;

    const pending = resolveFiniteDuration(video.asVideo(), 2000);
    vi.advanceTimersByTime(2000);

    await expect(pending).resolves.toBeNull();
  });
});
