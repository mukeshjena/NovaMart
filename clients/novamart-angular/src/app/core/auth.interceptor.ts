import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, switchMap, throwError } from 'rxjs';
import { AuthService } from './auth.service';

// INTERCEPTOR: the front-end version of middleware. Every HTTP request passes through it.
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  const withToken = () =>
    auth.token ? req.clone({ setHeaders: { Authorization: `Bearer ${auth.token}` } }) : req; // requests are immutable

  return next(withToken()).pipe(
    catchError((error: HttpErrorResponse) => {
      const isAuthCall = /\/api\/auth\/(login|register|refresh)/.test(req.url);
      if (error.status !== 401 || isAuthCall || !auth.token) return throwError(() => error);
      // The access token expired: get a new one, then repeat the request once.
      return auth.refresh().pipe(switchMap(() => next(withToken())));
    }),
  );
};
