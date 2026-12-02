import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PagePlaceholderComponent } from '@shared/ui/page-placeholder/page-placeholder.component';

@Component({
  selector: 'app-verify-email-page',
  standalone: true,
  imports: [PagePlaceholderComponent, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-page-placeholder
      eyebrow="Phase 2"
      title="Verify your email"
      description="The OTP form, resend cooldown, and expiry handling will be added in the auth phase."
    >
      <a routerLink="/auth/login" class="btn btn-ghost">Back to sign in</a>
    </app-page-placeholder>
  `,
})
export class VerifyEmailPageComponent {}
