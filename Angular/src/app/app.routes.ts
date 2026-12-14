import { Routes } from '@angular/router';
import { adminGuard } from '@core/auth/admin.guard';
import { authGuard } from '@core/auth/auth.guard';
import { AppShellComponent } from '@presentation/layout/app-shell/app-shell.component';

export const routes: Routes = [
  {
    path: '',
    component: AppShellComponent,
    children: [
      {
        path: '',
        pathMatch: 'full',
        title: 'Clips',
        loadComponent: () =>
          import('./presentation/videos/pages/feed-page/feed-page.component').then(
            (module) => module.FeedPageComponent,
          ),
      },
      {
        path: 'upload',
        title: 'Upload a clip',
        canActivate: [authGuard],
        loadComponent: () =>
          import('./presentation/videos/pages/upload-page/upload-page.component').then(
            (module) => module.UploadPageComponent,
          ),
      },
      {
        path: 'manage',
        title: 'Manage clips',
        canActivate: [authGuard],
        loadComponent: () =>
          import('./presentation/videos/pages/manage-page/manage-page.component').then(
            (module) => module.ManagePageComponent,
          ),
      },
      {
        path: 'videos',
        loadChildren: () =>
          import('./presentation/videos/videos.routes').then((module) => module.VIDEO_ROUTES),
      },
      {
        path: 'settings',
        title: 'Account settings',
        canActivate: [authGuard],
        loadComponent: () =>
          import('./presentation/settings/pages/settings-page/settings-page.component').then(
            (module) => module.SettingsPageComponent,
          ),
      },
      {
        path: 'games',
        loadChildren: () =>
          import('./presentation/games/games.routes').then((module) => module.GAME_ROUTES),
      },
      {
        path: 'admin/games',
        title: 'Manage games',
        canActivate: [adminGuard],
        loadComponent: () =>
          import('./presentation/games/pages/admin-games-page/admin-games-page.component').then(
            (module) => module.AdminGamesPageComponent,
          ),
      },
      {
        path: 'auth',
        loadChildren: () =>
          import('./presentation/auth/auth.routes').then((module) => module.AUTH_ROUTES),
      },
      {
        path: 'about',
        title: 'About',
        loadComponent: () =>
          import('./presentation/about/about-page.component').then(
            (module) => module.AboutPageComponent,
          ),
      },
      {
        path: '**',
        title: 'Page not found',
        loadComponent: () =>
          import('./presentation/not-found/not-found-page.component').then(
            (module) => module.NotFoundPageComponent,
          ),
      },
    ],
  },
];
