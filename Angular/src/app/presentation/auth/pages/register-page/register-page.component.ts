import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PagePlaceholderComponent } from '@shared/ui/page-placeholder/page-placeholder.component';

@Component({
  selector: 'app-register-page',
  standalone: true,
  imports: [PagePlaceholderComponent, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-page-placeholder
      eyebrow="Phase 2"
      title="Create your account"
      description="Registration will submit to the pending-registration flow and continue to email OTP verification."
    >
      <a routerLink="/auth/login" class="btn btn-primary">I already have an account</a>
    </app-page-placeholder>
  `,
})
export class RegisterPageComponent {}
