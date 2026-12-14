import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  inject,
  signal,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { toUserMessage } from '@application/common/to-user-message';
import { VideosFacade } from '@application/videos/videos.facade';
import { VideoSort, VideoVisibility } from '@domain/videos/video-enums';
import { VideoQuery } from '@domain/videos/video-query';
import { FormAlertComponent } from '@shared/ui/form-alert/form-alert.component';
import { ToastService } from '@shared/ui/toast/toast.service';
import { formatCount, formatDuration, formatRelativeDate } from '../../video-format';

const PAGE_SIZE = 12;
const SEARCH_DEBOUNCE_MS = 300;

type VisibilityFilter = 'all' | VideoVisibility;

@Component({
  selector: 'app-manage-page',
  standalone: true,
  imports: [FormAlertComponent, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './manage-page.component.html',
})
export class ManagePageComponent {
  private readonly videos = inject(VideosFacade);
  private readonly toast = inject(ToastService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly state = this.videos;
  protected readonly searchText = signal('');
  protected readonly visibilityFilter = signal<VisibilityFilter>('all');
  protected readonly sort = signal<VideoSort>('newest');
  protected readonly skeletons = [0, 1, 2];
  protected readonly pendingDeleteId = signal<string | null>(null);
  protected readonly deletingId = signal<string | null>(null);
  protected readonly actionError = signal<string | null>(null);

  protected readonly hasMore = computed(() => {
    const mine = this.state.mine();

    return mine !== null && mine.items.length < mine.totalCount;
  });
  protected readonly hasActiveFilters = computed(
    () =>
      this.searchText().trim().length > 0 ||
      this.visibilityFilter() !== 'all' ||
      this.sort() !== 'newest',
  );

  private searchTimer: ReturnType<typeof setTimeout> | null = null;

  constructor() {
    void this.reload();

    this.destroyRef.onDestroy(() => {
      if (this.searchTimer !== null) {
        clearTimeout(this.searchTimer);
      }
    });
  }

  protected duration(seconds: number): string {
    return formatDuration(seconds);
  }

  protected created(date: Date): string {
    return formatRelativeDate(date);
  }

  protected count(value: number): string {
    return formatCount(value);
  }

  protected onSearchInput(event: Event): void {
    this.searchText.set((event.target as HTMLInputElement).value);

    if (this.searchTimer !== null) {
      clearTimeout(this.searchTimer);
    }

    this.searchTimer = setTimeout(() => void this.reload(), SEARCH_DEBOUNCE_MS);
  }

  protected setVisibility(filter: VisibilityFilter): void {
    if (this.visibilityFilter() === filter) {
      return;
    }

    this.visibilityFilter.set(filter);
    void this.reload();
  }

  protected onSortChange(event: Event): void {
    this.sort.set((event.target as HTMLSelectElement).value as VideoSort);
    void this.reload();
  }

  protected clearFilters(): void {
    this.searchText.set('');
    this.visibilityFilter.set('all');
    this.sort.set('newest');
    void this.reload();
  }

  protected async loadMore(): Promise<void> {
    const mine = this.state.mine();

    if (mine === null || this.state.mineLoading() || !this.hasMore()) {
      return;
    }

    try {
      await this.videos.loadMine(this.buildQuery(mine.page + 1), true);
    } catch {
      // The facade exposes the error message above the list.
    }
  }

  protected async confirmDelete(publicId: string): Promise<void> {
    if (this.deletingId() !== null) {
      return;
    }

    this.deletingId.set(publicId);
    this.actionError.set(null);

    try {
      await this.videos.deleteVideo(publicId);
      this.pendingDeleteId.set(null);
      this.toast.show('Clip deleted.', 'success');
    } catch (error) {
      this.actionError.set(toUserMessage(error, 'Unable to delete this clip.'));
    } finally {
      this.deletingId.set(null);
    }
  }

  private buildQuery(page: number): VideoQuery {
    const visibility = this.visibilityFilter();

    return {
      page,
      pageSize: PAGE_SIZE,
      search: this.searchText().trim() || undefined,
      sort: this.sort(),
      visibility: visibility === 'all' ? undefined : visibility,
    };
  }

  private async reload(): Promise<void> {
    try {
      await this.videos.loadMine(this.buildQuery(1));
    } catch {
      // The facade exposes the error message; the page only renders it.
    }
  }
}
