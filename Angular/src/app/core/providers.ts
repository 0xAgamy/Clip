import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { inject, provideAppInitializer, type EnvironmentProviders, type Provider } from '@angular/core';
import { API_BASE_URL } from '@application/common/api-base-url.token';
import { AccessTokenParser } from '@application/auth/ports/access-token.parser';
import { AuthRepository } from '@application/auth/ports/auth.repository';
import { AuthTokenStorage } from '@application/auth/ports/auth-token-storage';
import { DeviceIdentity } from '@application/auth/ports/device-identity';
import { AuthFacade } from '@application/auth/auth.facade';
import { GameRepository } from '@application/games/ports/game.repository';
import { NotificationHub } from '@application/notifications/ports/notification-hub';
import { NotificationRepository } from '@application/notifications/ports/notification.repository';
import { UserRepository } from '@application/users/ports/user.repository';
import { MediaUploader } from '@application/videos/ports/media-uploader';
import { VideoRepository } from '@application/videos/ports/video.repository';
import { BrowserDeviceIdentity } from '@infrastructure/auth/browser-device.identity';
import { HttpAuthRepository } from '@infrastructure/auth/http-auth.repository';
import { JwtAccessTokenParser } from '@infrastructure/auth/jwt-access-token.parser';
import { LocalAuthTokenStorage } from '@infrastructure/auth/local-auth-token.storage';
import { HttpGameRepository } from '@infrastructure/games/http-game.repository';
import { HttpNotificationRepository } from '@infrastructure/notifications/http-notification.repository';
import { SignalRNotificationHub } from '@infrastructure/notifications/signalr-notification-hub.service';
import { HttpUserRepository } from '@infrastructure/users/http-user.repository';
import { HttpVideoRepository } from '@infrastructure/videos/http-video.repository';
import { S3MediaUploader } from '@infrastructure/videos/s3-media-uploader';
import { environment } from '@env/environment';
import { authInterceptor } from './http/auth.interceptor';
import { refreshTokenInterceptor } from './http/refresh-token.interceptor';

export const appProviders: (Provider | EnvironmentProviders)[] = [
  { provide: API_BASE_URL, useValue: environment.apiBaseUrl },
  { provide: AuthRepository, useClass: HttpAuthRepository },
  { provide: AuthTokenStorage, useClass: LocalAuthTokenStorage },
  { provide: DeviceIdentity, useClass: BrowserDeviceIdentity },
  { provide: AccessTokenParser, useClass: JwtAccessTokenParser },
  { provide: GameRepository, useClass: HttpGameRepository },
  { provide: VideoRepository, useClass: HttpVideoRepository },
  { provide: UserRepository, useClass: HttpUserRepository },
  { provide: NotificationRepository, useClass: HttpNotificationRepository },
  { provide: NotificationHub, useClass: SignalRNotificationHub },
  { provide: MediaUploader, useClass: S3MediaUploader },
  provideHttpClient(withInterceptors([authInterceptor, refreshTokenInterceptor])),
  provideAppInitializer(() => inject(AuthFacade).restoreSession()),
];
