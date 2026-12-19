const SEEK_TIMEOUT_MS = 5000;
const FRAME_TIMEOUT_MS = 500;

/**
 * Captures the video's current frame (or the frame at `seekFraction` of the
 * duration when given) as a JPEG file. Returns null when no frame can be
 * captured (e.g. unknown duration or canvas unsupported).
 */
export async function captureThumbnailFile(
  video: HTMLVideoElement,
  seekFraction?: number,
): Promise<File | null> {
  if (video.readyState < 1) {
    await waitForVideoEvent(video, 'loadedmetadata', SEEK_TIMEOUT_MS);
  }

  if (seekFraction !== undefined) {
    const duration = await resolveFiniteDuration(video);

    if (!duration || duration <= 0) {
      return null;
    }

    const target = Math.min(duration * seekFraction, Math.max(0, duration - 0.05));
    await seekVideoTo(video, target);
  } else if (video.readyState < 2) {
    // No frame data yet (e.g. preload="metadata" remote preview): wait for
    // the first frame instead of drawing an empty canvas.
    await waitForVideoEvent(video, 'loadeddata', SEEK_TIMEOUT_MS);
  }

  await nextPaintedFrame(video);

  if (!video.videoWidth || !video.videoHeight) {
    return null;
  }

  const maxWidth = 640;
  const scale = Math.min(1, maxWidth / video.videoWidth);
  const canvas = document.createElement('canvas');
  canvas.width = Math.round(video.videoWidth * scale);
  canvas.height = Math.round(video.videoHeight * scale);

  const context = canvas.getContext('2d');
  if (!context) {
    return null;
  }

  context.drawImage(video, 0, 0, canvas.width, canvas.height);

  const blob = await new Promise<Blob | null>((resolve) =>
    canvas.toBlob(resolve, 'image/jpeg', 0.85),
  );

  return blob ? new File([blob], 'thumbnail.jpg', { type: 'image/jpeg' }) : null;
}

export function seekVideoTo(
  video: HTMLVideoElement,
  seconds: number,
  timeoutMs = SEEK_TIMEOUT_MS,
): Promise<void> {
  if (video.readyState >= 2 && Math.abs(video.currentTime - seconds) < 0.05) {
    return Promise.resolve();
  }

  return new Promise<void>((resolve, reject) => {
    const cleanup = (): void => {
      clearTimeout(timer);
      video.removeEventListener('seeked', onSeeked);
      video.removeEventListener('error', onError);
    };
    const onSeeked = (): void => {
      cleanup();
      resolve();
    };
    const onError = (): void => {
      cleanup();
      reject(new Error('Video seek failed.'));
    };
    const timer = setTimeout(() => {
      cleanup();
      reject(new Error('Timed out seeking video frame.'));
    }, timeoutMs);

    video.addEventListener('seeked', onSeeked);
    video.addEventListener('error', onError);

    try {
      video.currentTime = seconds;
    } catch (error) {
      cleanup();
      reject(error);
    }
  });
}

/**
 * Some containers (notably WebM) report an infinite duration until the
 * browser has scanned the streams. Seeking far past the end forces a
 * `durationchange` with the real duration — the standard workaround.
 */
export function resolveFiniteDuration(
  video: HTMLVideoElement,
  timeoutMs = SEEK_TIMEOUT_MS,
): Promise<number | null> {
  if (Number.isFinite(video.duration)) {
    return Promise.resolve(video.duration);
  }

  return new Promise<number | null>((resolve) => {
    const cleanup = (): void => {
      clearTimeout(timer);
      video.removeEventListener('durationchange', onChange);
    };
    const finish = (): void => {
      cleanup();
      resolve(Number.isFinite(video.duration) ? video.duration : null);
    };
    const onChange = (): void => {
      if (Number.isFinite(video.duration)) {
        finish();
      }
    };
    const timer = setTimeout(finish, timeoutMs);

    video.addEventListener('durationchange', onChange);

    try {
      video.currentTime = Number.MAX_SAFE_INTEGER;
    } catch {
      // Setting currentTime can throw on some engines; the timeout resolves.
    }
  });
}

function waitForVideoEvent(
  video: HTMLVideoElement,
  event: 'loadedmetadata' | 'loadeddata',
  timeoutMs: number,
): Promise<void> {
  return new Promise<void>((resolve, reject) => {
    const cleanup = (): void => {
      clearTimeout(timer);
      video.removeEventListener(event, onEvent);
      video.removeEventListener('error', onError);
    };
    const onEvent = (): void => {
      cleanup();
      resolve();
    };
    const onError = (): void => {
      cleanup();
      reject(new Error('Video failed to load.'));
    };
    const timer = setTimeout(() => {
      cleanup();
      reject(new Error('Timed out waiting for video metadata.'));
    }, timeoutMs);

    video.addEventListener(event, onEvent);
    video.addEventListener('error', onError);
  });
}

function nextPaintedFrame(video: HTMLVideoElement): Promise<void> {
  const withFrameCallback = video as HTMLVideoElement & {
    requestVideoFrameCallback?: (
      callback: (now: number, metadata: unknown) => void,
    ) => number;
  };

  if (!withFrameCallback.requestVideoFrameCallback) {
    return new Promise<void>((resolve) => {
      requestAnimationFrame(() => requestAnimationFrame(() => resolve()));
    });
  }

  return new Promise<void>((resolve) => {
    let done = false;
    const finish = (): void => {
      if (!done) {
        done = true;
        resolve();
      }
    };

    withFrameCallback.requestVideoFrameCallback(() => finish());
    setTimeout(finish, FRAME_TIMEOUT_MS);
  });
}
