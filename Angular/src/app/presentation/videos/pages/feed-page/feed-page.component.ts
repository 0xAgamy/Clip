import {
  ChangeDetectionStrategy,
  Component,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { GamesFacade } from '@application/games/games.facade';
import { VideosFacade } from '@application/videos/videos.facade';
import { VideoSort } from '@domain/videos/video-enums';
import { GameFilterComponent } from '@presentation/videos/components/game-filter/game-filter.component';
import { VideoCardComponent } from '@presentation/videos/components/video-card/video-card.component';
import { debounceTime, distinctUntilChanged, map } from 'rxjs';

const PAGE_SIZE = 12;
const SKELETON_CARDS = [0, 1, 2, 3, 4, 5];

@Component({
  selector: 'app-feed-page',
  standalone: true,
  imports: [
    GameFilterComponent,
    ReactiveFormsModule,
    RouterLink,
    VideoCardComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './feed-page.component.html',
})
export class FeedPageComponent {
  private readonly videos = inject(VideosFacade);
  private readonly catalog = inject(GamesFacade);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly formBuilder = inject(NonNullableFormBuilder);

  protected readonly state = this.videos;
  protected readonly games = this.catalog;
  protected readonly skeletons = SKELETON_CARDS;
  protected readonly page = signal(1);
  protected readonly selectedGameId = signal<number | null>(
    readGameId(this.route.snapshot.queryParamMap.get('gameId')),
  );
  protected readonly sortOptions: readonly { value: VideoSort; label: string }[] = [
    { value: 'newest', label: 'Newest' },
    { value: 'oldest', label: 'Oldest' },
    { value: 'most-viewed', label: 'Most viewed' },
    { value: 'most-liked', label: 'Most liked' },
  ];
  protected readonly filters = this.formBuilder.group({
    search: '',
    sort: 'newest' as VideoSort,
  });

  constructor() {
    void this.loadCatalog();

    this.route.queryParamMap
      .pipe(
        map((params) => readGameId(params.get('gameId'))),
        distinctUntilChanged(),
        takeUntilDestroyed(),
      )
      .subscribe((gameId) => {
        this.selectedGameId.set(gameId);
        this.page.set(1);
        void this.reload();
      });

    this.filters.controls.search.valueChanges
      .pipe(debounceTime(300), distinctUntilChanged(), takeUntilDestroyed())
      .subscribe(() => {
        this.page.set(1);
        void this.reload();
      });

    this.filters.controls.sort.valueChanges
      .pipe(distinctUntilChanged(), takeUntilDestroyed())
      .subscribe(() => {
        this.page.set(1);
        void this.reload();
      });
  }

  protected applyGameFilter(gameId: number | null): void {
    this.selectedGameId.set(gameId);
    this.page.set(1);

    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { gameId: gameId ?? null },
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });
  }

  protected goToPage(page: number): void {
    const totalPages = this.state.feed()?.totalPages ?? 1;
    if (page < 1 || page > totalPages || page === this.page()) {
      return;
    }

    this.page.set(page);
    void this.reload();
  }

  protected retry(): void {
    void this.reload();
  }

  private async reload(): Promise<void> {
    try {
      await this.videos.loadFeed({
        page: this.page(),
        pageSize: PAGE_SIZE,
        search: this.filters.controls.search.getRawValue().trim() || undefined,
        sort: this.filters.controls.sort.getRawValue(),
        gameId: this.selectedGameId(),
      });
    } catch {
      // The facade exposes the error message; the page only renders it.
    }
  }

  private async loadCatalog(): Promise<void> {
    try {
      await this.catalog.load();
    } catch {
      // The game filter simply renders without options.
    }
  }
}

function readGameId(value: string | null): number | null {
  if (!value) {
    return null;
  }

  const id = Number(value);
  return Number.isInteger(id) && id > 0 ? id : null;
}
