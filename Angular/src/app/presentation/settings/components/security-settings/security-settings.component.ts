import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import {
  AbstractControl,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { toUserMessage } from '@application/common/to-user-message';
import { UsersFacade } from '@application/users/users.facade';
import { FormAlertComponent } from '@shared/ui/form-alert/form-alert.component';
import { ToastService } from '@shared/ui/toast/toast.service';

function passwordsMatch(group: AbstractControl): ValidationErrors | null {
  const newPassword = group.get('newPassword')?.value ?? '';
  const confirm = group.get('confirmPassword');

  if (confirm === null || newPassword === '' || confirm.value === '') {
    return null;
  }

  return newPassword === confirm.value ? null : { passwordMismatch: true };
}

@Component({
  selector: 'app-security-settings',
  standalone: true,
  imports: [FormAlertComponent, ReactiveFormsModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './security-settings.component.html',
})
export class SecuritySettingsComponent {
  private readonly users = inject(UsersFacade);
  private readonly formBuilder = inject(NonNullableFormBuilder);
  private readonly toast = inject(ToastService);

  protected readonly form = this.formBuilder.group(
    {
      currentPassword: ['', [Validators.required]],
      newPassword: ['', [Validators.required, Validators.minLength(6)]],
      confirmPassword: ['', [Validators.required]],
    },
    { validators: passwordsMatch },
  );

  protected readonly submitting = signal(false);
  protected readonly formError = signal<string | null>(null);

  protected async submit(): Promise<void> {
    if (this.form.invalid || this.submitting()) {
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.formError.set(null);

    try {
      const value = this.form.getRawValue();
      await this.users.changePassword({
        currentPassword: value.currentPassword,
        newPassword: value.newPassword,
      });
      this.form.reset();
      this.toast.show('Password changed. Other sessions were signed out.', 'success');
    } catch (error) {
      this.formError.set(toUserMessage(error, 'Unable to change your password.'));
    } finally {
      this.submitting.set(false);
    }
  }
}
