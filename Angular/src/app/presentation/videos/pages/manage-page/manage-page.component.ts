import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PagePlaceholderComponent } from '@shared/ui/page-placeholder/page-placeholder.component';

@Component({
  selector: 'app-manage-page',
  standalone: true,
  imports: [PagePlaceholderComponent, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-page-placeholder
      eyebrow="Phase 4"
      title="Manage your clips"
      description="Owned videos, status badges, and visibility controls will be backed by the video repository in the videos phase."
    >
      <a routerLink="/upload" class="btn btn-primary">Upload a clip</a>
    </app-page-placeholder>
  `,
})
export class ManagePageComponent {}
