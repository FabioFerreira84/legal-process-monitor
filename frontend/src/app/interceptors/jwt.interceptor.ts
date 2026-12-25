import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { AuthService } from '../services/auth.service';

export const jwtInterceptor: HttpInterceptorFn = (req, next) => {
  const token = inject(AuthService).token();
  if (!token) {
    return next(req);
  }

  const isOwnApi =
    req.url.startsWith('http://localhost:5000/api') ||
    req.url.startsWith('https://legal-process-monitor-api.onrender.com/api');

  if (!isOwnApi) {
    return next(req);
  }

  return next(
    req.clone({
      setHeaders: { Authorization: `Bearer ${token}` }
    })
  );
};
