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
  selector: 'app-login-page',
  standalone: true,
  imports: [AuthCardComponent, FormAlertComponent, ReactiveFormsModule, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './login-page.component.html',
})
export class LoginPageComponent {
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
  protected readonly form = this.formBuilder.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required]],
  });

  constructor() {
    const params = this.route.snapshot.queryParamMap;
    const email = params.get('email');
    if (email) {
      this.form.controls.email.setValue(email);
    }

    if (params.get('verified') === '1') {
      this.notice.set('Email verified. Sign in to continue.');
    } else if (params.get('reset') === '1') {
      this.notice.set('Password updated. Sign in with your new password.');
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
      await this.auth.login(this.form.getRawValue());
      await this.router.navigateByUrl(this.returnUrl);
    } catch (error) {
      this.formError.set(
        toUserMessage(error, 'Unable to sign in. Check your details and try again.'),
      );
    } finally {
      this.submitting.set(false);
    }
  }
}
