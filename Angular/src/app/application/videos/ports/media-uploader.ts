import { PresignedPost } from '@domain/videos/video-upload';

export abstract class MediaUploader {
  abstract upload(
    target: PresignedPost,
    file: File,
    onProgress?: (percent: number) => void,
    signal?: AbortSignal,
  ): Promise<void>;
}
