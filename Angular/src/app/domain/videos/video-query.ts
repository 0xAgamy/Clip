import { VideoSort, VideoVisibility } from './video-enums';

export interface VideoQuery {
  readonly page?: number;
  readonly pageSize?: number;
  readonly search?: string;
  readonly sort?: VideoSort;
  readonly gameId?: number | null;
  readonly tag?: string;
  readonly visibility?: VideoVisibility;
}
