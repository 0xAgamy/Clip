import { inject, Injectable } from '@angular/core';
import { VideoRepository } from '@application/videos/ports/video.repository';
import { PagedResult } from '@domain/common/paged-result';
import { VideoDetails } from '@domain/videos/video-details';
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
  CreateVideoUploadRequestContract,
  UpdateVideoRequestContract,
  VideoDetailsContract,
  VideoListItemContract,
  VideoUploadTicketContract,
} from './contracts/video.contracts';
import {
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

  async getUserVideos(
    userId: string,
    query: VideoQuery,
  ): Promise<PagedResult<VideoSummary>> {
    const contract = await this.api.get<PagedResultContract<VideoListItemContract>>(
      `/api/videos/users/${encodeURIComponent(userId)}`,
      toParams(query),
    );

    return toVideoPage(contract);
  }

  async getById(publicId: string): Promise<VideoDetails> {
    return toVideoDetails(
      await this.api.get<VideoDetailsContract>(`/api/videos/${publicId}`),
    );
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

  async delete(publicId: string): Promise<void> {
    await this.api.delete<null>(`/api/videos/${publicId}`);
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
  };
}

function toUploadRequest(
  input: CreateVideoUploadInput,
): CreateVideoUploadRequestContract {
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
