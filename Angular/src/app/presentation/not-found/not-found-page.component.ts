import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PagePlaceholderComponent } from '@shared/ui/page-placeholder/page-placeholder.component';

@Component({
  selector: 'app-not-found-page',
  standalone: true,
  imports: [PagePlaceholderComponent, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <app-page-placeholder
      eyebrow="404"
      title="Page not found"
      description="Looks like the page you are looking for is gone or never existed."
    >
      <a routerLink="/" class="btn btn-primary">Back to clips</a>
    </app-page-placeholder>
  `,
})
export class NotFoundPageComponent {}
