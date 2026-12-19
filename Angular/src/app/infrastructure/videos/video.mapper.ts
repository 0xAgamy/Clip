import { PagedResult } from '@domain/common/paged-result';
import { VideoDetails } from '@domain/videos/video-details';
import { VideoSort, VideoStatus, VideoVisibility } from '@domain/videos/video-enums';
import { LikeResult, VideoComment } from '@domain/videos/video-engagement';
import { VideoSummary } from '@domain/videos/video-summary';
import { PresignedPost, VideoUploadTicket } from '@domain/videos/video-upload';
import { PagedResultContract } from '@infrastructure/http/paged-result.contract';
import {
  CommentContract,
  LikeResultContract,
  PresignedPostContract,
  VideoDetailsContract,
  VideoListItemContract,
  VideoUploadTicketContract,
} from './contracts/video.contracts';

const STATUS_BY_VALUE: Readonly<Record<number, VideoStatus>> = {
  0: 'pending-upload',
  1: 'processing',
  2: 'ready',
  3: 'failed',
};

const SORT_VALUE_BY_LABEL: Readonly<Record<VideoSort, number>> = {
  newest: 0,
  oldest: 1,
  'most-viewed': 2,
  'most-liked': 3,
};

export function toVideoStatus(value: number): VideoStatus {
  // An unknown status must never unlock playback.
  return STATUS_BY_VALUE[value] ?? 'failed';
}

export function toVideoVisibility(value: number): VideoVisibility {
  return value === 1 ? 'public' : 'private';
}

export function toVideoSortValue(sort: VideoSort | undefined): number {
  return sort === undefined ? SORT_VALUE_BY_LABEL.newest : SORT_VALUE_BY_LABEL[sort];
}

export function toVideoSummary(contract: VideoListItemContract): VideoSummary {
  return {
    publicId: contract.publicId,
    title: contract.title,
    thumbnailUrl: contract.thumbnailUrl,
    durationSeconds: contract.durationSeconds,
    viewCount: contract.viewCount,
    likeCount: contract.likeCount,
    commentCount: contract.commentCount,
    createdAt: new Date(contract.createdAt),
    visibility: toVideoVisibility(contract.visibility),
    ownerDisplayName: contract.ownerDisplayName,
    ownerProfileImageUrl: contract.ownerProfileImageUrl ?? null,
  };
}

export function toVideoPage(
  contract: PagedResultContract<VideoListItemContract>,
): PagedResult<VideoSummary> {
  return {
    items: contract.items.map(toVideoSummary),
    page: contract.page,
    pageSize: contract.pageSize,
    totalCount: contract.totalCount,
    totalPages: contract.totalPages,
  };
}

export function toVideoDetails(contract: VideoDetailsContract): VideoDetails {
  return {
    publicId: contract.publicId,
    title: contract.title,
    description: contract.description,
    videoUrl: contract.videoUrl,
    thumbnailUrl: contract.thumbnailUrl,
    previewUrl: contract.previewUrl,
    durationSeconds: contract.durationSeconds,
    sizeBytes: contract.sizeBytes,
    status: toVideoStatus(contract.status),
    visibility: toVideoVisibility(contract.visibility),
    viewCount: contract.viewCount,
    likeCount: contract.likeCount,
    likedByMe: contract.likedByMe ?? false,
    commentCount: contract.commentCount,
    createdAt: new Date(contract.createdAt),
    updatedAt: contract.updatedAt === null ? null : new Date(contract.updatedAt),
    owner: {
      userId: contract.owner.userId,
      displayName: contract.owner.displayName,
      profileImageUrl: contract.owner.profileImageUrl ?? null,
      followedByMe: contract.owner.followedByMe ?? false,
      followerCount: contract.owner.followerCount ?? 0,
    },
    game: contract.game === null ? null : { id: contract.game.id, name: contract.game.name },
    tags: contract.tags.map((tag) => ({ id: tag.id, name: tag.name })),
  };
}

export function toVideoUploadTicket(contract: VideoUploadTicketContract): VideoUploadTicket {
  return {
    publicId: contract.publicId,
    video: toPresignedPost(contract.video),
    thumbnail: toPresignedPost(contract.thumbnail),
    expiresAtUtc: new Date(contract.expiresAtUtc),
  };
}

export function toLikeResult(contract: LikeResultContract): LikeResult {
  return {
    liked: contract.liked,
    likeCount: contract.likeCount,
  };
}

export function toVideoComment(contract: CommentContract): VideoComment {
  return {
    id: contract.id,
    content: contract.content,
    createdAt: new Date(contract.createdAt),
    updatedAt: contract.updatedAt === null ? null : new Date(contract.updatedAt),
    author: {
      userId: contract.author.userId,
      displayName: contract.author.displayName,
      profileImageUrl: contract.author.profileImageUrl ?? null,
    },
  };
}

export function toCommentPage(
  contract: PagedResultContract<CommentContract>,
): PagedResult<VideoComment> {
  return {
    items: contract.items.map(toVideoComment),
    page: contract.page,
    pageSize: contract.pageSize,
    totalCount: contract.totalCount,
    totalPages: contract.totalPages,
  };
}

function toPresignedPost(contract: PresignedPostContract): PresignedPost {
  return {
    url: contract.url,
    fields: contract.fields,
    expiresAtUtc: new Date(contract.expiresAtUtc),
  };
}
