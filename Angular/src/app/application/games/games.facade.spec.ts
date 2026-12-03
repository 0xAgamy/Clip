import { TestBed } from '@angular/core/testing';
import { ApiError } from '@application/common/api-error';
import { PagedResult } from '@domain/common/paged-result';
import { Game } from '@domain/games/game';
import { GameRepository } from './ports/game.repository';
import { GamesFacade } from './games.facade';

describe('GamesFacade', () => {
  let facade: GamesFacade;
  let repository: FakeGameRepository;

  beforeEach(() => {
    repository = new FakeGameRepository();

    TestBed.configureTestingModule({
      providers: [{ provide: GameRepository, useValue: repository }],
    });

    facade = TestBed.inject(GamesFacade);
  });

  it('normalizes the query and caches the catalog per search', async () => {
    repository.getGames.mockResolvedValue(page([game(1, 'Halo')]));

    await facade.load({ search: '  Halo  ' });
    await facade.load({ search: 'Halo' });

    expect(repository.getGames).toHaveBeenCalledTimes(1);
    expect(repository.getGames).toHaveBeenCalledWith({
      page: 1,
      pageSize: 100,
      search: 'Halo',
    });
    expect(facade.games().map((item) => item.name)).toEqual(['Halo']);
    expect(facade.totalCount()).toBe(1);
  });

  it('loads a specific page and exposes its paging metadata', async () => {
    repository.getGames.mockResolvedValue(
      page([game(25, 'Halo')], { page: 2, totalCount: 60, totalPages: 3 }),
    );

    await facade.load({ page: 2, pageSize: 24 });

    expect(repository.getGames).toHaveBeenCalledWith({ page: 2, pageSize: 24, search: '' });
    expect(facade.page()).toBe(2);
    expect(facade.totalPages()).toBe(3);
  });

  it('refetches when the search changes', async () => {
    repository.getGames
      .mockResolvedValueOnce(page([game(1, 'Halo')]))
      .mockResolvedValueOnce(page([game(2, 'Quake')]));

    await facade.load({ search: 'Halo' });
    await facade.load({ search: 'Quake' });

    expect(repository.getGames).toHaveBeenCalledTimes(2);
    expect(facade.games().map((item) => item.name)).toEqual(['Quake']);
  });

  it('ignores a stale search response that resolves out of order', async () => {
    const slow = deferred<PagedResult<Game>>();
    const fast = deferred<PagedResult<Game>>();
    repository.getGames.mockReturnValueOnce(slow.promise).mockReturnValueOnce(fast.promise);

    const first = facade.load({ search: 'old' });
    const second = facade.load({ search: 'new' });

    fast.resolve(page([game(2, 'Quake')]));
    await second;
    slow.resolve(page([game(1, 'Halo')]));
    await first;

    expect(facade.games().map((item) => item.name)).toEqual(['Quake']);
    expect(facade.loading()).toBe(false);
  });

  it('clears a stale error when returning to a cached query', async () => {
    repository.getGames.mockResolvedValueOnce(page([game(1, 'Halo')]));
    await facade.load({ search: 'Halo' });

    repository.getGames.mockRejectedValueOnce(new ApiError(500, 'Catalog is down'));
    await expect(facade.load({ search: 'Quake' })).rejects.toBeInstanceOf(ApiError);

    await facade.load({ search: 'Halo' });

    expect(repository.getGames).toHaveBeenCalledTimes(2);
    expect(facade.error()).toBeNull();
    expect(facade.games().map((item) => item.name)).toEqual(['Halo']);
    expect(facade.loading()).toBe(false);
  });

  it('lets a cached query win over an older request that is still in flight', async () => {
    const slow = deferred<PagedResult<Game>>();
    repository.getGames
      .mockResolvedValueOnce(page([game(1, 'Halo')]))
      .mockReturnValueOnce(slow.promise);

    await facade.load({ search: 'Halo' });
    const older = facade.load({ search: 'Quake' });
    await facade.load({ search: 'Halo' });

    expect(facade.loading()).toBe(false);

    slow.resolve(page([game(2, 'Quake')]));
    await older;

    expect(facade.games().map((item) => item.name)).toEqual(['Halo']);
    expect(facade.loading()).toBe(false);
  });

  it('refreshes the catalog once the cached cover URLs are too old', async () => {
    repository.getGames
      .mockResolvedValueOnce(page([game(1, 'Halo')]))
      .mockResolvedValueOnce(page([game(1, 'Halo')]));

    vi.useFakeTimers();
    try {
      await facade.load();
      vi.advanceTimersByTime(31 * 60 * 1000);
      await facade.load();
    } finally {
      vi.useRealTimers();
    }

    expect(repository.getGames).toHaveBeenCalledTimes(2);
  });

  it('surfaces an API message and rethrows when the catalog fails', async () => {
    const error = new ApiError(500, 'Catalog is down');
    repository.getGames.mockRejectedValue(error);

    await expect(facade.load()).rejects.toBe(error);

    expect(facade.error()).toBe('Catalog is down');
    expect(facade.loading()).toBe(false);
  });

  it('drops an in-flight read when a mutation invalidates the catalog', async () => {
    const pending = deferred<PagedResult<Game>>();
    repository.getGames.mockReturnValueOnce(pending.promise);
    repository.create.mockResolvedValue(game(2, 'Quake'));

    const load = facade.load();
    await facade.createGame({ name: 'Quake' });

    pending.resolve(page([game(1, 'Halo')]));
    await load;

    expect(facade.games()).toEqual([]);
    expect(facade.loading()).toBe(false);

    repository.getGames.mockResolvedValueOnce(page([game(1, 'Halo'), game(2, 'Quake')]));
    await facade.load();

    expect(facade.games().map((item) => item.name)).toEqual(['Halo', 'Quake']);
  });

  it('invalidates the cache after a mutation so the next read is fresh', async () => {
    repository.getGames
      .mockResolvedValueOnce(page([game(1, 'Halo')]))
      .mockResolvedValueOnce(page([game(1, 'Halo'), game(2, 'Quake')]));
    repository.create.mockResolvedValue(game(2, 'Quake'));

    await facade.load();
    await facade.createGame({ name: 'Quake' });
    await facade.load();

    expect(repository.getGames).toHaveBeenCalledTimes(2);
    expect(facade.games()).toHaveLength(2);
  });

  it('invalidates the cache after a cover upload so the new URL is loaded', async () => {
    const withCover: Game = { ...game(1, 'Halo'), coverUrl: 'https://cdn/cover.png' };
    repository.getGames
      .mockResolvedValueOnce(page([game(1, 'Halo')]))
      .mockResolvedValueOnce(page([withCover]));
    repository.updateCover.mockResolvedValue(withCover);

    await facade.load();
    await facade.uploadCover(1, { name: 'cover.png' } as File);
    await facade.load();

    expect(repository.getGames).toHaveBeenCalledTimes(2);
    expect(facade.games()[0]?.coverUrl).toBe('https://cdn/cover.png');
  });

  it('invalidates the cache after a cover removal', async () => {
    repository.getGames
      .mockResolvedValueOnce(page([{ ...game(1, 'Halo'), coverUrl: 'https://cdn/old.png' }]))
      .mockResolvedValueOnce(page([game(1, 'Halo')]));
    repository.deleteCover.mockResolvedValue(game(1, 'Halo'));

    await facade.load();
    await facade.removeCover(1);
    await facade.load();

    expect(repository.getGames).toHaveBeenCalledTimes(2);
    expect(facade.games()[0]?.coverUrl).toBeNull();
  });

  it('finds a loaded game by id and returns null otherwise', async () => {
    repository.getGames.mockResolvedValue(page([game(1, 'Halo')]));
    await facade.load();

    expect(facade.findById(1)?.name).toBe('Halo');
    expect(facade.findById(null)).toBeNull();
    expect(facade.findById(99)).toBeNull();
  });

  it('resolves a game outside the cached page by id', async () => {
    repository.getGames.mockResolvedValue(page([game(1, 'Halo')]));
    repository.getById.mockResolvedValue(game(500, 'Hades II'));

    await facade.load();
    expect(facade.findById(500)).toBeNull();

    const resolved = await facade.resolveGame(500);

    expect(repository.getById).toHaveBeenCalledWith(500);
    expect(resolved?.name).toBe('Hades II');
    expect(facade.findById(500)?.name).toBe('Hades II');
  });

  it('uses the catalog before fetching a game by id', async () => {
    repository.getGames.mockResolvedValue(page([game(1, 'Halo')]));
    await facade.load();

    await expect(facade.resolveGame(1)).resolves.toEqual(game(1, 'Halo'));
    expect(repository.getById).not.toHaveBeenCalled();
    await expect(facade.resolveGame(null)).resolves.toBeNull();
  });

  it('returns null when a game lookup fails', async () => {
    repository.getById.mockRejectedValue(new ApiError(404, 'Game not found.'));

    await expect(facade.resolveGame(42)).resolves.toBeNull();
    expect(facade.findById(42)).toBeNull();
  });
});

function game(id: number, name: string): Game {
  return { id, name, coverUrl: null };
}

function page(
  items: readonly Game[],
  overrides: Partial<PagedResult<Game>> = {},
): PagedResult<Game> {
  return {
    items,
    page: 1,
    pageSize: 100,
    totalCount: items.length,
    totalPages: 1,
    ...overrides,
  };
}

function deferred<T>(): { promise: Promise<T>; resolve: (value: T) => void } {
  let resolve!: (value: T) => void;
  const promise = new Promise<T>((resolvePromise) => {
    resolve = resolvePromise;
  });

  return { promise, resolve };
}

class FakeGameRepository extends GameRepository {
  getGames = vi.fn<GameRepository['getGames']>();
  getById = vi.fn<GameRepository['getById']>();
  create = vi.fn<GameRepository['create']>();
  update = vi.fn<GameRepository['update']>();
  delete = vi.fn<GameRepository['delete']>();
  updateCover = vi.fn<GameRepository['updateCover']>();
  deleteCover = vi.fn<GameRepository['deleteCover']>();
}
