import {
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  computed,
  effect,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Title } from '@angular/platform-browser';
import { ActivatedRoute, ParamMap, Router, RouterLink } from '@angular/router';
import { GamesFacade } from '@application/games/games.facade';
import { VideosFacade } from '@application/videos/videos.facade';
import { Game } from '@domain/games/game';
import { VideoSort } from '@domain/videos/video-enums';
import { GameFilterComponent } from '@presentation/videos/components/game-filter/game-filter.component';
import { VideoCardComponent } from '@presentation/videos/components/video-card/video-card.component';
import { debounceTime, distinctUntilChanged, map } from 'rxjs';

const PAGE_SIZE = 16;
const SKELETON_CARDS = [0, 1, 2, 3, 4, 5, 6, 7];
const SORT_VALUES: readonly VideoSort[] = ['newest', 'oldest', 'most-viewed', 'most-liked'];

interface FeedUrlState {
  readonly search: string;
  readonly sort: VideoSort;
  readonly gameId: number | null;
  readonly page: number;
}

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
  private readonly title = inject(Title);

  protected readonly state = this.videos;
  protected readonly games = this.catalog;
  protected readonly skeletons = SKELETON_CARDS;
  protected readonly results = viewChild<ElementRef<HTMLElement>>('results');
  protected readonly page = signal(1);
  protected readonly loadMoreFailed = signal(false);
  protected readonly selectedGameId = signal<number | null>(null);
  protected readonly searchTerm = signal('');
  protected readonly sort = signal<VideoSort>('newest');
  protected readonly selectedGame = computed(() => this.games.findById(this.selectedGameId()));
  protected readonly filterGames = computed<readonly Game[]>(() => {
    const games = this.games.games();
    const selected = this.selectedGame();

    return selected && !games.some((game) => game.id === selected.id)
      ? [selected, ...games]
      : games;
  });
  protected readonly hasFilters = computed(
    () => this.searchTerm() !== '' || this.selectedGameId() !== null || this.sort() !== 'newest',
  );
  protected readonly hasMore = computed(() => {
    const feed = this.state.feed();

    return feed !== null && feed.items.length < feed.totalCount;
  });
  protected readonly sortOptions: readonly { value: VideoSort; label: string }[] = [
    { value: 'newest', label: 'Newest' },
    { value: 'oldest', label: 'Oldest' },
    { value: 'most-viewed', label: 'Most viewed' },
    { value: 'most-liked', label: 'Most liked' },
  ];
  protected readonly filters = this.formBuilder.group({
    search: '',
    sort: this.formBuilder.control<VideoSort>('newest'),
  });

  constructor() {
    void this.loadCatalog();

    this.route.queryParamMap
      .pipe(
        map((params) => readUrlState(params)),
        distinctUntilChanged(sameUrlState),
        takeUntilDestroyed(),
      )
      .subscribe((urlState) => this.applyUrlState(urlState));

    this.filters.controls.search.valueChanges
      .pipe(debounceTime(300), distinctUntilChanged(), takeUntilDestroyed())
      .subscribe((search) => {
        this.navigate({ search: search.trim() || null, page: null });
      });

    this.filters.controls.sort.valueChanges
      .pipe(distinctUntilChanged(), takeUntilDestroyed())
      .subscribe((sort) => {
        this.sort.set(sort);
        this.navigate({ sort: sort === 'newest' ? null : sort, page: null });
      });

    this.filters.controls.search.valueChanges
      .pipe(takeUntilDestroyed())
      .subscribe((search) => this.searchTerm.set(search.trim()));

    effect(() => {
      const game = this.selectedGame();
      this.title.setTitle(game ? `${game.name} clips · Clips` : 'Clips');
    });
  }

  protected applyGameFilter(gameId: number | null): void {
    if (gameId === this.selectedGameId()) {
      return;
    }

    this.selectedGameId.set(gameId);
    this.navigate({ gameId: gameId ?? null, page: null });
  }

  protected clearFilters(): void {
    this.filters.reset({ search: '', sort: 'newest' }, { emitEvent: false });
    this.searchTerm.set('');
    this.sort.set('newest');
    this.selectedGameId.set(null);

    this.navigate({ search: null, sort: null, gameId: null, page: null });
  }

  protected async loadMore(): Promise<void> {
    const feed = this.state.feed();

    if (feed === null || feed.items.length >= feed.totalCount || this.state.feedLoading()) {
      return;
    }

    const nextPage = this.page() + 1;

    this.loadMoreFailed.set(false);

    try {
      await this.videos.loadFeed(
        {
          page: nextPage,
          pageSize: PAGE_SIZE,
          search: this.searchTerm() || undefined,
          sort: this.sort(),
          gameId: this.selectedGameId(),
        },
        true,
      );
      this.page.set(nextPage);
    } catch {
      // The feed error renders inline above the grid with a retry action.
      this.loadMoreFailed.set(true);
    }
  }

  protected retry(): void {
    void this.reload();
  }

  private applyUrlState(urlState: FeedUrlState): void {
    const pageChanged = urlState.page !== this.page();

    this.filters.setValue(
      { search: urlState.search, sort: urlState.sort },
      { emitEvent: false },
    );
    this.searchTerm.set(urlState.search);
    this.sort.set(urlState.sort);
    this.selectedGameId.set(urlState.gameId);
    this.page.set(urlState.page);

    void this.catalog.resolveGame(urlState.gameId);
    void this.reload();

    if (pageChanged) {
      requestAnimationFrame(() => {
        this.results()?.nativeElement.scrollIntoView({ behavior: 'smooth', block: 'start' });
      });
    }
  }

  private navigate(params: Record<string, string | number | null>, replaceUrl = true): void {
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: params,
      queryParamsHandling: 'merge',
      replaceUrl,
    });
  }

  private async reload(): Promise<void> {
    this.loadMoreFailed.set(false);

    try {
      await this.videos.loadFeed({
        page: this.page(),
        pageSize: PAGE_SIZE,
        search: this.searchTerm() || undefined,
        sort: this.sort(),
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

function readUrlState(params: ParamMap): FeedUrlState {
  const sort = params.get('sort');
  const page = Number(params.get('page'));

  return {
    search: params.get('search')?.trim() ?? '',
    sort: SORT_VALUES.includes(sort as VideoSort) ? (sort as VideoSort) : 'newest',
    gameId: readGameId(params.get('gameId')),
    page: Number.isInteger(page) && page > 0 ? page : 1,
  };
}

function sameUrlState(a: FeedUrlState, b: FeedUrlState): boolean {
  return (
    a.search === b.search &&
    a.sort === b.sort &&
    a.gameId === b.gameId &&
    a.page === b.page
  );
}

function readGameId(value: string | null): number | null {
  if (!value) {
    return null;
  }

  const id = Number(value);
  return Number.isInteger(id) && id > 0 ? id : null;
}
