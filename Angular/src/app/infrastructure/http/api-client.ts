import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { firstValueFrom, Observable } from 'rxjs';
import { API_BASE_URL } from '@application/common/api-base-url.token';
import { ApiError } from '@application/common/api-error';
import { ApiEnvelope } from './api-envelope';
import { toApiError } from './api-error.mapper';

export type QueryValue = string | number | boolean | null | undefined;
export type QueryParams = Record<string, QueryValue | readonly QueryValue[]>;

@Injectable({ providedIn: 'root' })
export class ApiClient {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = inject(API_BASE_URL).replace(/\/+$/, '');

  get<T>(path: string, params?: QueryParams): Promise<T> {
    return this.request(() =>
      this.http.get<ApiEnvelope<T>>(this.url(path), {
        params: this.toHttpParams(params),
      }),
    );
  }

  post<T>(path: string, body: unknown): Promise<T> {
    return this.request(() => this.http.post<ApiEnvelope<T>>(this.url(path), body));
  }

  put<T>(path: string, body: unknown): Promise<T> {
    return this.request(() => this.http.put<ApiEnvelope<T>>(this.url(path), body));
  }

  putForm<T>(path: string, body: FormData): Promise<T> {
    return this.request(() => this.http.put<ApiEnvelope<T>>(this.url(path), body));
  }

  patch<T>(path: string, body: unknown): Promise<T> {
    return this.request(() => this.http.patch<ApiEnvelope<T>>(this.url(path), body));
  }

  delete<T = void>(path: string, body?: unknown): Promise<T> {
    return this.request(() =>
      this.http.delete<ApiEnvelope<T>>(
        this.url(path),
        body === undefined ? {} : { body },
      ),
    );
  }

  private async request<T>(
    factory: () => Observable<ApiEnvelope<T>>,
  ): Promise<T> {
    try {
      return this.unwrap(await firstValueFrom(factory()));
    } catch (error) {
      throw toApiError(error);
    }
  }

  private unwrap<T>(envelope: ApiEnvelope<T>): T {
    if (!envelope.success) {
      const fieldErrors = envelope.errors ?? {};
      throw new ApiError(
        200,
        envelope.message,
        fieldErrors,
        Object.keys(fieldErrors).length > 0 ? 'validation' : 'unknown',
      );
    }

    return envelope.data as T;
  }

  private url(path: string): string {
    return `${this.baseUrl}${path.startsWith('/') ? path : `/${path}`}`;
  }

  private toHttpParams(query?: QueryParams): HttpParams | undefined {
    if (!query) {
      return undefined;
    }

    let params = new HttpParams();
    for (const [key, value] of Object.entries(query)) {
      const values = Array.isArray(value) ? value : [value];
      for (const item of values) {
        if (item !== null && item !== undefined) {
          params = params.append(key, String(item));
        }
      }
    }

    return params;
  }
}
