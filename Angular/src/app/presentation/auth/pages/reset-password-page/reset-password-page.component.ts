import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import {
  AbstractControl,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthFacade } from '@application/auth/auth.facade';
import { toUserMessage } from '@application/common/to-user-message';
import { AuthCardComponent } from '@presentation/auth/components/auth-card/auth-card.component';
import { FormAlertComponent } from '@shared/ui/form-alert/form-alert.component';
import { safeReturnUrl, withReturnUrl } from '../../auth-return-url';

@Component({
  selector: 'app-reset-password-page',
  standalone: true,
  imports: [AuthCardComponent, FormAlertComponent, ReactiveFormsModule, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './reset-password-page.component.html',
})
export class ResetPasswordPageComponent {
  private readonly auth = inject(AuthFacade);
  private readonly formBuilder = inject(NonNullableFormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  private readonly returnUrl = safeReturnUrl(
    this.route.snapshot.queryParamMap.get('returnUrl'),
  );

  protected readonly authLinksQuery = withReturnUrl({}, this.returnUrl);
  protected readonly submitting = signal(false);
  protected readonly formError = signal<string | null>(null);
  protected readonly notice = signal<string | null>(null);
  protected readonly form = this.formBuilder.group(
    {
      email: ['', [Validators.required, Validators.email]],
      code: ['', [Validators.required, Validators.pattern(/^\d{6}$/)]],
      newPassword: ['', [Validators.required, Validators.minLength(6)]],
      confirmPassword: ['', [Validators.required]],
    },
    { validators: passwordsMatch },
  );

  constructor() {
    const params = this.route.snapshot.queryParamMap;
    const email = params.get('email');
    if (email) {
      this.form.controls.email.setValue(email);
    }

    const code = params.get('code');
    if (code) {
      this.form.controls.code.setValue(code);
    }

    if (params.get('sent') === '1') {
      this.notice.set(
        'If an account exists for that email, a reset code is on its way. It expires in 15 minutes.',
      );
    }
  }

  protected async submit(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.formError.set(null);

    try {
      const value = this.form.getRawValue();
      const email = value.email.trim();

      await this.auth.resetPassword({
        email,
        code: value.code.trim(),
        newPassword: value.newPassword,
        confirmPassword: value.confirmPassword,
      });

      await this.router.navigate(['/auth/login'], {
        queryParams: withReturnUrl({ email, reset: '1' }, this.returnUrl),
      });
    } catch (error) {
      this.formError.set(
        toUserMessage(error, 'Unable to reset your password. Please try again.'),
      );
    } finally {
      this.submitting.set(false);
    }
  }
}

function passwordsMatch(control: AbstractControl): ValidationErrors | null {
  const password = control.get('newPassword')?.value;
  const confirmation = control.get('confirmPassword')?.value;
  return password === confirmation ? null : { passwordsMismatch: true };
}
