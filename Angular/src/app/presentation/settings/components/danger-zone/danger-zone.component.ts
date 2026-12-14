import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthFacade } from '@application/auth/auth.facade';
import { toUserMessage } from '@application/common/to-user-message';
import { FormAlertComponent } from '@shared/ui/form-alert/form-alert.component';

@Component({
  selector: 'app-danger-zone',
  standalone: true,
  imports: [FormAlertComponent, FormsModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './danger-zone.component.html',
})
export class DangerZoneComponent {
  private readonly auth = inject(AuthFacade);
  private readonly router = inject(Router);

  protected readonly confirming = signal(false);
  protected readonly deleting = signal(false);
  protected readonly password = signal('');
  protected readonly error = signal<string | null>(null);

  protected async confirmDelete(): Promise<void> {
    const password = this.password();

    if (password.length === 0 || this.deleting()) {
      return;
    }

    this.deleting.set(true);
    this.error.set(null);

    try {
      await this.auth.deleteAccount(password);
      await this.router.navigateByUrl('/');
    } catch (caught) {
      this.error.set(toUserMessage(caught, 'Unable to delete your account. Check your password.'));
    } finally {
      this.deleting.set(false);
    }
  }

  protected cancel(): void {
    this.confirming.set(false);
    this.password.set('');
    this.error.set(null);
  }
}
