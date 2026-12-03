import {
  ChangeDetectionStrategy,
  Component,
  DOCUMENT,
  inject,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { GamesFacade } from '@application/games/games.facade';
import { toUserMessage } from '@application/common/to-user-message';
import { FormAlertComponent } from '@shared/ui/form-alert/form-alert.component';
import { filter, fromEvent } from 'rxjs';
import { COVER_FILE_ACCEPT, validateCoverFile } from './cover-file.validation';

const PAGE_SIZE = 20;

@Component({
  selector: 'app-admin-games-page',
  standalone: true,
  imports: [FormAlertComponent, ReactiveFormsModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './admin-games-page.component.html',
})
export class AdminGamesPageComponent {
  private readonly games = inject(GamesFacade);
  private readonly formBuilder = inject(NonNullableFormBuilder);
  private readonly document = inject(DOCUMENT);

  protected readonly catalog = this.games;
  protected readonly createForm = this.formBuilder.group({
    name: ['', [Validators.required, Validators.maxLength(150)]],
  });
  protected readonly editForm = this.formBuilder.group({
    name: ['', [Validators.required, Validators.maxLength(150)]],
  });

  protected readonly saving = signal(false);
  protected readonly page = signal(1);
  protected readonly formError = signal<string | null>(null);
  protected readonly notice = signal<string | null>(null);
  protected readonly editingId = signal<number | null>(null);
  protected readonly pendingDeleteId = signal<number | null>(null);
  protected readonly coverBusyId = signal<number | null>(null);
  protected readonly coverAccept = COVER_FILE_ACCEPT;

  constructor() {
    void this.loadCatalog();

    // Presigned cover URLs outlive this component, so refresh after the cache expires.
    fromEvent(this.document, 'visibilitychange')
      .pipe(
        filter(() => this.document.visibilityState === 'visible'),
        takeUntilDestroyed(),
      )
      .subscribe(() => void this.loadCatalog());
  }

  protected async create(): Promise<void> {
    if (this.createForm.invalid) {
      this.createForm.markAllAsTouched();
      return;
    }

    const name = this.createForm.controls.name.getRawValue().trim();
    if (await this.mutate(() => this.games.createGame({ name }), 'Game created.')) {
      this.createForm.reset({ name: '' });
    }
  }

  protected startEdit(id: number, name: string): void {
    this.pendingDeleteId.set(null);
    this.formError.set(null);
    this.notice.set(null);
    this.editingId.set(id);
    this.editForm.reset({ name });
  }

  protected cancelEdit(): void {
    this.editingId.set(null);
    this.editForm.reset({ name: '' });
  }

  protected async saveEdit(id: number): Promise<void> {
    if (this.editForm.invalid) {
      this.editForm.markAllAsTouched();
      return;
    }

    const name = this.editForm.controls.name.getRawValue().trim();
    if (await this.mutate(() => this.games.updateGame(id, { name }), 'Game updated.')) {
      this.cancelEdit();
    }
  }

  protected async uploadCover(id: number, event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];

    // Allow picking the same file again after a failure.
    input.value = '';

    if (!file) {
      return;
    }

    this.formError.set(null);
    this.notice.set(null);

    const validationError = validateCoverFile(file);
    if (validationError) {
      this.formError.set(validationError);
      return;
    }

    this.coverBusyId.set(id);

    try {
      await this.games.uploadCover(id, file);
      this.notice.set('Cover image updated.');
      await this.loadCatalog();
    } catch (error) {
      this.formError.set(
        toUserMessage(error, 'Unable to upload the cover image.'),
      );
    } finally {
      this.coverBusyId.set(null);
    }
  }

  protected async removeCover(id: number): Promise<void> {
    this.coverBusyId.set(id);
    this.formError.set(null);
    this.notice.set(null);

    try {
      await this.games.removeCover(id);
      this.notice.set('Cover image removed.');
      await this.loadCatalog();
    } catch (error) {
      this.formError.set(
        toUserMessage(error, 'Unable to remove the cover image.'),
      );
    } finally {
      this.coverBusyId.set(null);
    }
  }

  protected requestDelete(id: number): void {
    this.editingId.set(null);
    this.formError.set(null);
    this.notice.set(null);
    this.pendingDeleteId.set(id);
  }

  protected cancelDelete(): void {
    this.pendingDeleteId.set(null);
  }

  protected goToPage(page: number): void {
    const totalPages = this.catalog.totalPages();
    if (page < 1 || page > totalPages || page === this.page()) {
      return;
    }

    this.page.set(page);
    void this.loadCatalog();
  }

  protected async confirmDelete(id: number): Promise<void> {
    if (await this.mutate(() => this.games.deleteGame(id), 'Game deleted.')) {
      this.pendingDeleteId.set(null);
    }
  }

  private async mutate(
    action: () => Promise<unknown>,
    successMessage: string,
  ): Promise<boolean> {
    this.saving.set(true);
    this.formError.set(null);
    this.notice.set(null);

    try {
      await action();
    } catch (error) {
      this.formError.set(
        toUserMessage(error, 'Unable to update the game catalog.'),
      );
      return false;
    } finally {
      this.saving.set(false);
    }

    this.notice.set(successMessage);
    await this.loadCatalog();
    return true;
  }

  private async loadCatalog(): Promise<void> {
    try {
      await this.games.load({ page: this.page(), pageSize: PAGE_SIZE });
    } catch {
      // The facade exposes the error message; the page only renders it.
      return;
    }

    // Deleting the last row on a page leaves it empty; step back to the last page.
    const totalPages = this.catalog.totalPages();
    if (totalPages > 0 && this.page() > totalPages) {
      this.page.set(totalPages);
      await this.loadCatalog();
    }
  }
}
