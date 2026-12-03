import { PagedResult } from '@domain/common/paged-result';
import { Game } from '@domain/games/game';
import { PagedResultContract } from '@infrastructure/http/paged-result.contract';
import { GameContract } from './contracts/game.contracts';

export function toGame(contract: GameContract): Game {
  return {
    id: contract.id,
    name: contract.name,
    coverUrl: contract.coverUrl,
  };
}

export function toGamePage(
  contract: PagedResultContract<GameContract>,
): PagedResult<Game> {
  return {
    items: contract.items.map(toGame),
    page: contract.page,
    pageSize: contract.pageSize,
    totalCount: contract.totalCount,
    totalPages: contract.totalPages,
  };
}
