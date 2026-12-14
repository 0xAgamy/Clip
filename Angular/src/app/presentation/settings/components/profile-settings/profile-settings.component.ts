import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  signal,
  untracked,
} from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { toUserMessage } from '@application/common/to-user-message';
import { UsersFacade } from '@application/users/users.facade';
import { FormAlertComponent } from '@shared/ui/form-alert/form-alert.component';
import { ToastService } from '@shared/ui/toast/toast.service';
import { AVATAR_FILE_ACCEPT, validateAvatarFile } from '../../avatar-file.validation';

@Component({
  selector: 'app-profile-settings',
  standalone: true,
  imports: [FormAlertComponent, ReactiveFormsModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './profile-settings.component.html',
})
export class ProfileSettingsComponent {
  private readonly users = inject(UsersFacade);
  private readonly formBuilder = inject(NonNullableFormBuilder);
  private readonly toast = inject(ToastService);

  protected readonly profile = this.users.profile;
  protected readonly accept = AVATAR_FILE_ACCEPT;

  protected readonly form = this.formBuilder.group({
    displayName: ['', [Validators.required, Validators.maxLength(50)]],
    bio: ['', [Validators.maxLength(500)]],
  });

  protected readonly saving = signal(false);
  protected readonly uploading = signal(false);
  protected readonly removing = signal(false);
  protected readonly formError = signal<string | null>(null);
  protected readonly avatarError = signal<string | null>(null);
  protected readonly imageFailed = signal(false);

  protected readonly initial = computed(
    () => this.profile()?.displayName.charAt(0).toUpperCase() || '?',
  );
  protected readonly hasAvatar = computed(
    () => this.profile()?.profileImageUrl != null && !this.imageFailed(),
  );

  private formInitialized = false;

  constructor() {
    effect(() => {
      const profile = this.profile();

      untracked(() => {
        this.imageFailed.set(false);

        if (profile !== null && !this.formInitialized) {
          this.formInitialized = true;
          this.form.reset({
            displayName: profile.displayName,
            bio: profile.bio ?? '',
          });
        }
      });
    });
  }

  protected async save(): Promise<void> {
    if (this.form.invalid || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }

    const value = this.form.getRawValue();
    const displayName = value.displayName.trim();

    if (displayName.length === 0) {
      this.form.controls.displayName.setErrors({ required: true });
      this.form.markAllAsTouched();
      return;
    }

    this.saving.set(true);
    this.formError.set(null);

    try {
      await this.users.updateProfile({
        displayName,
        bio: value.bio.trim() || null,
      });
      this.form.markAsPristine();
      this.toast.show('Profile updated.', 'success');
    } catch (error) {
      this.formError.set(toUserMessage(error, 'Unable to update your profile.'));
    } finally {
      this.saving.set(false);
    }
  }

  protected async onAvatarSelected(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.item(0);
    input.value = '';

    if (file === null || file === undefined) {
      return;
    }

    const validationError = validateAvatarFile(file);

    if (validationError !== null) {
      this.avatarError.set(validationError);
      return;
    }

    this.uploading.set(true);
    this.avatarError.set(null);

    try {
      await this.users.uploadAvatar(file);
      this.toast.show('Avatar updated.', 'success');
    } catch (error) {
      this.avatarError.set(toUserMessage(error, 'Unable to update your avatar.'));
    } finally {
      this.uploading.set(false);
    }
  }

  protected async removeAvatar(): Promise<void> {
    if (this.removing()) {
      return;
    }

    this.removing.set(true);
    this.avatarError.set(null);

    try {
      await this.users.deleteAvatar();
      this.toast.show('Avatar removed.', 'success');
    } catch (error) {
      this.avatarError.set(toUserMessage(error, 'Unable to remove your avatar.'));
    } finally {
      this.removing.set(false);
    }
  }
}
