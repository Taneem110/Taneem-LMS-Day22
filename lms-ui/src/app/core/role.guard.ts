import { inject } from '@angular/core';
import { Router, CanActivateFn } from '@angular/router';
import { AuthService } from './auth.service';

export const managerGuard: CanActivateFn = () => {
  const auth = inject(AuthService);
  const role = auth.role();
  if (role === 'Manager' || role === 'HR') return true;
  return inject(Router).createUrlTree(['/dashboard']);
};
