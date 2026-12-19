import { inject, Injectable } from '@angular/core';
import { HubConnection, HubConnectionBuilder } from '@microsoft/signalr';
import { AuthFacade } from '@application/auth/auth.facade';
import { API_BASE_URL } from '@application/common/api-base-url.token';
import { NotificationHub } from '@application/notifications/ports/notification-hub';
import { UserNotification } from '@domain/users/user-notification';
import { NotificationContract } from './contracts/notification.contracts';
import { toNotification } from './notification.mapper';

@Injectable({ providedIn: 'root' })
export class SignalRNotificationHub extends NotificationHub {
  private readonly auth = inject(AuthFacade);
  private readonly apiBaseUrl = inject(API_BASE_URL).replace(/\/+$/, '');

  private connection: HubConnection | null = null;

  async start(onNotification: (notification: UserNotification) => void): Promise<void> {
    if (this.connection !== null) {
      return;
    }

    const connection = this.buildConnection();
    connection.on('NotificationReceived', (contract: NotificationContract) => {
      onNotification(toNotification(contract));
    });

    try {
      await connection.start();
      this.connection = connection;
    } catch (error) {
      // Live pushes are best-effort: the bell refetches from the list API,
      // and a later start() retries the connection. Warn so a dead hub
      // connection (e.g. missing proxy route in dev) is visible in devtools
      // instead of looking like "notifications only arrive on refresh".
      console.warn('Notifications hub connection failed; live pushes unavailable.', error);
      this.connection = null;
    }
  }

  async stop(): Promise<void> {
    const connection = this.connection;
    this.connection = null;

    if (connection !== null) {
      try {
        await connection.stop();
      } catch {
        // Already closed; nothing else to clean up.
      }
    }
  }

  protected buildConnection(): HubConnection {
    return new HubConnectionBuilder()
      .withUrl(`${this.apiBaseUrl}/hubs/notifications`, {
        accessTokenFactory: () => this.auth.accessToken() ?? '',
      })
      .withAutomaticReconnect()
      .build();
  }
}
