import { PagedResult } from '@domain/common/paged-result';
import { VideoDetails } from '@domain/videos/video-details';
import { VideoQuery } from '@domain/videos/video-query';
import { VideoSummary } from '@domain/videos/video-summary';
import {
  CreateVideoUploadInput,
  UpdateVideoInput,
  VideoUploadTicket,
} from '@domain/videos/video-upload';

export abstract class VideoRepository {
  abstract getFeed(query: VideoQuery): Promise<PagedResult<VideoSummary>>;

  abstract getUserVideos(
    userId: string,
    query: VideoQuery,
  ): Promise<PagedResult<VideoSummary>>;

  abstract getById(publicId: string): Promise<VideoDetails>;

  abstract getRelated(publicId: string): Promise<readonly VideoSummary[]>;

  abstract createUpload(input: CreateVideoUploadInput): Promise<VideoUploadTicket>;

  abstract completeUpload(publicId: string): Promise<VideoDetails>;

  abstract update(publicId: string, input: UpdateVideoInput): Promise<VideoDetails>;

  abstract delete(publicId: string): Promise<void>;
}
