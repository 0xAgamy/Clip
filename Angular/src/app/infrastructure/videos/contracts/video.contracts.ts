export interface VideoListItemContract {
  readonly publicId: string;
  readonly title: string;
  readonly thumbnailUrl: string;
  readonly durationSeconds: number;
  readonly viewCount: number;
  readonly likeCount: number;
  readonly commentCount: number;
  readonly createdAt: string;
  /** Numeric .NET enum: 1 Public, 2 Private. */
  readonly visibility: number;
  readonly ownerDisplayName: string;
  readonly ownerProfileImageUrl: string | null;
}

export interface VideoOwnerContract {
  readonly userId: string;
  readonly displayName: string;
  readonly profileImageUrl: string | null;
  readonly followedByMe: boolean;
  readonly followerCount: number;
}

export interface VideoGameContract {
  readonly id: number;
  readonly name: string;
}

export interface VideoTagContract {
  readonly id: number;
  readonly name: string;
}

export interface VideoDetailsContract {
  readonly publicId: string;
  readonly title: string;
  readonly description: string | null;
  readonly videoUrl: string;
  readonly thumbnailUrl: string;
  readonly previewUrl: string | null;
  readonly durationSeconds: number;
  readonly sizeBytes: number;
  /** Numeric .NET enum: 0 PendingUpload, 1 Processing, 2 Ready, 3 Failed. */
  readonly status: number;
  /** Numeric .NET enum: 1 Public, 2 Private. */
  readonly visibility: number;
  readonly viewCount: number;
  readonly likeCount: number;
  readonly likedByMe: boolean;
  readonly commentCount: number;
  readonly createdAt: string;
  readonly updatedAt: string | null;
  readonly owner: VideoOwnerContract;
  readonly game: VideoGameContract | null;
  readonly tags: readonly VideoTagContract[];
}

export interface PresignedPostContract {
  readonly url: string;
  readonly fields: Readonly<Record<string, string>>;
  readonly expiresAtUtc: string;
}

export interface VideoUploadTicketContract {
  readonly publicId: string;
  readonly video: PresignedPostContract;
  readonly thumbnail: PresignedPostContract;
  readonly expiresAtUtc: string;
}

export interface CreateVideoUploadRequestContract {
  readonly title: string;
  readonly description: string | null;
  readonly fileName: string;
  readonly sizeBytes: number;
  readonly contentType: string;
  readonly thumbnailFileName: string;
  readonly thumbnailSizeBytes: number;
  readonly thumbnailContentType: string;
  readonly visibility: number;
  readonly gameId: number | null;
}

export interface UpdateVideoRequestContract {
  readonly title: string;
  readonly description: string | null;
  readonly visibility: number;
  readonly gameId: number | null;
}

export interface LikeResultContract {
  readonly liked: boolean;
  readonly likeCount: number;
}

export interface CommentAuthorContract {
  readonly userId: string;
  readonly displayName: string;
  readonly profileImageUrl: string | null;
}

export interface CommentContract {
  readonly id: number;
  readonly content: string;
  readonly createdAt: string;
  readonly updatedAt: string | null;
  readonly author: CommentAuthorContract;
}

export interface CreateCommentRequestContract {
  readonly content: string;
}

export interface UpdateCommentRequestContract {
  readonly content: string;
}
