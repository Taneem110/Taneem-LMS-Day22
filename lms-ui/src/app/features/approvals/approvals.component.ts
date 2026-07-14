import { Component, OnInit, signal, inject } from '@angular/core';
import { NgTemplateOutlet, SlicePipe, DatePipe } from '@angular/common';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { MatDialogModule, MatDialog } from '@angular/material/dialog';
import { MatTabsModule } from '@angular/material/tabs';
import { LeaveService, LeaveRequest } from '../../core/leave.service';
import { SkeletonComponent } from '../../shared/skeleton.component';
import { AuthService } from '../../core/auth.service';
import { ToastService } from '../../core/toast.service';
import { EmployeeService } from '../../core/employee.service';
import { NotificationService } from '../../core/notification.service';
import { ActionDialogComponent } from './action-dialog.component';

@Component({
  selector: 'app-approvals',
  standalone: true,
  imports: [NgTemplateOutlet, SlicePipe, DatePipe, MatIconModule, MatButtonModule,
            MatTabsModule, MatDialogModule, SkeletonComponent],
  templateUrl: './approvals.component.html',
  styleUrl: './approvals.component.scss',
})
export class ApprovalsComponent implements OnInit {
  private svc      = inject(LeaveService);
  private dialog   = inject(MatDialog);
  private toast    = inject(ToastService);
  private auth     = inject(AuthService);
  private empSvc   = inject(EmployeeService);
  private notifSvc = inject(NotificationService);

  managerQueue = signal<LeaveRequest[]>([]);
  hrQueue      = signal<LeaveRequest[]>([]);
  loading      = signal(true);
  role         = this.auth.role;

  ngOnInit() { this.load(); }

  load() {
    this.loading.set(true);
    this.svc.getPendingForManager().subscribe(d => {
      this.managerQueue.set(d.items);
      this.notifSvc.checkPendingQueue(d.items, 'manager-queue', id => this.empSvc.getName(id));
      if (this.auth.role() === 'Manager') {
        this.notifSvc.setPendingCount(d.total);
      }
    });
    this.svc.getPendingForHr().subscribe({
      next: d => {
        this.hrQueue.set(d.items);
        if (this.auth.role() === 'HR') {
          this.notifSvc.checkPendingQueue(d.items, 'hr-queue', id => this.empSvc.getName(id));
          this.notifSvc.setPendingCount(d.total);
        }
        this.loading.set(false);
      },
      error: () => this.loading.set(false)
    });
  }

  act(leave: LeaveRequest, level: string, action: 'approve' | 'reject') {
    this.dialog.open(ActionDialogComponent, { data: { leave, level, action }, width: '460px' })
      .afterClosed().subscribe(result => {
        if (result === true) {
          this.toast.success(action === 'approve' ? 'Leave approved.' : 'Leave rejected.');
          this.load();
        }
      });
  }

  empName(id: string)     { return this.empSvc.getName(id); }
  nameInitial(id: string) { return this.empSvc.getInitial(id); }

  typeColor(t: string) {
    const m: Record<string, string> = {
      Annual:'#2563eb', Sick:'#dc2626', Casual:'#16a34a',
      Maternity:'#7c3aed', Paternity:'#0891b2', Unpaid:'#9ca3af'
    };
    return m[t] ?? '#9ca3af';
  }
}
