import { Routes } from '@angular/router';

export const GAME_ROUTES: Routes = [
  {
    path: '',
    title: 'Games',
    loadComponent: () =>
      import('./pages/games-page/games-page.component').then(
        (module) => module.GamesPageComponent,
      ),
  },
];
