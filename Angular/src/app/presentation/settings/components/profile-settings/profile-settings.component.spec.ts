import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormGroup } from '@angular/forms';
import { UsersFacade } from '@application/users/users.facade';
import { UserProfile } from '@domain/users/user-profile';
import { ProfileSettingsComponent } from './profile-settings.component';

function profile(): UserProfile {
  return {
    userId: 'user-1',
    displayName: 'Ada',
    email: 'ada@example.com',
    bio: 'Old bio',
    profileImageUrl: null,
    createdAt: new Date('2026-01-02T03:04:05Z'),
    roles: ['USER'],
    followerCount: 0,
    followingCount: 0,
  };
}

type ProfileForm = FormGroup<{
  displayName: FormGroup['controls']['displayName'];
  bio: FormGroup['controls']['bio'];
}>;

describe('ProfileSettingsComponent', () => {
  let fixture: ComponentFixture<ProfileSettingsComponent>;
  let updateProfile: ReturnType<typeof vi.fn<UsersFacade['updateProfile']>>;

  beforeEach(async () => {
    updateProfile = vi.fn<UsersFacade['updateProfile']>().mockResolvedValue(profile());

    const users = {
      profile: signal<UserProfile | null>(profile()),
      updateProfile,
      uploadAvatar: vi.fn<UsersFacade['uploadAvatar']>(),
      deleteAvatar: vi.fn<UsersFacade['deleteAvatar']>(),
    };

    await TestBed.configureTestingModule({
      imports: [ProfileSettingsComponent],
      providers: [{ provide: UsersFacade, useValue: users }],
    }).compileComponents();

    fixture = TestBed.createComponent(ProfileSettingsComponent);
    fixture.detectChanges();
  });

  function form(): ProfileForm {
    return (fixture.componentInstance as unknown as { form: ProfileForm }).form;
  }

  it('initializes the form from the loaded profile and shows a read-only email', () => {
    expect(form().controls.displayName.value).toBe('Ada');
    expect(form().controls.bio.value).toBe('Old bio');

    const email = (fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>(
      '#settings-email',
    );

    expect(email?.value).toBe('ada@example.com');
    expect(email?.readOnly).toBe(true);
  });

  it('trims values before saving', async () => {
    form().controls.displayName.setValue('  Grace Hopper  ');
    form().controls.bio.setValue('  Compilers  ');

    const component = fixture.componentInstance as unknown as {
      save: () => Promise<void>;
    };
    await component.save();

    expect(updateProfile).toHaveBeenCalledWith({
      displayName: 'Grace Hopper',
      bio: 'Compilers',
    });
  });

  it('refuses to save a whitespace-only display name', async () => {
    form().controls.displayName.setValue('   ');

    const component = fixture.componentInstance as unknown as {
      save: () => Promise<void>;
    };
    await component.save();

    expect(updateProfile).not.toHaveBeenCalled();
    expect(form().controls.displayName.hasError('required')).toBe(true);
  });
});
