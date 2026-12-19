import { computed, inject, Injectable, signal } from '@angular/core';
import { toUserMessage } from '@application/common/to-user-message';
import { PagedResult } from '@domain/common/paged-result';
import { VideoDetails } from '@domain/videos/video-details';
import { VideoComment } from '@domain/videos/video-engagement';
import { VideoQuery } from '@domain/videos/video-query';
import { VideoSummary } from '@domain/videos/video-summary';
import { UpdateVideoInput } from '@domain/videos/video-upload';
import { VideoRepository } from './ports/video.repository';

@Injectable({ providedIn: 'root' })
export class VideosFacade {
  private readonly repository = inject(VideoRepository);

  private readonly feedState = signal<PagedResult<VideoSummary> | null>(null);
  private readonly feedLoadingState = signal(false);
  private readonly feedErrorState = signal<string | null>(null);
  private readonly mineState = signal<PagedResult<VideoSummary> | null>(null);
  private readonly mineLoadingState = signal(false);
  private readonly mineErrorState = signal<string | null>(null);
  private readonly detailState = signal<VideoDetails | null>(null);
  private readonly detailLoadingState = signal(false);
  private readonly detailErrorState = signal<string | null>(null);
  private readonly relatedState = signal<readonly VideoSummary[]>([]);
  private readonly commentsState = signal<PagedResult<VideoComment> | null>(null);
  private readonly commentsLoadingState = signal(false);
  private readonly commentsErrorState = signal<string | null>(null);

  /** Guards each view from slow responses to an older query. */
  private feedSequence = 0;
  private mineSequence = 0;
  private detailSequence = 0;
  private commentsSequence = 0;

  readonly feed = this.feedState.asReadonly();
  readonly feedLoading = this.feedLoadingState.asReadonly();
  readonly feedError = this.feedErrorState.asReadonly();
  readonly mine = this.mineState.asReadonly();
  readonly mineLoading = this.mineLoadingState.asReadonly();
  readonly mineError = this.mineErrorState.asReadonly();
  readonly detail = this.detailState.asReadonly();
  readonly detailLoading = this.detailLoadingState.asReadonly();
  readonly detailError = this.detailErrorState.asReadonly();
  readonly related = this.relatedState.asReadonly();
  readonly comments = this.commentsState.asReadonly();
  readonly commentsLoading = this.commentsLoadingState.asReadonly();
  readonly commentsError = this.commentsErrorState.asReadonly();
  readonly commentsHasMore = computed(() => {
    const comments = this.commentsState();

    return comments !== null && comments.items.length < comments.totalCount;
  });

  async loadFeed(query: VideoQuery = {}, append = false): Promise<void> {
    const sequence = ++this.feedSequence;
    this.feedLoadingState.set(true);
    this.feedErrorState.set(null);

    try {
      const result = await this.repository.getFeed(query);
      if (sequence !== this.feedSequence) {
        return;
      }

      if (append) {
        const current = this.feedState();
        const knownIds = new Set((current?.items ?? []).map((item) => item.publicId));

        this.feedState.set({
          ...result,
          items: [
            ...(current?.items ?? []),
            ...result.items.filter((item) => !knownIds.has(item.publicId)),
          ],
        });
      } else {
        this.feedState.set(result);
      }
    } catch (error) {
      if (sequence !== this.feedSequence) {
        return;
      }

      this.feedErrorState.set(toUserMessage(error, 'Unable to load the clip feed.'));
      throw error;
    } finally {
      if (sequence === this.feedSequence) {
        this.feedLoadingState.set(false);
      }
    }
  }

  async loadMine(query: VideoQuery = {}, append = false): Promise<void> {
    const sequence = ++this.mineSequence;
    this.mineLoadingState.set(true);
    this.mineErrorState.set(null);

    try {
      const result = await this.repository.getMyVideos(query);
      if (sequence !== this.mineSequence) {
        return;
      }

      if (append) {
        const current = this.mineState();
        const knownIds = new Set((current?.items ?? []).map((item) => item.publicId));

        this.mineState.set({
          ...result,
          items: [
            ...(current?.items ?? []),
            ...result.items.filter((item) => !knownIds.has(item.publicId)),
          ],
        });
      } else {
        this.mineState.set(result);
      }
    } catch (error) {
      if (sequence !== this.mineSequence) {
        return;
      }

      this.mineErrorState.set(toUserMessage(error, 'Unable to load your clips.'));
      throw error;
    } finally {
      if (sequence === this.mineSequence) {
        this.mineLoadingState.set(false);
      }
    }
  }

  async loadDetail(publicId: string): Promise<void> {
    const sequence = ++this.detailSequence;
    this.detailLoadingState.set(true);
    this.detailErrorState.set(null);
    this.detailState.set(null);
    this.relatedState.set([]);
    this.commentsState.set(null);
    this.commentsErrorState.set(null);

    try {
      const detail = await this.repository.getById(publicId);
      if (sequence !== this.detailSequence) {
        return;
      }

      this.detailState.set(detail);
    } catch (error) {
      if (sequence !== this.detailSequence) {
        return;
      }

      this.detailErrorState.set(toUserMessage(error, 'Unable to load this clip.'));
      throw error;
    } finally {
      if (sequence === this.detailSequence) {
        this.detailLoadingState.set(false);
      }
    }
  }

  async loadRelated(publicId: string): Promise<void> {
    try {
      this.relatedState.set(await this.repository.getRelated(publicId));
    } catch {
      // Related clips are optional; the page still renders without them.
      this.relatedState.set([]);
    }
  }

  async updateVideo(publicId: string, input: UpdateVideoInput): Promise<VideoDetails> {
    await this.repository.update(publicId, input);

    // The API may return a stale game on update, so refetch the details.
    const detail = await this.repository.getById(publicId);
    this.detailState.set(detail);
    return detail;
  }

  async replaceThumbnail(publicId: string, file: File): Promise<VideoDetails> {
    const result = await this.repository.replaceThumbnail(publicId, file);

    const detail = this.detailState();
    if (detail !== null && detail.publicId === publicId) {
      this.detailState.set(result);
    }

    this.feedState.set(withThumbnailUrl(this.feedState(), publicId, result.thumbnailUrl));
    this.mineState.set(withThumbnailUrl(this.mineState(), publicId, result.thumbnailUrl));

    return result;
  }

  async deleteVideo(publicId: string): Promise<void> {
    await this.repository.delete(publicId);
    this.removeFromFeed(publicId);
  }

  async loadComments(publicId: string): Promise<void> {
    await this.fetchComments(publicId, 1, false);
  }

  async loadMoreComments(publicId: string): Promise<void> {
    const current = this.commentsState();

    if (current === null || !this.commentsHasMore()) {
      return;
    }

    await this.fetchComments(publicId, current.page + 1, true);
  }

  async toggleLike(publicId: string): Promise<void> {
    const detail = this.detailState();

    if (detail === null || detail.publicId !== publicId) {
      return;
    }

    const previous = { liked: detail.likedByMe, likeCount: detail.likeCount };
    const optimistic = {
      liked: !previous.liked,
      likeCount: Math.max(0, previous.likeCount + (previous.liked ? -1 : 1)),
    };

    this.applyLikeState(publicId, optimistic);
    this.syncEngagementCounts(publicId, { likeCount: optimistic.likeCount });

    try {
      const result = optimistic.liked
        ? await this.repository.like(publicId)
        : await this.repository.unlike(publicId);

      this.applyLikeState(publicId, {
        liked: result.liked,
        likeCount: result.likeCount,
      });
      this.syncEngagementCounts(publicId, { likeCount: result.likeCount });
    } catch (error) {
      this.applyLikeState(publicId, previous);
      this.syncEngagementCounts(publicId, { likeCount: previous.likeCount });
      throw error;
    }
  }

  async createComment(publicId: string, content: string): Promise<VideoComment> {
    const comment = await this.repository.createComment(publicId, { content });
    const current = this.commentsState();

    if (current !== null) {
      this.commentsState.set({
        ...current,
        items: [...current.items, comment],
        totalCount: current.totalCount + 1,
      });
    }

    this.adjustCommentCount(publicId, 1);

    return comment;
  }

  async updateComment(publicId: string, commentId: number, content: string): Promise<VideoComment> {
    const updated = await this.repository.updateComment(publicId, commentId, {
      content,
    });
    const current = this.commentsState();

    if (current !== null) {
      this.commentsState.set({
        ...current,
        items: current.items.map((item) => (item.id === updated.id ? updated : item)),
      });
    }

    return updated;
  }

  async deleteComment(publicId: string, commentId: number): Promise<void> {
    await this.repository.deleteComment(publicId, commentId);
    const current = this.commentsState();

    if (current !== null) {
      this.commentsState.set({
        ...current,
        items: current.items.filter((item) => item.id !== commentId),
        totalCount: Math.max(0, current.totalCount - 1),
      });
    }

    this.adjustCommentCount(publicId, -1);
  }

  clearDetail(): void {
    this.detailState.set(null);
    this.detailErrorState.set(null);
    this.relatedState.set([]);
    this.commentsState.set(null);
    this.commentsErrorState.set(null);
    this.commentsLoadingState.set(false);
    this.commentsSequence++;
  }

  private async fetchComments(publicId: string, page: number, append: boolean): Promise<void> {
    const sequence = ++this.commentsSequence;
    this.commentsLoadingState.set(true);
    this.commentsErrorState.set(null);

    try {
      const result = await this.repository.getComments(publicId, page, COMMENTS_PAGE_SIZE);

      if (sequence !== this.commentsSequence) {
        return;
      }

      if (!append) {
        this.commentsState.set(result);
        return;
      }

      const current = this.commentsState();
      const knownIds = new Set((current?.items ?? []).map((item) => item.id));

      this.commentsState.set({
        ...result,
        items: [
          ...(current?.items ?? []),
          ...result.items.filter((item) => !knownIds.has(item.id)),
        ],
      });
    } catch (error) {
      if (sequence !== this.commentsSequence) {
        return;
      }

      this.commentsErrorState.set(toUserMessage(error, 'Unable to load comments.'));
      throw error;
    } finally {
      if (sequence === this.commentsSequence) {
        this.commentsLoadingState.set(false);
      }
    }
  }

  private applyLikeState(publicId: string, state: { liked: boolean; likeCount: number }): void {
    const detail = this.detailState();

    if (detail !== null && detail.publicId === publicId) {
      this.detailState.set({
        ...detail,
        likedByMe: state.liked,
        likeCount: state.likeCount,
      });
    }
  }

  private adjustCommentCount(publicId: string, delta: number): void {
    const detail = this.detailState();

    if (detail === null || detail.publicId !== publicId) {
      return;
    }

    const commentCount = Math.max(0, detail.commentCount + delta);

    this.detailState.set({ ...detail, commentCount });
    this.syncEngagementCounts(publicId, { commentCount });
  }

  private syncEngagementCounts(
    publicId: string,
    counts: { likeCount?: number; commentCount?: number },
  ): void {
    this.feedState.set(withEngagementCounts(this.feedState(), publicId, counts));
    this.mineState.set(withEngagementCounts(this.mineState(), publicId, counts));
  }

  private removeFromFeed(publicId: string): void {
    this.feedState.set(withoutSummary(this.feedState(), publicId));
    this.mineState.set(withoutSummary(this.mineState(), publicId));
  }
}

const COMMENTS_PAGE_SIZE = 20;

function withEngagementCounts(
  page: PagedResult<VideoSummary> | null,
  publicId: string,
  counts: { likeCount?: number; commentCount?: number },
): PagedResult<VideoSummary> | null {
  if (page === null || !page.items.some((video) => video.publicId === publicId)) {
    return page;
  }

  return {
    ...page,
    items: page.items.map((video) =>
      video.publicId === publicId
        ? {
            ...video,
            ...(counts.likeCount === undefined ? {} : { likeCount: counts.likeCount }),
            ...(counts.commentCount === undefined ? {} : { commentCount: counts.commentCount }),
          }
        : video,
    ),
  };
}

function withThumbnailUrl(
  page: PagedResult<VideoSummary> | null,
  publicId: string,
  thumbnailUrl: string,
): PagedResult<VideoSummary> | null {
  if (page === null || !page.items.some((video) => video.publicId === publicId)) {
    return page;
  }

  return {
    ...page,
    items: page.items.map((video) =>
      video.publicId === publicId ? { ...video, thumbnailUrl } : video,
    ),
  };
}

function withoutSummary(
  page: PagedResult<VideoSummary> | null,
  publicId: string,
): PagedResult<VideoSummary> | null {
  if (!page || !page.items.some((video) => video.publicId === publicId)) {
    return page;
  }

  return {
    ...page,
    items: page.items.filter((video) => video.publicId !== publicId),
    totalCount: Math.max(0, page.totalCount - 1),
  };
}
