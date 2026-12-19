import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import { VideoDetails } from '@domain/videos/video-details';
import { VideoUploadTicket } from '@domain/videos/video-upload';
import { MediaUploader } from './ports/media-uploader';
import { VideoRepository } from './ports/video.repository';
import { MediaUploadError } from './video-upload.errors';
import { VideoUploadDraft, VideoUploadProgress, VideoUploadService } from './video-upload.service';

const PUBLIC_ID = '11111111-1111-1111-1111-111111111111';

const DETAILS: VideoDetails = {
  publicId: PUBLIC_ID,
  title: 'Clip',
  description: null,
  videoUrl: 'https://cdn/video.mp4',
  thumbnailUrl: 'https://cdn/thumb.jpg',
  previewUrl: null,
  durationSeconds: 0,
  sizeBytes: 100,
  status: 'ready',
  visibility: 'public',
  viewCount: 0,
  likeCount: 0,
  likedByMe: false,
  commentCount: 0,
  createdAt: new Date('2026-01-02T03:04:05Z'),
  updatedAt: null,
  owner: {
      userId: 'user-1',
      displayName: 'Ada',
      profileImageUrl: null,
      followedByMe: false,
      followerCount: 0,
    },
  game: null,
  tags: [],
};

const DRAFT: VideoUploadDraft = {
  videoFile: file('clip.mp4', 100, 'video/mp4'),
  thumbnailFile: file('thumb.jpg', 20, 'image/jpeg'),
  title: 'Clip',
  description: null,
  visibility: 'public',
  gameId: null,
};

type UploadImpl = (
  target: { readonly expiresAtUtc: Date },
  file: File,
  onProgress?: (percent: number) => void,
  signal?: AbortSignal,
) => Promise<void>;

describe('VideoUploadService', () => {
  it('uploads both files, completes, and reports progress', async () => {
    const { service, repository, uploader } = setup();
    const progress: VideoUploadProgress[] = [];

    const result = await service.upload(DRAFT, {
      onProgress: (value) => progress.push(value),
    });

    expect(result).toBe(DETAILS);
    expect(uploader.upload).toHaveBeenCalledTimes(2);
    expect(repository.createUpload).toHaveBeenCalledWith(
      expect.objectContaining({
        fileName: 'clip.mp4',
        contentType: 'video/mp4',
        thumbnailContentType: 'image/jpeg',
        visibility: 'public',
      }),
    );
    expect(repository.completeUpload).toHaveBeenCalledWith(PUBLIC_ID);
    expect(repository.delete).not.toHaveBeenCalled();
    expect(progress.at(-1)).toEqual({ video: 100, thumbnail: 100, overall: 100 });
  });

  it('rejects an unsupported file before asking the API for a ticket', async () => {
    const { service, repository } = setup();

    await expect(
      service.upload({ ...DRAFT, videoFile: file('clip.avi', 100, 'video/x-msvideo') }),
    ).rejects.toMatchObject({ kind: 'invalid-file' });

    expect(repository.createUpload).not.toHaveBeenCalled();
  });

  it('discards the pending video when the ticket already expired', async () => {
    const { service, repository, uploader } = setup({ expiresInMs: -1000 });

    await expect(service.upload(DRAFT)).rejects.toMatchObject({
      kind: 'expired-ticket',
    });

    expect(uploader.upload).not.toHaveBeenCalled();
    expect(repository.delete).toHaveBeenCalledWith(PUBLIC_ID);
  });

  it('discards the pending video and reports cancellation', async () => {
    const controller = new AbortController();
    controller.abort();

    const { service, repository } = setup({
      uploadImpl: (_target, _file, _onProgress, signal) =>
        signal?.aborted
          ? Promise.reject(new MediaUploadError(0, 'Upload cancelled.'))
          : Promise.resolve(),
    });

    await expect(service.upload(DRAFT, { signal: controller.signal })).rejects.toMatchObject({
      kind: 'cancelled',
    });

    expect(repository.delete).toHaveBeenCalledWith(PUBLIC_ID);
    expect(repository.completeUpload).not.toHaveBeenCalled();
  });

  it('maps a storage failure to an upload error and discards the pending video', async () => {
    const { service, repository } = setup({
      uploadImpl: () =>
        Promise.reject(new MediaUploadError(500, 'The file upload failed. Please try again.')),
    });

    await expect(service.upload(DRAFT)).rejects.toMatchObject({
      kind: 'upload-failed',
      message: 'The file upload failed. Please try again.',
    });

    expect(repository.delete).toHaveBeenCalledWith(PUBLIC_ID);
    expect(repository.completeUpload).not.toHaveBeenCalled();
  });
});

function setup(options: { expiresInMs?: number; uploadImpl?: UploadImpl } = {}) {
  const repository = {
    createUpload: vi.fn().mockResolvedValue(ticket(options.expiresInMs ?? 60_000)),
    completeUpload: vi.fn().mockResolvedValue(DETAILS),
    delete: vi.fn().mockResolvedValue(undefined),
  };

  const uploader = {
    upload: vi.fn(options.uploadImpl ?? (() => Promise.resolve())),
  };

  TestBed.configureTestingModule({
    providers: [
      VideoUploadService,
      { provide: VideoRepository, useValue: repository },
      { provide: MediaUploader, useValue: uploader },
    ],
  });

  return {
    service: TestBed.inject(VideoUploadService),
    repository,
    uploader,
  };
}

function ticket(expiresInMs: number): VideoUploadTicket {
  const expiresAtUtc = new Date(Date.now() + expiresInMs);

  return {
    publicId: PUBLIC_ID,
    video: {
      url: 'https://storage/bucket',
      fields: { key: 'videos/original.mp4' },
      expiresAtUtc,
    },
    thumbnail: {
      url: 'https://storage/bucket',
      fields: { key: 'videos/thumb.jpg' },
      expiresAtUtc,
    },
    expiresAtUtc,
  };
}

function file(name: string, size: number, type: string): File {
  const created = new File([new Uint8Array(Math.min(size, 8))], name, { type });
  Object.defineProperty(created, 'size', { value: size });
  return created;
}
