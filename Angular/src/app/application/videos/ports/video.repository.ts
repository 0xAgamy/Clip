import { PagedResult } from '@domain/common/paged-result';
import { VideoDetails } from '@domain/videos/video-details';
import { VideoQuery } from '@domain/videos/video-query';
import {
  CreateCommentInput,
  LikeResult,
  UpdateCommentInput,
  VideoComment,
} from '@domain/videos/video-engagement';
import { VideoSummary } from '@domain/videos/video-summary';
import {
  CreateVideoUploadInput,
  UpdateVideoInput,
  VideoUploadTicket,
} from '@domain/videos/video-upload';

export abstract class VideoRepository {
  abstract getFeed(query: VideoQuery): Promise<PagedResult<VideoSummary>>;

  abstract getMyVideos(query: VideoQuery): Promise<PagedResult<VideoSummary>>;

  abstract getById(publicId: string): Promise<VideoDetails>;

  abstract getRelated(publicId: string): Promise<readonly VideoSummary[]>;

  abstract createUpload(input: CreateVideoUploadInput): Promise<VideoUploadTicket>;

  abstract completeUpload(publicId: string): Promise<VideoDetails>;

  abstract update(publicId: string, input: UpdateVideoInput): Promise<VideoDetails>;

  abstract replaceThumbnail(publicId: string, file: File): Promise<VideoDetails>;

  abstract delete(publicId: string): Promise<void>;

  abstract like(publicId: string): Promise<LikeResult>;

  abstract unlike(publicId: string): Promise<LikeResult>;

  abstract getComments(
    publicId: string,
    page: number,
    pageSize: number,
  ): Promise<PagedResult<VideoComment>>;

  abstract createComment(publicId: string, input: CreateCommentInput): Promise<VideoComment>;

  abstract updateComment(
    publicId: string,
    commentId: number,
    input: UpdateCommentInput,
  ): Promise<VideoComment>;

  abstract deleteComment(publicId: string, commentId: number): Promise<void>;
}
