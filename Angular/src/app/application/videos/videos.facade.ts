import { inject, Injectable, signal } from '@angular/core';
import { toUserMessage } from '@application/common/to-user-message';
import { PagedResult } from '@domain/common/paged-result';
import { VideoDetails } from '@domain/videos/video-details';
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

  /** Guards each view from slow responses to an older query. */
  private feedSequence = 0;
  private mineSequence = 0;
  private detailSequence = 0;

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

  async loadFeed(query: VideoQuery = {}): Promise<void> {
    const sequence = ++this.feedSequence;
    this.feedLoadingState.set(true);
    this.feedErrorState.set(null);

    try {
      const result = await this.repository.getFeed(query);
      if (sequence !== this.feedSequence) {
        return;
      }

      this.feedState.set(result);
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

  async loadMine(userId: string, query: VideoQuery = {}): Promise<void> {
    const sequence = ++this.mineSequence;
    this.mineLoadingState.set(true);
    this.mineErrorState.set(null);

    try {
      const result = await this.repository.getUserVideos(userId, query);
      if (sequence !== this.mineSequence) {
        return;
      }

      this.mineState.set(result);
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

  async deleteVideo(publicId: string): Promise<void> {
    await this.repository.delete(publicId);
    this.removeFromFeed(publicId);
  }

  clearDetail(): void {
    this.detailState.set(null);
    this.detailErrorState.set(null);
    this.relatedState.set([]);
  }

  private removeFromFeed(publicId: string): void {
    this.feedState.set(withoutSummary(this.feedState(), publicId));
    this.mineState.set(withoutSummary(this.mineState(), publicId));
  }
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
