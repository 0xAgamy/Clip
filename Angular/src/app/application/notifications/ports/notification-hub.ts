import { UserNotification } from '@domain/users/user-notification';

export abstract class NotificationHub {
  abstract start(onNotification: (notification: UserNotification) => void): Promise<void>;

  abstract stop(): Promise<void>;
}
