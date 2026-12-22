import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, catchError, finalize, shareReplay, switchMap, tap, throwError } from 'rxjs';
import { AuthResponse, Credentials } from './models';

// SERVICE + DEPENDENCY INJECTION: one instance for the whole app (providedIn root).
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);

  // SIGNALS: reactive values. The access token lives only in memory (not localStorage, to limit XSS damage).
  private readonly session = signal<AuthResponse | null>(null);
  private refreshing$: Observable<AuthResponse> | null = null;

  readonly user = this.session.asReadonly();
  readonly isLoggedIn = computed(() => this.session() !== null);
  readonly isAdmin = computed(() => this.session()?.roles.includes('Admin') ?? false);

  get token() { return this.session()?.accessToken; }

  login(credentials: Credentials) {
    return this.http.post<AuthResponse>('/api/auth/login', credentials).pipe(tap(r => this.session.set(r)));
  }

  register(credentials: Credentials) {
    return this.http.post('/api/auth/register', credentials).pipe(switchMap(() => this.login(credentials)));
  }

  // SINGLE FLIGHT: many failed requests share ONE refresh call. Two calls with the same
  // refresh token would look like token theft to the server.
  refresh(): Observable<AuthResponse> {
    this.refreshing$ ??= this.http.post<AuthResponse>('/api/auth/refresh', {}).pipe(
      tap(r => this.session.set(r)),
      catchError(error => { this.session.set(null); return throwError(() => error); }),
      finalize(() => (this.refreshing$ = null)),
      shareReplay(1),
    );
    return this.refreshing$;
  }

  logout() {
    return this.http.post('/api/auth/logout', {}).pipe(finalize(() => this.session.set(null)));
  }
}
