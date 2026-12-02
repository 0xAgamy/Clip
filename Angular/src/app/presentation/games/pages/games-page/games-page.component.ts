import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PagePlaceholderComponent } from '@shared/ui/page-placeholder/page-placeholder.component';

@Component({
  selector: 'app-games-page',
  standalone: true,
  imports: [PagePlaceholderComponent, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-page-placeholder
      eyebrow="Phase 3"
      title="Game catalog"
      description="The public catalog will read from GET /api/games and feed the video filters. No hard-coded game list will survive this phase."
    >
      <a routerLink="/" class="btn btn-ghost">Back to feed</a>
    </app-page-placeholder>
  `,
})
export class GamesPageComponent {}
