import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { HubConnection } from '@microsoft/signalr';
import { AuthFacade } from '@application/auth/auth.facade';
import { API_BASE_URL } from '@application/common/api-base-url.token';
import { NotificationContract } from './contracts/notification.contracts';
import { SignalRNotificationHub } from './signalr-notification-hub.service';

class FakeConnection {
  handler: ((contract: NotificationContract) => void) | null = null;
  on = vi.fn((event: string, handler: (contract: NotificationContract) => void) => {
    expect(event).toBe('NotificationReceived');
    this.handler = handler;
  });
  start = vi.fn().mockResolvedValue(undefined);
  stop = vi.fn().mockResolvedValue(undefined);
}

class TestableSignalRNotificationHub extends SignalRNotificationHub {
  readonly fake = new FakeConnection();
  buildCount = 0;

  protected override buildConnection(): HubConnection {
    this.buildCount++;
    return this.fake as unknown as HubConnection;
  }
}

describe('SignalRNotificationHub', () => {
  let hub: TestableSignalRNotificationHub;
  const accessToken = signal<string | null>('token-1');

  beforeEach(() => {
    accessToken.set('token-1');

    TestBed.configureTestingModule({
      providers: [
        { provide: SignalRNotificationHub, useClass: TestableSignalRNotificationHub },
        { provide: API_BASE_URL, useValue: 'https://api.example/' },
        {
          provide: AuthFacade,
          useValue: { accessToken },
        },
      ],
    });

    hub = TestBed.inject(SignalRNotificationHub) as TestableSignalRNotificationHub;
  });

  it('starts once, forwards mapped DTOs, and stops', async () => {
    const received = vi.fn();
    await hub.start(received);
    await hub.start(received);

    expect(hub.buildCount).toBe(1);
    expect(hub.fake.start).toHaveBeenCalledTimes(1);

    hub.fake.handler?.({
      id: 9,
      type: 'NewVideo',
      message: 'Grace uploaded a new video: Speedrun',
      actorUserId: 'user-2',
      actorDisplayName: 'Grace',
      profileImageUrl: null,
      videoPublicId: 'video-9',
      videoTitle: 'Speedrun',
      isRead: false,
      createdAt: '2026-01-02T03:04:05Z',
    });

    expect(received).toHaveBeenCalledWith(
      expect.objectContaining({
        id: 9,
        videoPublicId: 'video-9',
        createdAt: new Date('2026-01-02T03:04:05.000Z'),
      }),
    );

    await hub.stop();
    expect(hub.fake.stop).toHaveBeenCalledTimes(1);
  });

  it('swallows a failed start so a later start can retry', async () => {
    hub.fake.start.mockRejectedValueOnce(new Error('negotiate failed'));

    await expect(hub.start(vi.fn())).resolves.toBeUndefined();
    await hub.start(vi.fn());

    expect(hub.buildCount).toBe(2);
  });
});
