import { computed, inject, Injectable, signal } from '@angular/core';
import { toUserMessage } from '@application/common/to-user-message';
import { PagedResult } from '@domain/common/paged-result';
import { Game } from '@domain/games/game';
import {
  CreateGameInput,
  GamesQuery,
  UpdateGameInput,
} from './games.models';
import { GameRepository } from './ports/game.repository';

const DEFAULT_PAGE_SIZE = 100;
/** Cover URLs are presigned for 120 minutes; refresh the catalog well before that. */
const CACHE_TTL_MS = 30 * 60 * 1000;

@Injectable({ providedIn: 'root' })
export class GamesFacade {
  private readonly repository = inject(GameRepository);
  private readonly catalog = signal<PagedResult<Game> | null>(null);
  private readonly lookup = signal<ReadonlyMap<number, Game>>(new Map());
  private readonly loadingState = signal(false);
  private readonly errorState = signal<string | null>(null);

  private cacheKey: string | null = null;
  private cachedAt = 0;
  /** Guards the catalog from a slow, stale search response. */
  private sequence = 0;

  readonly games = computed<readonly Game[]>(() => this.catalog()?.items ?? []);
  readonly totalCount = computed(() => this.catalog()?.totalCount ?? 0);
  readonly page = computed(() => this.catalog()?.page ?? 1);
  readonly totalPages = computed(() => this.catalog()?.totalPages ?? 0);
  readonly loading = this.loadingState.asReadonly();
  readonly error = this.errorState.asReadonly();

  /**
   * Loads the catalog and caches it per query. Admin mutations invalidate the
   * cache so the next read is fresh.
   */
  async load(query: GamesQuery = {}): Promise<void> {
    const normalized: Required<GamesQuery> = {
      page: query.page ?? 1,
      pageSize: query.pageSize ?? DEFAULT_PAGE_SIZE,
      search: query.search?.trim() ?? '',
    };
    const key = `${normalized.page}:${normalized.pageSize}:${normalized.search}`;

    if (
      this.catalog() !== null &&
      this.cacheKey === key &&
      Date.now() - this.cachedAt < CACHE_TTL_MS
    ) {
      // A cached result wins over any older request that is still in flight.
      this.sequence++;
      this.loadingState.set(false);
      this.errorState.set(null);
      return;
    }

    const sequence = ++this.sequence;
    this.loadingState.set(true);
    this.errorState.set(null);

    try {
      const result = await this.repository.getGames(normalized);
      if (sequence !== this.sequence) {
        return;
      }

      this.catalog.set(result);
      this.cacheKey = key;
      this.cachedAt = Date.now();
    } catch (error) {
      if (sequence !== this.sequence) {
        return;
      }

      this.errorState.set(toUserMessage(error, 'Unable to load the game catalog.'));
      throw error;
    } finally {
      if (sequence === this.sequence) {
        this.loadingState.set(false);
      }
    }
  }

  findById(id: number | null): Game | null {
    if (id === null) {
      return null;
    }

    const cached = this.catalog()?.items.find((game) => game.id === id);
    return cached ?? this.lookup().get(id) ?? null;
  }

  /**
   * Resolves a game that may be outside the cached page, such as a deep-linked
   * feed filter. Failures fall back to no game rather than breaking the feed.
   */
  async resolveGame(id: number | null): Promise<Game | null> {
    if (id === null) {
      return null;
    }

    const cached = this.findById(id);
    if (cached) {
      return cached;
    }

    try {
      const game = await this.repository.getById(id);
      this.lookup.update((games) => new Map(games).set(game.id, game));
      return game;
    } catch {
      return null;
    }
  }

  async createGame(input: CreateGameInput): Promise<Game> {
    const game = await this.repository.create(input);
    this.invalidate();
    return game;
  }

  async updateGame(id: number, input: UpdateGameInput): Promise<Game> {
    const game = await this.repository.update(id, input);
    this.invalidate();
    return game;
  }

  async deleteGame(id: number): Promise<void> {
    await this.repository.delete(id);
    this.invalidate();
  }

  async uploadCover(id: number, file: File): Promise<Game> {
    const game = await this.repository.updateCover(id, file);
    this.invalidate();
    return game;
  }

  async removeCover(id: number): Promise<Game> {
    const game = await this.repository.deleteCover(id);
    this.invalidate();
    return game;
  }

  private invalidate(): void {
    // Any read that started before the mutation is now stale.
    this.sequence++;
    this.catalog.set(null);
    this.lookup.set(new Map());
    this.cacheKey = null;
    this.cachedAt = 0;
    this.loadingState.set(false);
  }
}
