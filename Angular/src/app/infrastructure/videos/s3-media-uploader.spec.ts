import { vi } from 'vitest';
import { PresignedPost } from '@domain/videos/video-upload';
import { S3MediaUploader } from './s3-media-uploader';

const TARGET: PresignedPost = {
  url: 'https://storage.local/clips',
  fields: {
    key: 'videos/user/video.mp4',
    'Content-Type': 'video/mp4',
    policy: 'signed-policy',
  },
  expiresAtUtc: new Date(Date.now() + 60_000),
};

const FILE = new File(['video-bytes'], 'clip.mp4', { type: 'video/mp4' });

class FakeXhr {
  static instances: FakeXhr[] = [];

  upload = { onprogress: null as ((event: ProgressEvent) => void) | null };
  status = 204;
  responseText = '';
  onload: (() => void) | null = null;
  onerror: (() => void) | null = null;
  onabort: (() => void) | null = null;
  sentBody: FormData | null = null;
  open = vi.fn();
  send = vi.fn((body: FormData) => {
    this.sentBody = body;
  });
  abort = vi.fn(() => this.onabort?.());

  constructor() {
    FakeXhr.instances.push(this);
  }
}

describe('S3MediaUploader', () => {
  const uploader = new S3MediaUploader();

  beforeEach(() => {
    FakeXhr.instances = [];
    vi.stubGlobal('XMLHttpRequest', FakeXhr);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('posts the signed fields first and the file last', async () => {
    const promise = uploader.upload(TARGET, FILE);
    const xhr = FakeXhr.instances[0];

    expect(xhr.open).toHaveBeenCalledWith('POST', TARGET.url, true);
    expect(Array.from(xhr.sentBody?.keys() ?? [])).toEqual([
      'key',
      'Content-Type',
      'policy',
      'file',
    ]);

    xhr.onload?.();
    await expect(promise).resolves.toBeUndefined();
  });

  it('reports upload progress as a percentage', async () => {
    const onProgress = vi.fn();
    const promise = uploader.upload(TARGET, FILE, onProgress);
    const xhr = FakeXhr.instances[0];

    xhr.upload.onprogress?.({
      lengthComputable: true,
      loaded: 50,
      total: 100,
    } as ProgressEvent);

    expect(onProgress).toHaveBeenCalledWith(50);

    xhr.onload?.();
    await promise;
  });

  it('rejects with a dedicated error when storage rejects the upload', async () => {
    const promise = uploader.upload(TARGET, FILE);
    const xhr = FakeXhr.instances[0];

    xhr.status = 403;
    xhr.onload?.();

    await expect(promise).rejects.toMatchObject({ status: 403 });
  });

  it('aborts the request when the signal fires', async () => {
    const controller = new AbortController();
    const promise = uploader.upload(TARGET, FILE, undefined, controller.signal);
    const xhr = FakeXhr.instances[0];

    controller.abort();

    expect(xhr.abort).toHaveBeenCalled();
    await expect(promise).rejects.toThrow('Upload cancelled.');
  });
});
