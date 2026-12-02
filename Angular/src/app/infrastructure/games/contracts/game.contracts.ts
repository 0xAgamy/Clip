export interface GameContract {
  readonly id: number;
  readonly name: string;
  readonly coverUrl: string | null;
}

export interface PagedResultContract<T> {
  readonly items: readonly T[];
  readonly page: number;
  readonly pageSize: number;
  readonly totalCount: number;
  readonly totalPages: number;
}

export interface GameNameRequestContract {
  readonly name: string;
}
