import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import {
  NonNullableFormBuilder,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthFacade } from '@application/auth/auth.facade';
import { toUserMessage } from '@application/common/to-user-message';
import { AuthCardComponent } from '@presentation/auth/components/auth-card/auth-card.component';
import { FormAlertComponent } from '@shared/ui/form-alert/form-alert.component';
import { safeReturnUrl, withReturnUrl } from '../../auth-return-url';

@Component({
  selector: 'app-forgot-password-page',
  standalone: true,
  imports: [AuthCardComponent, FormAlertComponent, ReactiveFormsModule, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './forgot-password-page.component.html',
})
export class ForgotPasswordPageComponent {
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
  protected readonly form = this.formBuilder.group({
    email: [
      this.route.snapshot.queryParamMap.get('email') ?? '',
      [Validators.required, Validators.email],
    ],
  });

  protected async submit(): Promise<void> {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.formError.set(null);

    try {
      const email = this.form.controls.email.getRawValue().trim();
      await this.auth.forgotPassword(email);
      await this.router.navigate(['/auth/reset-password'], {
        queryParams: withReturnUrl(
          { email, sent: '1' },
          this.returnUrl,
        ),
      });
    } catch (error) {
      this.formError.set(
        toUserMessage(error, 'Unable to request a reset code. Please try again.'),
      );
    } finally {
      this.submitting.set(false);
    }
  }
}
