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
  selector: 'app-register-page',
  standalone: true,
  imports: [AuthCardComponent, FormAlertComponent, ReactiveFormsModule, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './register-page.component.html',
})
export class RegisterPageComponent {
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
  protected readonly form = this.formBuilder.group(
    {
      userName: ['', [Validators.required, Validators.maxLength(100)]],
      email: ['', [Validators.required, Validators.email]],
      password: ['', [Validators.required, Validators.minLength(6)]],
      confirmPassword: ['', [Validators.required]],
    },
    { validators: passwordsMatch },
  );

  protected async submit(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.formError.set(null);

    try {
      const challenge = await this.auth.register(this.form.getRawValue());
      await this.router.navigate(['/auth/verify-email'], {
        queryParams: withReturnUrl(
          { email: challenge.email, sent: '1' },
          this.returnUrl,
        ),
      });
    } catch (error) {
      this.formError.set(
        toUserMessage(error, 'Unable to create your account. Please try again.'),
      );
    } finally {
      this.submitting.set(false);
    }
  }
}

function passwordsMatch(control: AbstractControl): ValidationErrors | null {
  const password = control.get('password')?.value;
  const confirmation = control.get('confirmPassword')?.value;
  return password === confirmation ? null : { passwordsMismatch: true };
}
