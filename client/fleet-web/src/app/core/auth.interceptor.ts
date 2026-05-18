import { HttpInterceptorFn, HttpErrorResponse } from '@angular/common/http';
import { inject } from '@angular/core';
import { catchError, throwError } from 'rxjs';
import { AuthService } from './auth.service';

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  const auth = inject(AuthService);
  const token = auth.token();
  const urlLower = req.url.toLowerCase();
  // Never send a stale JWT on login — invalid Bearer can make auth middleware reject before the action runs.
  const attachAuth = token && !urlLower.includes('/api/auth/login');
  if (attachAuth) {
    req = req.clone({ setHeaders: { Authorization: `Bearer ${token}` } });
  }
  return next(req).pipe(
    catchError((err: unknown) => {
      if (err instanceof HttpErrorResponse && err.status === 401) {
        const url = req.url.toLowerCase();
        if (!url.includes('/api/auth/login') && auth.token()) {
          auth.logout();
        }
      }
      return throwError(() => err);
    })
  );
};
