export interface VideoCommentAuthor {
  readonly userId: string;
  readonly displayName: string;
  readonly profileImageUrl: string | null;
}

export interface VideoComment {
  readonly id: number;
  readonly content: string;
  readonly createdAt: Date;
  readonly updatedAt: Date | null;
  readonly author: VideoCommentAuthor;
}

export interface LikeResult {
  readonly liked: boolean;
  readonly likeCount: number;
}

export interface CreateCommentInput {
  readonly content: string;
}

export interface UpdateCommentInput {
  readonly content: string;
}
