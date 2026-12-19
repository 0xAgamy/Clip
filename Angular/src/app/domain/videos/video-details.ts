import { VideoStatus, VideoVisibility } from './video-enums';

export interface VideoOwner {
  readonly userId: string;
  readonly displayName: string;
  readonly profileImageUrl: string | null;
  readonly followedByMe: boolean;
  readonly followerCount: number;
}

export interface VideoGame {
  readonly id: number;
  readonly name: string;
}

export interface VideoTag {
  readonly id: number;
  readonly name: string;
}

export interface VideoDetails {
  readonly publicId: string;
  readonly title: string;
  readonly description: string | null;
  readonly videoUrl: string;
  readonly thumbnailUrl: string;
  readonly previewUrl: string | null;
  readonly durationSeconds: number;
  readonly sizeBytes: number;
  readonly status: VideoStatus;
  readonly visibility: VideoVisibility;
  readonly viewCount: number;
  readonly likeCount: number;
  readonly likedByMe: boolean;
  readonly commentCount: number;
  readonly createdAt: Date;
  readonly updatedAt: Date | null;
  readonly owner: VideoOwner;
  readonly game: VideoGame | null;
  readonly tags: readonly VideoTag[];
}
