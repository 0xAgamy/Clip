import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  signal,
} from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { GamesFacade } from '@application/games/games.facade';
import { GameFilterComponent } from '@presentation/videos/components/game-filter/game-filter.component';

@Component({
  selector: 'app-feed-page',
  standalone: true,
  imports: [GameFilterComponent, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="page-container py-10 sm:py-14">
      <div class="surface-card mx-auto max-w-3xl p-8 sm:p-10">
        <span class="badge mb-4">Phase 4</span>
        <h1 class="text-3xl font-bold tracking-tight text-white">Your clip feed is next</h1>
        <p class="muted mt-3 max-w-xl leading-relaxed">
          The shell, API boundary, and session restore are live. The PublicId-based video feed will
          replace this placeholder in the videos phase.
        </p>

        <div class="mt-7">
          <app-game-filter
            [games]="games.games()"
            [selectedId]="selectedGameId()"
            (selectionChange)="applyGameFilter($event)"
          />
          <p class="muted mt-3 text-xs">
            @if (selectedGame(); as game) {
              Showing clips for <span class="text-indigo-300">{{ game.name }}</span
              >.
            } @else {
              Showing clips for every game.
            }
          </p>
        </div>

        <div class="mt-8 flex flex-wrap gap-3">
          <a routerLink="/upload" class="btn btn-primary">Upload a clip</a>
          <a routerLink="/games" class="btn btn-ghost">Browse games</a>
        </div>
      </div>
    </section>
  `,
})
export class FeedPageComponent {
  private readonly catalog = inject(GamesFacade);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  protected readonly games = this.catalog;
  protected readonly selectedGameId = signal<number | null>(
    readGameId(this.route.snapshot.queryParamMap.get('gameId')),
  );
  protected readonly selectedGame = computed(() =>
    this.catalog.findById(this.selectedGameId()),
  );

  constructor() {
    void this.loadCatalog();
  }

  protected applyGameFilter(gameId: number | null): void {
    this.selectedGameId.set(gameId);
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { gameId: gameId ?? null },
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });
  }

  private async loadCatalog(): Promise<void> {
    try {
      await this.catalog.load();
    } catch {
      // The catalog error is not critical on the feed; the filter stays empty.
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
