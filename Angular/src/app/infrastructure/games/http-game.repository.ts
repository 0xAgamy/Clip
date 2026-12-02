import { inject, Injectable } from '@angular/core';
import {
  CreateGameInput,
  GamesQuery,
  UpdateGameInput,
} from '@application/games/games.models';
import { GameRepository } from '@application/games/ports/game.repository';
import { PagedResult } from '@domain/common/paged-result';
import { Game } from '@domain/games/game';
import { ApiClient } from '@infrastructure/http/api-client';
import { PagedResultContract } from '@infrastructure/http/paged-result.contract';
import { GameContract } from './contracts/game.contracts';
import { toGame, toGamePage } from './game.mapper';

@Injectable({ providedIn: 'root' })
export class HttpGameRepository implements GameRepository {
  private readonly api = inject(ApiClient);

  async getGames(query: GamesQuery): Promise<PagedResult<Game>> {
    const contract = await this.api.get<PagedResultContract<GameContract>>(
      '/api/games',
      {
        page: query.page,
        pageSize: query.pageSize,
        search: query.search?.trim() || undefined,
      },
    );

    return toGamePage(contract);
  }

  async getById(id: number): Promise<Game> {
    return toGame(await this.api.get<GameContract>(`/api/games/${id}`));
  }

  async create(input: CreateGameInput): Promise<Game> {
    return toGame(
      await this.api.post<GameContract>('/api/games', { name: input.name }),
    );
  }

  async update(id: number, input: UpdateGameInput): Promise<Game> {
    return toGame(
      await this.api.put<GameContract>(`/api/games/${id}`, { name: input.name }),
    );
  }

  async delete(id: number): Promise<void> {
    await this.api.delete<null>(`/api/games/${id}`);
  }

  async updateCover(id: number, file: File): Promise<Game> {
    const form = new FormData();
    form.append('cover', file, file.name);

    return toGame(
      await this.api.putForm<GameContract>(`/api/games/${id}/cover`, form),
    );
  }

  async deleteCover(id: number): Promise<Game> {
    return toGame(
      await this.api.delete<GameContract>(`/api/games/${id}/cover`),
    );
  }
}
