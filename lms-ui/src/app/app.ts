import { Component, inject, signal, effect, computed } from '@angular/core';
import { NavigationEnd, Router, RouterOutlet, RouterLink, RouterLinkActive } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { filter } from 'rxjs';
import { AuthService } from './core/auth.service';
import { LeaveService } from './core/leave.service';
import { EmployeeService } from './core/employee.service';
import { NotificationService } from './core/notification.service';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive, MatIconModule],
  templateUrl: './app.html',
  styleUrl: './app.scss',
})
export class App {
  auth     = inject(AuthService);
  notifSvc = inject(NotificationService);
  private svc    = inject(LeaveService);
  private empSvc = inject(EmployeeService);
  router   = inject(Router);

  showNotifs   = signal(false);
  sidebarOpen  = signal(false);

  showExpiryWarning = computed(() => {
    const s = this.auth.secondsLeft();
    return s !== null && s > 0 && s < 600;
  });

  minutesLeft = computed(() => {
    const s = this.auth.secondsLeft();
    return s !== null ? Math.ceil(s / 60) : 0;
  });

  constructor() {
    this.router.events
      .pipe(filter(event => event instanceof NavigationEnd))
      .subscribe(() => {
        this.closeNotifs();
        this.closeSidebar();
      });

    effect(() => {
      if (this.auth.isAuth()) {
        this.empSvc.load();
        if (this.auth.role() === 'Manager' || this.auth.role() === 'HR') {
          this.loadPendingCount();
        }
      } else {
        this.notifSvc.setPendingCount(0);
        this.showNotifs.set(false);
      }
    });

    effect(() => {
      const s = this.auth.secondsLeft();
      if (s !== null && s <= 0) this.logout();
    });
  }

  toggleNotifs() {
    const opening = !this.showNotifs();
    this.showNotifs.set(opening);
    if (!opening) this.notifSvc.markAllRead();
  }

  toggleSidebar() {
    this.sidebarOpen.update(value => !value);
  }

  closeSidebar() {
    this.sidebarOpen.set(false);
  }

  closeNotifs() {
    this.showNotifs.set(false);
    this.notifSvc.markAllRead();
  }

  onNotifClick() {
    this.showNotifs.set(false);
    this.notifSvc.markAllRead();
    this.router.navigate(['/leaves']);
  }

  timeAgo(ts: number): string {
    const diff = Date.now() - ts;
    const mins = Math.floor(diff / 60000);
    if (mins < 1)  return 'just now';
    if (mins < 60) return `${mins}m ago`;
    const hrs = Math.floor(mins / 60);
    if (hrs < 24)  return `${hrs}h ago`;
    return `${Math.floor(hrs / 24)}d ago`;
  }

  loadPendingCount() {
    if (this.auth.role() === 'HR') {
      this.svc.getPendingForHr().subscribe({
        next: d => {
          this.notifSvc.setPendingCount(d.total);
          this.notifSvc.checkPendingQueue(d.items, 'hr-queue', id => this.empSvc.getName(id));
        },
        error: () => {}
      });
    } else {
      this.svc.getPendingForManager().subscribe({
        next: d => {
          this.notifSvc.setPendingCount(d.total);
          this.notifSvc.checkPendingQueue(d.items, 'manager-queue', id => this.empSvc.getName(id));
        },
        error: () => {}
      });
    }
  }

  initials() {
    const name = this.auth.name();
    if (name) return name.split(' ').map(w => w[0]).join('').toUpperCase().slice(0, 2);
    return this.auth.role()?.[0]?.toUpperCase() ?? '?';
  }

  logout() {
    this.auth.logout();
    this.closeSidebar();
    this.router.navigate(['/login']);
  }
}
