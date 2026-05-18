import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

export const authGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  if (!auth.token()) {
    void router.navigateByUrl('/login');
    return false;
  }
  return true;
};

export const platformGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  if (!auth.isPlatformAdmin()) {
    void router.navigateByUrl('/app');
    return false;
  }
  return true;
};

export const tenantGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  if (!auth.tenantId() || !auth.isTenantUser()) {
    void router.navigateByUrl(auth.isPlatformAdmin() ? '/platform' : '/login');
    return false;
  }
  return true;
};

export const tenantAdminGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const router = inject(Router);
  if (!auth.isTenantAdmin()) {
    void router.navigateByUrl('/app/dashboard');
    return false;
  }
  return true;
};
