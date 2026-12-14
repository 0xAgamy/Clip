import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { UsersFacade } from '@application/users/users.facade';
import { UserSession } from '@domain/users/user-session';
import { SessionsSettingsComponent } from './sessions-settings.component';

function session(deviceId: string, isCurrent: boolean): UserSession {
  return {
    deviceId,
    deviceName: `Device ${deviceId}`,
    deviceType: 'desktop',
    createdAtUtc: new Date('2026-01-02T03:04:05Z'),
    lastUsedAtUtc: new Date('2026-01-03T03:04:05Z'),
    expiresAtUtc: new Date('2026-02-02T03:04:05Z'),
    isCurrent,
  };
}

describe('SessionsSettingsComponent', () => {
  let fixture: ComponentFixture<SessionsSettingsComponent>;
  let revokeSession: ReturnType<typeof vi.fn<UsersFacade['revokeSession']>>;

  beforeEach(async () => {
    revokeSession = vi.fn<UsersFacade['revokeSession']>().mockResolvedValue(undefined);

    const users = {
      sessions: signal<readonly UserSession[] | null>([
        session('device-a', true),
        session('device-b', false),
      ]),
      sessionsLoading: signal(false),
      sessionsError: signal<string | null>(null),
      revokeSession,
      loadSessions: vi.fn<UsersFacade['loadSessions']>(),
      revokeAllSessions: vi.fn<UsersFacade['revokeAllSessions']>(),
    };

    await TestBed.configureTestingModule({
      imports: [SessionsSettingsComponent],
      providers: [provideRouter([]), { provide: UsersFacade, useValue: users }],
    }).compileComponents();

    fixture = TestBed.createComponent(SessionsSettingsComponent);
    fixture.detectChanges();
  });

  it('flags the current device and only offers revoke for other sessions', () => {
    const root = fixture.nativeElement as HTMLElement;
    const text = root.textContent ?? '';
    const revokeButtons = Array.from(root.querySelectorAll<HTMLButtonElement>('button')).filter(
      (button) => button.textContent?.trim() === 'Revoke',
    );

    expect(text).toContain('Device device-a');
    expect(text).toContain('This device');
    expect(revokeButtons).toHaveLength(1);
  });

  it('revokes the other session when its button is clicked', () => {
    const root = fixture.nativeElement as HTMLElement;
    const revokeButton = Array.from(root.querySelectorAll<HTMLButtonElement>('button')).find(
      (button) => button.textContent?.trim() === 'Revoke',
    );

    revokeButton?.click();

    expect(revokeSession).toHaveBeenCalledWith('device-b');
  });
});
