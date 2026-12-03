import {
  ChangeDetectionStrategy,
  Component,
  DOCUMENT,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthFacade } from '@application/auth/auth.facade';
import { GamesFacade } from '@application/games/games.facade';
import { debounceTime, distinctUntilChanged, filter, fromEvent } from 'rxjs';

const SEARCH_DEBOUNCE_MS = 300;
const PAGE_SIZE = 24;
const SKELETON_ROWS = [0, 1, 2, 3, 4, 5, 6, 7];

@Component({
  selector: 'app-games-page',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './games-page.component.html',
})
export class GamesPageComponent {
  protected readonly games = inject(GamesFacade);
  protected readonly auth = inject(AuthFacade);
  protected readonly search = new FormControl('', { nonNullable: true });
  protected readonly skeletons = SKELETON_ROWS;
  protected readonly page = signal(1);
  protected readonly retrying = signal(false);
  private readonly document = inject(DOCUMENT);

  constructor() {
    void this.load();

    this.search.valueChanges
      .pipe(
        debounceTime(SEARCH_DEBOUNCE_MS),
        distinctUntilChanged(),
        takeUntilDestroyed(),
      )
      .subscribe(() => {
        this.page.set(1);
        void this.load();
      });

    // Presigned cover URLs outlive this component, so refresh after the cache expires.
    fromEvent(this.document, 'visibilitychange')
      .pipe(
        filter(() => this.document.visibilityState === 'visible'),
        takeUntilDestroyed(),
      )
      .subscribe(() => void this.load());
  }

  protected goToPage(page: number): void {
    const totalPages = this.games.totalPages();
    if (page < 1 || page > totalPages || page === this.page()) {
      return;
    }

    this.page.set(page);
    void this.load();
  }

  protected async retry(): Promise<void> {
    this.retrying.set(true);
    await this.load();
    this.retrying.set(false);
  }

  private async load(): Promise<void> {
    try {
      await this.games.load({
        page: this.page(),
        pageSize: PAGE_SIZE,
        search: this.search.getRawValue(),
      });
    } catch {
      // The facade exposes the error message; the page only renders it.
    }
  }
}
