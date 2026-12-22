import { Component, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from './core/auth.service';
import { OrderService } from './core/order.service';

// STANDALONE COMPONENT: it lists its own imports; no NgModule is needed.
@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    <nav>
      <a routerLink="/" routerLinkActive="active" [routerLinkActiveOptions]="{ exact: true }">Products</a>
      <a routerLink="/orders" routerLinkActive="active">Orders ({{ orders.cart().length }})</a>
      @if (auth.user(); as user) {
        <a routerLink="/sessions" routerLinkActive="active">Sessions</a>
        <button (click)="logout()">Logout {{ user.email }}</button>
      } @else {
        <a routerLink="/login">Sign in</a>
      }
    </nav>
    <main><router-outlet /></main>`,
})
export class App {
  readonly auth = inject(AuthService);
  readonly orders = inject(OrderService);
  private readonly router = inject(Router);

  logout() { this.auth.logout().subscribe(() => this.router.navigateByUrl('/login')); }
}
