import { Routes } from '@angular/router';

export const routes: Routes = [
  {
    path: 'login',
    loadComponent: () =>
      import('./pages/login-page.component').then(m => m.LoginPageComponent)
  },
  {
    path: 'status/:token',
    loadComponent: () =>
      import('./pages/public-status-page.component').then(m => m.PublicStatusPageComponent)
  },
  {
    path: '',
    loadComponent: () => import('./app').then(m => m.App)
  },
  {
    path: '**',
    redirectTo: ''
  }
];
