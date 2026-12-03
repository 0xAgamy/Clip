export interface GamesQuery {
  readonly page?: number;
  readonly pageSize?: number;
  readonly search?: string;
}

export interface CreateGameInput {
  readonly name: string;
}

export interface UpdateGameInput {
  readonly name: string;
}
