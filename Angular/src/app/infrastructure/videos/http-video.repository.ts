import { inject, Injectable } from '@angular/core';
import { VideoRepository } from '@application/videos/ports/video.repository';
import { PagedResult } from '@domain/common/paged-result';
import { VideoDetails } from '@domain/videos/video-details';
import {
  CreateCommentInput,
  LikeResult,
  UpdateCommentInput,
  VideoComment,
} from '@domain/videos/video-engagement';
import { VideoQuery } from '@domain/videos/video-query';
import { VideoSummary } from '@domain/videos/video-summary';
import {
  CreateVideoUploadInput,
  UpdateVideoInput,
  VideoUploadTicket,
} from '@domain/videos/video-upload';
import { ApiClient, QueryParams } from '@infrastructure/http/api-client';
import { PagedResultContract } from '@infrastructure/http/paged-result.contract';
import {
  CommentContract,
  CreateCommentRequestContract,
  CreateVideoUploadRequestContract,
  LikeResultContract,
  UpdateCommentRequestContract,
  UpdateVideoRequestContract,
  VideoDetailsContract,
  VideoListItemContract,
  VideoUploadTicketContract,
} from './contracts/video.contracts';
import {
  toCommentPage,
  toLikeResult,
  toVideoComment,
  toVideoDetails,
  toVideoPage,
  toVideoSortValue,
  toVideoSummary,
  toVideoUploadTicket,
} from './video.mapper';

@Injectable({ providedIn: 'root' })
export class HttpVideoRepository implements VideoRepository {
  private readonly api = inject(ApiClient);

  async getFeed(query: VideoQuery): Promise<PagedResult<VideoSummary>> {
    const contract = await this.api.get<PagedResultContract<VideoListItemContract>>(
      '/api/videos',
      toParams(query),
    );

    return toVideoPage(contract);
  }

  async getMyVideos(query: VideoQuery): Promise<PagedResult<VideoSummary>> {
    const contract = await this.api.get<PagedResultContract<VideoListItemContract>>(
      '/api/videos/mine',
      toParams(query),
    );

    return toVideoPage(contract);
  }

  async getById(publicId: string): Promise<VideoDetails> {
    return toVideoDetails(await this.api.get<VideoDetailsContract>(`/api/videos/${publicId}`));
  }

  async getRelated(publicId: string): Promise<readonly VideoSummary[]> {
    const contracts = await this.api.get<readonly VideoListItemContract[]>(
      `/api/videos/${publicId}/related`,
    );

    return contracts.map(toVideoSummary);
  }

  async createUpload(input: CreateVideoUploadInput): Promise<VideoUploadTicket> {
    const contract = await this.api.post<VideoUploadTicketContract>(
      '/api/videos/uploads',
      toUploadRequest(input),
    );

    return toVideoUploadTicket(contract);
  }

  async completeUpload(publicId: string): Promise<VideoDetails> {
    return toVideoDetails(
      await this.api.post<VideoDetailsContract>(`/api/videos/${publicId}/complete`, {}),
    );
  }

  async update(publicId: string, input: UpdateVideoInput): Promise<VideoDetails> {
    const contract: UpdateVideoRequestContract = {
      title: input.title,
      description: input.description,
      // Always send visibility explicitly: the server default is Public.
      visibility: input.visibility === 'private' ? 2 : 1,
      gameId: input.gameId,
    };

    return toVideoDetails(
      await this.api.put<VideoDetailsContract>(`/api/videos/${publicId}`, contract),
    );
  }

  async replaceThumbnail(publicId: string, file: File): Promise<VideoDetails> {
    const form = new FormData();
    form.append('thumbnail', file, file.name);

    return toVideoDetails(
      await this.api.putForm<VideoDetailsContract>(`/api/videos/${publicId}/thumbnail`, form),
    );
  }

  async delete(publicId: string): Promise<void> {
    await this.api.delete<null>(`/api/videos/${publicId}`);
  }

  async like(publicId: string): Promise<LikeResult> {
    return toLikeResult(
      await this.api.post<LikeResultContract>(`/api/videos/${publicId}/like`, {}),
    );
  }

  async unlike(publicId: string): Promise<LikeResult> {
    return toLikeResult(await this.api.delete<LikeResultContract>(`/api/videos/${publicId}/like`));
  }

  async getComments(
    publicId: string,
    page: number,
    pageSize: number,
  ): Promise<PagedResult<VideoComment>> {
    const contract = await this.api.get<PagedResultContract<CommentContract>>(
      `/api/videos/${publicId}/comments`,
      { page, pageSize },
    );

    return toCommentPage(contract);
  }

  async createComment(publicId: string, input: CreateCommentInput): Promise<VideoComment> {
    const contract: CreateCommentRequestContract = { content: input.content };

    return toVideoComment(
      await this.api.post<CommentContract>(`/api/videos/${publicId}/comments`, contract),
    );
  }

  async updateComment(
    publicId: string,
    commentId: number,
    input: UpdateCommentInput,
  ): Promise<VideoComment> {
    const contract: UpdateCommentRequestContract = { content: input.content };

    return toVideoComment(
      await this.api.put<CommentContract>(
        `/api/videos/${publicId}/comments/${commentId}`,
        contract,
      ),
    );
  }

  async deleteComment(publicId: string, commentId: number): Promise<void> {
    await this.api.delete<null>(`/api/videos/${publicId}/comments/${commentId}`);
  }
}

function toParams(query: VideoQuery): QueryParams {
  return {
    page: query.page,
    pageSize: query.pageSize,
    search: query.search?.trim() || undefined,
    sort: toVideoSortValue(query.sort),
    gameId: query.gameId ?? undefined,
    tag: query.tag?.trim() || undefined,
    // Numeric .NET enum: 1 Public, 2 Private.
    visibility: query.visibility === 'private' ? 2 : query.visibility === 'public' ? 1 : undefined,
  };
}

function toUploadRequest(input: CreateVideoUploadInput): CreateVideoUploadRequestContract {
  return {
    title: input.title,
    description: input.description,
    fileName: input.fileName,
    sizeBytes: input.sizeBytes,
    contentType: input.contentType,
    thumbnailFileName: input.thumbnailFileName,
    thumbnailSizeBytes: input.thumbnailSizeBytes,
    thumbnailContentType: input.thumbnailContentType,
    visibility: input.visibility === 'private' ? 2 : 1,
    gameId: input.gameId,
  };
}
