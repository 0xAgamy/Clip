import { VideoVisibility } from './video-enums';

export interface VideoSummary {
  readonly publicId: string;
  readonly title: string;
  readonly thumbnailUrl: string;
  readonly durationSeconds: number;
  readonly viewCount: number;
  readonly likeCount: number;
  readonly commentCount: number;
  readonly createdAt: Date;
  readonly visibility: VideoVisibility;
  readonly ownerDisplayName: string;
  readonly ownerProfileImageUrl: string | null;
}
