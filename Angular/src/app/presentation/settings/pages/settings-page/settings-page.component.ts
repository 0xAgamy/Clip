import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  effect,
  inject,
  signal,
  untracked,
} from '@angular/core';
import { UsersFacade } from '@application/users/users.facade';
import { FormAlertComponent } from '@shared/ui/form-alert/form-alert.component';
import { formatDate } from '../../../videos/video-format';
import { DangerZoneComponent } from '../../components/danger-zone/danger-zone.component';
import { FollowsSettingsComponent } from '../../components/follows-settings/follows-settings.component';
import { ProfileSettingsComponent } from '../../components/profile-settings/profile-settings.component';
import { SecuritySettingsComponent } from '../../components/security-settings/security-settings.component';
import { SessionsSettingsComponent } from '../../components/sessions-settings/sessions-settings.component';

type SettingsSection = 'profile' | 'security' | 'sessions' | 'following' | 'danger';

const SECTION_IDS: readonly SettingsSection[] = [
  'profile',
  'security',
  'sessions',
  'following',
  'danger',
];

@Component({
  selector: 'app-settings-page',
  standalone: true,
  imports: [
    DangerZoneComponent,
    FollowsSettingsComponent,
    FormAlertComponent,
    ProfileSettingsComponent,
    SecuritySettingsComponent,
    SessionsSettingsComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './settings-page.component.html',
})
export class SettingsPageComponent {
  private readonly users = inject(UsersFacade);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly profile = this.users.profile;
  protected readonly profileLoading = this.users.profileLoading;
  protected readonly profileError = this.users.profileError;

  protected readonly activeSection = signal<SettingsSection>('profile');
  protected readonly bannerImageFailed = signal(false);

  protected readonly memberSince = computed(() => {
    const profile = this.profile();

    return profile === null ? '' : formatDate(profile.createdAt);
  });
  protected readonly roleBadges = computed(() =>
    (this.profile()?.roles ?? []).filter((role) => role !== 'USER'),
  );
  protected readonly bannerInitial = computed(
    () => this.profile()?.displayName.charAt(0).toUpperCase() || '?',
  );
  protected readonly hasBannerAvatar = computed(
    () => (this.profile()?.profileImageUrl ?? null) !== null && !this.bannerImageFailed(),
  );

  private trackedBannerAvatarUrl: string | null | undefined;
  private observer: IntersectionObserver | null = null;
  private suppressUntil = 0;

  constructor() {
    void this.load();

    effect(() => {
      const url = this.profile()?.profileImageUrl ?? null;

      if (url !== this.trackedBannerAvatarUrl) {
        this.trackedBannerAvatarUrl = url;
        untracked(() => this.bannerImageFailed.set(false));
      }
    });

    effect(() => {
      if (this.profile() !== null) {
        untracked(() => this.observeSections());
      }
    });

    // Profile may already be loaded before the sections render.
    afterNextRender(() => {
      if (this.profile() !== null) {
        this.observeSections();
      }
    });

    this.destroyRef.onDestroy(() => this.observer?.disconnect());
  }

  protected selectSection(section: SettingsSection): void {
    this.activeSection.set(section);
    // Ignore scroll-spy updates while the smooth scroll passes other sections.
    this.suppressUntil = Date.now() + 900;
    // Buttons (not fragment anchors) so the router never sees a URL change.
    document
      .getElementById(`settings-${section}`)
      ?.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }

  protected async retry(): Promise<void> {
    await this.load();
  }

  private observeSections(): void {
    if (typeof IntersectionObserver === 'undefined') {
      return;
    }

    this.observer?.disconnect();
    this.observer = new IntersectionObserver(
      (entries) => {
        if (Date.now() < this.suppressUntil) {
          return;
        }

        for (const entry of entries) {
          if (entry.isIntersecting) {
            const section = (entry.target as HTMLElement).dataset['section'];

            if (section !== undefined) {
              this.activeSection.set(section as SettingsSection);
            }
          }
        }
      },
      { rootMargin: '-15% 0px -45% 0px' },
    );

    for (const section of SECTION_IDS) {
      const element = document.getElementById(`settings-${section}`);

      if (element !== null) {
        this.observer.observe(element);
      }
    }
  }

  private async load(): Promise<void> {
    try {
      await this.users.loadProfile();
    } catch {
      // The page exposes the profile error with a retry action.
    }

    try {
      await this.users.loadSessions();
    } catch {
      // The sessions section renders its own error with a retry action.
    }
  }
}
