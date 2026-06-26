import { Routes } from '@angular/router';
import { authGuard } from './core/auth.guard';
import { managerGuard } from './core/role.guard';

export const routes: Routes = [
  {
    path: 'login',
    title: 'Sign In — LeaveMS',
    loadComponent: () => import('./features/auth/login.component').then(m => m.LoginComponent)
  },
  {
    path: 'dashboard',
    title: 'Dashboard — LeaveMS',
    loadComponent: () => import('./features/dashboard/dashboard.component').then(m => m.DashboardComponent),
    canActivate: [authGuard]
  },
  {
    path: 'leaves',
    title: 'My Leaves — LeaveMS',
    loadComponent: () => import('./features/leaves/leaves.component').then(m => m.LeavesComponent),
    canActivate: [authGuard]
  },
  {
    path: 'balances',
    title: 'Leave Balances — LeaveMS',
    loadComponent: () => import('./features/leaves/balances.component').then(m => m.BalancesComponent),
    canActivate: [authGuard]
  },
  {
    path: 'approvals',
    title: 'Approvals — LeaveMS',
    loadComponent: () => import('./features/approvals/approvals.component').then(m => m.ApprovalsComponent),
    canActivate: [authGuard, managerGuard]
  },
  {
    path: 'all-leaves',
    title: 'All Leaves — LeaveMS',
    loadComponent: () => import('./features/hr/all-leaves.component').then(m => m.AllLeavesComponent),
    canActivate: [authGuard, managerGuard]
  },
  {
    path: '',
    redirectTo: 'dashboard',
    pathMatch: 'full'
  },
  {
    path: '**',
    title: '404 — LeaveMS',
    loadComponent: () => import('./features/not-found/not-found.component').then(m => m.NotFoundComponent)
  },
];
