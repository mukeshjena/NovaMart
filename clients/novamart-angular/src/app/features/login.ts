import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { AuthService } from '../core/auth.service';

@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule],
  template: `
    <h2>Sign in</h2>
    <form class="card" [formGroup]="form" (ngSubmit)="submit('login')">
      <input type="email" formControlName="email" placeholder="Email">
      <input type="password" formControlName="password" placeholder="Password (8+ characters)">
      <button [disabled]="form.invalid">Login</button>
      <button type="button" [disabled]="form.invalid" (click)="submit('register')">Register</button>
      @if (error()) { <p class="error">{{ error() }}</p> }
    </form>`,
})
export class Login {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  readonly error = signal('');
  // REACTIVE FORM: the form model and its validators are defined in code.
  readonly form = inject(FormBuilder).nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required, Validators.minLength(8)]],
  });

  submit(action: 'login' | 'register') {
    this.error.set('');
    this.auth[action](this.form.getRawValue()).subscribe({
      next: () => this.router.navigateByUrl(this.route.snapshot.queryParamMap.get('returnUrl') ?? '/'),
      error: (e: HttpErrorResponse) => this.error.set(e.error?.title ?? 'Sign in failed'),
    });
  }
}
