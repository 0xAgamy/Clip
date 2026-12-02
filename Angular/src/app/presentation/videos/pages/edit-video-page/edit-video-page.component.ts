import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PagePlaceholderComponent } from '@shared/ui/page-placeholder/page-placeholder.component';

@Component({
  selector: 'app-edit-video-page',
  standalone: true,
  imports: [PagePlaceholderComponent, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-page-placeholder
      eyebrow="Phase 4"
      title="Edit video"
      description="Metadata and visibility editing for {{ publicId() }} will land with the rest of the video feature."
    >
      <a routerLink="/manage" class="btn btn-ghost">Back to manage</a>
    </app-page-placeholder>
  `,
})
export class EditVideoPageComponent {
  readonly publicId = input.required<string>();
}
