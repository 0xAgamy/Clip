import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PagePlaceholderComponent } from '@shared/ui/page-placeholder/page-placeholder.component';

@Component({
  selector: 'app-reset-password-page',
  standalone: true,
  imports: [PagePlaceholderComponent, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-page-placeholder
      eyebrow="Phase 2"
      title="Choose a new password"
      description="The reset form will validate the password pair here and return the user to sign in."
    >
      <a routerLink="/auth/login" class="btn btn-ghost">Back to sign in</a>
    </app-page-placeholder>
  `,
})
export class ResetPasswordPageComponent {}
