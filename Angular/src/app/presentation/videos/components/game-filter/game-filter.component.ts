import {
  ChangeDetectionStrategy,
  Component,
  input,
  output,
} from '@angular/core';
import { Game } from '@domain/games/game';

@Component({
  selector: 'app-game-filter',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="flex flex-wrap items-center gap-2">
      <span class="mr-1 text-xs font-semibold uppercase tracking-wider text-gray-500">Game</span>
      <button
        type="button"
        [class]="chipClass(selectedId() === null)"
        [attr.aria-pressed]="selectedId() === null"
        (click)="select(null)"
      >
        All games
      </button>
      @for (game of games(); track game.id) {
        <button
          type="button"
          [class]="chipClass(selectedId() === game.id)"
          [attr.aria-pressed]="selectedId() === game.id"
          (click)="select(game.id)"
        >
          {{ game.name }}
        </button>
      }
    </div>
  `,
})
export class GameFilterComponent {
  readonly games = input.required<readonly Game[]>();
  readonly selectedId = input<number | null>(null);
  readonly selectionChange = output<number | null>();

  protected chipClass(active: boolean): string {
    return active
      ? 'btn btn-primary px-3 py-1.5 text-xs'
      : 'btn btn-ghost px-3 py-1.5 text-xs';
  }

  protected select(id: number | null): void {
    if (id !== this.selectedId()) {
      this.selectionChange.emit(id);
    }
  }
}
