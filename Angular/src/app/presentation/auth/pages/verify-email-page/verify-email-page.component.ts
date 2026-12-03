import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  inject,
  signal,
} from '@angular/core';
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

const RESEND_COOLDOWN_SECONDS = 60;

@Component({
  selector: 'app-verify-email-page',
  standalone: true,
  imports: [AuthCardComponent, FormAlertComponent, ReactiveFormsModule, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './verify-email-page.component.html',
})
export class VerifyEmailPageComponent {
  private readonly auth = inject(AuthFacade);
  private readonly formBuilder = inject(NonNullableFormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  private readonly returnUrl = safeReturnUrl(
    this.route.snapshot.queryParamMap.get('returnUrl'),
  );
  private cooldownTimer?: ReturnType<typeof setInterval>;

  protected readonly authLinksQuery = withReturnUrl({}, this.returnUrl);
  protected readonly submitting = signal(false);
  protected readonly resending = signal(false);
  protected readonly formError = signal<string | null>(null);
  protected readonly notice = signal<string | null>(null);
  protected readonly cooldownSeconds = signal(0);
  protected readonly form = this.formBuilder.group({
    email: ['', [Validators.required, Validators.email]],
    otp: ['', [Validators.required, Validators.pattern(/^\d{6}$/)]],
  });

  constructor() {
    this.destroyRef.onDestroy(() => this.stopCooldown());

    const params = this.route.snapshot.queryParamMap;
    const email = params.get('email');
    if (email) {
      this.form.controls.email.setValue(email);
    }

    if (params.get('sent') === '1') {
      this.notice.set('We sent a verification code. It expires in 5 minutes.');
      this.startCooldown(RESEND_COOLDOWN_SECONDS);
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
      await this.auth.verifyEmail({
        email: value.email.trim(),
        otp: value.otp.trim(),
      });

      await this.router.navigate(['/auth/login'], {
        queryParams: withReturnUrl(
          { email: value.email.trim(), verified: '1' },
          this.returnUrl,
        ),
      });
    } catch (error) {
      this.formError.set(
        toUserMessage(error, 'Unable to verify the code. Please try again.'),
      );
    } finally {
      this.submitting.set(false);
    }
  }

  protected async resend(): Promise<void> {
    if (this.cooldownSeconds() > 0 || this.resending()) {
      return;
    }

    if (this.form.controls.email.invalid) {
      this.form.controls.email.markAsTouched();
      return;
    }

    const email = this.form.controls.email.getRawValue().trim();
    this.resending.set(true);
    this.formError.set(null);

    try {
      const challenge = await this.auth.resendOtp(email);
      this.notice.set('A new verification code has been sent.');
      this.startCooldownFrom(challenge.resendAvailableAtUtc);
    } catch (error) {
      this.formError.set(
        toUserMessage(error, 'Unable to resend the code. Please try again.'),
      );
    } finally {
      this.resending.set(false);
    }
  }

  private startCooldownFrom(availableAt: Date): void {
    const seconds = Math.max(
      0,
      Math.ceil((availableAt.getTime() - Date.now()) / 1000),
    );
    this.startCooldown(seconds);
  }

  private startCooldown(seconds: number): void {
    this.stopCooldown();
    const endsAt = Date.now() + seconds * 1000;
    this.cooldownSeconds.set(seconds);

    this.cooldownTimer = setInterval(() => {
      const remaining = Math.max(0, Math.ceil((endsAt - Date.now()) / 1000));
      this.cooldownSeconds.set(remaining);
      if (remaining === 0) {
        this.stopCooldown();
      }
    }, 1000);
  }

  private stopCooldown(): void {
    if (this.cooldownTimer) {
      clearInterval(this.cooldownTimer);
      this.cooldownTimer = undefined;
    }
  }
}
