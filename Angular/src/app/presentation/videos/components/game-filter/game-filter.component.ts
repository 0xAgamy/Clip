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
    <label class="block">
      <span class="sr-only">Game</span>
      <select class="input-field" aria-label="Filter by game" (change)="selectFromEvent($event)">
        <option value="" [selected]="selectedId() === null">All games</option>
        @for (game of games(); track game.id) {
          <option [value]="game.id" [selected]="selectedId() === game.id">
            {{ game.name }}
          </option>
        }
      </select>
    </label>
  `,
})
export class GameFilterComponent {
  readonly games = input.required<readonly Game[]>();
  readonly selectedId = input<number | null>(null);
  readonly selectionChange = output<number | null>();

  protected selectFromEvent(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    this.select(value === '' ? null : Number(value));
  }

  protected select(id: number | null): void {
    if (id !== this.selectedId()) {
      this.selectionChange.emit(id);
    }
  }
}
