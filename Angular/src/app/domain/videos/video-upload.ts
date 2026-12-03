import { VideoVisibility } from './video-enums';

export interface PresignedPost {
  readonly url: string;
  readonly fields: Readonly<Record<string, string>>;
  readonly expiresAtUtc: Date;
}

export interface VideoUploadTicket {
  readonly publicId: string;
  readonly video: PresignedPost;
  readonly thumbnail: PresignedPost;
  readonly expiresAtUtc: Date;
}

export interface CreateVideoUploadInput {
  readonly title: string;
  readonly description: string | null;
  readonly fileName: string;
  readonly sizeBytes: number;
  readonly contentType: string;
  readonly thumbnailFileName: string;
  readonly thumbnailSizeBytes: number;
  readonly thumbnailContentType: string;
  readonly visibility: VideoVisibility;
  readonly gameId: number | null;
}

export interface UpdateVideoInput {
  readonly title: string;
  readonly description: string | null;
  readonly visibility: VideoVisibility;
  readonly gameId: number | null;
}
