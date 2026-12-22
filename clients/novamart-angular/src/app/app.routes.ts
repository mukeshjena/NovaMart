import { Routes } from '@angular/router';
import { authGuard } from './core/guards';

// LAZY LOADING: each page's code is downloaded only when it is first opened.
export const routes: Routes = [
  { path: '', loadComponent: () => import('./features/products').then(m => m.Products) },
  { path: 'login', loadComponent: () => import('./features/login').then(m => m.Login) },
  { path: 'orders', canActivate: [authGuard], loadComponent: () => import('./features/orders').then(m => m.Orders) },
  { path: 'sessions', canActivate: [authGuard], loadComponent: () => import('./features/sessions').then(m => m.Sessions) },
  { path: '**', redirectTo: '' },
];
