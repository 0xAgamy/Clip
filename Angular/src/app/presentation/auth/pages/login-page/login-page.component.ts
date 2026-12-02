import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PagePlaceholderComponent } from '@shared/ui/page-placeholder/page-placeholder.component';

@Component({
  selector: 'app-login-page',
  standalone: true,
  imports: [PagePlaceholderComponent, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-page-placeholder
      eyebrow="Phase 2"
      title="Sign in to Clips"
      description="The auth adapter, token storage, and returnUrl-aware guard are ready. The real login form arrives in the auth phase."
    >
      <a routerLink="/auth/register" class="btn btn-primary">Create account</a>
      <a routerLink="/auth/forgot-password" class="btn btn-ghost">Forgot password</a>
    </app-page-placeholder>
  `,
})
export class LoginPageComponent {}
