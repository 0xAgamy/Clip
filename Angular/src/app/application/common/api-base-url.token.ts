import { InjectionToken } from '@angular/core';

/**
 * Origin of the Clips API, without a trailing slash. An empty string means
 * requests are relative and the dev server proxy forwards them.
 */
export const API_BASE_URL = new InjectionToken<string>('API_BASE_URL');
