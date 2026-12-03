export interface GameContract {
  readonly id: number;
  readonly name: string;
  readonly coverUrl: string | null;
}

export interface GameNameRequestContract {
  readonly name: string;
}
