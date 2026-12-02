import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthFacade } from '@application/auth/auth.facade';
import { toUserMessage } from '@application/common/to-user-message';
import { VideosFacade } from '@application/videos/videos.facade';
import { FormAlertComponent } from '@shared/ui/form-alert/form-alert.component';
import { ToastService } from '@shared/ui/toast/toast.service';
import { formatDuration, formatRelativeDate } from '../../video-format';

const PAGE_SIZE = 12;

@Component({
  selector: 'app-manage-page',
  standalone: true,
  imports: [FormAlertComponent, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './manage-page.component.html',
})
export class ManagePageComponent {
  private readonly videos = inject(VideosFacade);
  private readonly auth = inject(AuthFacade);
  private readonly toast = inject(ToastService);

  protected readonly state = this.videos;
  protected readonly page = signal(1);
  protected readonly skeletons = [0, 1, 2];
  protected readonly pendingDeleteId = signal<string | null>(null);
  protected readonly deletingId = signal<string | null>(null);
  protected readonly actionError = signal<string | null>(null);

  protected readonly displayName = computed(
    () => this.auth.user()?.displayName ?? 'you',
  );

  constructor() {
    void this.reload();
  }

  protected duration(seconds: number): string {
    return formatDuration(seconds);
  }

  protected created(date: Date): string {
    return formatRelativeDate(date);
  }

  protected goToPage(page: number): void {
    const totalPages = this.state.mine()?.totalPages ?? 1;
    if (page < 1 || page > totalPages || page === this.page()) {
      return;
    }

    this.page.set(page);
    void this.reload();
  }

  protected async confirmDelete(publicId: string): Promise<void> {
    if (this.deletingId() !== null) {
      return;
    }

    this.deletingId.set(publicId);
    this.actionError.set(null);

    try {
      await this.videos.deleteVideo(publicId);
      this.pendingDeleteId.set(null);
      this.toast.show('Clip deleted.', 'success');
    } catch (error) {
      this.actionError.set(toUserMessage(error, 'Unable to delete this clip.'));
    } finally {
      this.deletingId.set(null);
    }
  }

  private async reload(): Promise<void> {
    const user = this.auth.user();
    if (!user) {
      return;
    }

    try {
      await this.videos.loadMine(user.id, { page: this.page(), pageSize: PAGE_SIZE });
    } catch {
      // The facade exposes the error message; the page only renders it.
    }
  }
}
