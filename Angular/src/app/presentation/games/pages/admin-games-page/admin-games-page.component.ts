import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PagePlaceholderComponent } from '@shared/ui/page-placeholder/page-placeholder.component';

@Component({
  selector: 'app-admin-games-page',
  standalone: true,
  imports: [PagePlaceholderComponent, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-page-placeholder
      eyebrow="Phase 3"
      title="Manage game catalog"
      description="This page is already protected by adminGuard. Create, update, and delete will call the ADMIN-only game endpoints in the games phase."
    >
      <a routerLink="/games" class="btn btn-ghost">View catalog</a>
    </app-page-placeholder>
  `,
})
export class AdminGamesPageComponent {}
