import { Routes } from '@angular/router';
import { authGuard } from '@core/auth/auth.guard';

export const VIDEO_ROUTES: Routes = [
  {
    path: ':publicId/edit',
    title: 'Edit video',
    canActivate: [authGuard],
    loadComponent: () =>
      import('./pages/edit-video-page/edit-video-page.component').then(
        (module) => module.EditVideoPageComponent,
      ),
  },
  {
    path: ':publicId',
    title: 'Video',
    loadComponent: () =>
      import('./pages/video-detail-page/video-detail-page.component').then(
        (module) => module.VideoDetailPageComponent,
      ),
  },
];
