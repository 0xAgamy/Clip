import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PagePlaceholderComponent } from '@shared/ui/page-placeholder/page-placeholder.component';

@Component({
  selector: 'app-upload-page',
  standalone: true,
  imports: [PagePlaceholderComponent, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-page-placeholder
      eyebrow="Phase 4"
      title="Upload a clip"
      description="This page is auth-guarded already. The presigned, direct-to-MinIO upload flow with progress and abort arrives in the videos phase."
    >
      <a routerLink="/manage" class="btn btn-ghost">Manage my clips</a>
    </app-page-placeholder>
  `,
})
export class UploadPageComponent {}
