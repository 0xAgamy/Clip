import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PagePlaceholderComponent } from '@shared/ui/page-placeholder/page-placeholder.component';

@Component({
  selector: 'app-video-detail-page',
  standalone: true,
  imports: [PagePlaceholderComponent, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-page-placeholder
      eyebrow="Phase 4"
      title="Video details"
      description="Playback, metadata, and engagement for this clip will be wired to GET /api/videos/{{ publicId() }} in the videos phase."
    >
      <a routerLink="/" class="btn btn-ghost">Back to feed</a>
    </app-page-placeholder>
  `,
})
export class VideoDetailPageComponent {
  readonly publicId = input.required<string>();
}
