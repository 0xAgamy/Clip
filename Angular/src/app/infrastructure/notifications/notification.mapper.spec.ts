import { toNotification } from './notification.mapper';

describe('notification mappers', () => {
  it('maps a notification and parses its creation date', () => {
    const notification = toNotification({
      id: 9,
      type: 'NewVideo',
      message: 'Grace uploaded a new video: Speedrun',
      actorUserId: 'user-2',
      actorDisplayName: 'Grace',
      profileImageUrl: 'https://cdn/grace.png',
      videoPublicId: '11111111-1111-1111-1111-111111111111',
      videoTitle: 'Speedrun',
      isRead: false,
      createdAt: '2026-01-02T03:04:05Z',
    });

    expect(notification).toEqual({
      id: 9,
      type: 'NewVideo',
      message: 'Grace uploaded a new video: Speedrun',
      actorUserId: 'user-2',
      actorDisplayName: 'Grace',
      profileImageUrl: 'https://cdn/grace.png',
      videoPublicId: '11111111-1111-1111-1111-111111111111',
      videoTitle: 'Speedrun',
      isRead: false,
      createdAt: new Date('2026-01-02T03:04:05.000Z'),
    });
  });

  it('maps null actor and video fields as nulls', () => {
    const notification = toNotification({
      id: 1,
      type: 'NewVideo',
      message: null,
      actorUserId: null,
      actorDisplayName: null,
      profileImageUrl: null,
      videoPublicId: null,
      videoTitle: null,
      isRead: true,
      createdAt: '2026-01-02T03:04:05Z',
    });

    expect(notification.message).toBeNull();
    expect(notification.actorUserId).toBeNull();
    expect(notification.videoPublicId).toBeNull();
    expect(notification.isRead).toBe(true);
  });
});
