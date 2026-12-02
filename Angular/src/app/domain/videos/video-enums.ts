export type VideoStatus = 'pending-upload' | 'processing' | 'ready' | 'failed';

export type VideoVisibility = 'public' | 'private';

export type VideoSort = 'newest' | 'oldest' | 'most-viewed' | 'most-liked';

export const DEFAULT_VIDEO_SORT: VideoSort = 'newest';

export function isVideoPlayable(status: VideoStatus): boolean {
  return status === 'ready';
}
