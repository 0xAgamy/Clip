import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PagePlaceholderComponent } from '@shared/ui/page-placeholder/page-placeholder.component';

@Component({
  selector: 'app-feed-page',
  standalone: true,
  imports: [PagePlaceholderComponent, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-page-placeholder
      eyebrow="Phase 4"
      title="Your clip feed is next"
      description="The shell, API boundary, and session restore are live. The PublicId-based video feed will replace this placeholder in the videos phase."
    >
      <a routerLink="/upload" class="btn btn-primary">Upload a clip</a>
      <a routerLink="/games" class="btn btn-ghost">Browse games</a>
    </app-page-placeholder>
  `,
})
export class FeedPageComponent {}
