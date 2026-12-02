import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PagePlaceholderComponent } from '@shared/ui/page-placeholder/page-placeholder.component';

@Component({
  selector: 'app-forgot-password-page',
  standalone: true,
  imports: [PagePlaceholderComponent, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-page-placeholder
      eyebrow="Phase 2"
      title="Forgot your password?"
      description="Requesting a reset code and moving into the reset flow will be implemented with the rest of the auth pages."
    >
      <a routerLink="/auth/reset-password" class="btn btn-primary">I have a reset code</a>
      <a routerLink="/auth/login" class="btn btn-ghost">Back to sign in</a>
    </app-page-placeholder>
  `,
})
export class ForgotPasswordPageComponent {}
