import {
  CreateGameInput,
  GamesQuery,
  UpdateGameInput,
} from '@application/games/games.models';
import { PagedResult } from '@domain/common/paged-result';
import { Game } from '@domain/games/game';

export abstract class GameRepository {
  abstract getGames(query: GamesQuery): Promise<PagedResult<Game>>;

  abstract getById(id: number): Promise<Game>;

  abstract create(input: CreateGameInput): Promise<Game>;

  abstract update(id: number, input: UpdateGameInput): Promise<Game>;

  abstract delete(id: number): Promise<void>;

  abstract updateCover(id: number, file: File): Promise<Game>;

  abstract deleteCover(id: number): Promise<Game>;
}
