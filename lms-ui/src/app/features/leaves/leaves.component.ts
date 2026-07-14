import { Component, OnInit, signal, inject } from '@angular/core';
import { DatePipe } from '@angular/common';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { MatDialogModule, MatDialog } from '@angular/material/dialog';
import { LeaveService, LeaveRequest } from '../../core/leave.service';
import { SkeletonComponent } from '../../shared/skeleton.component';
import { ToastService } from '../../core/toast.service';
import { NotificationService } from '../../core/notification.service';
import { SubmitDialogComponent } from './submit-dialog.component';

@Component({
  selector: 'app-leaves',
  standalone: true,
  imports: [DatePipe, MatIconModule, MatButtonModule, MatDialogModule, SkeletonComponent],
  templateUrl: './leaves.component.html',
  styleUrl: './leaves.component.scss',
})
export class LeavesComponent implements OnInit {
  private svc      = inject(LeaveService);
  private dialog   = inject(MatDialog);
  private toast    = inject(ToastService);
  private notifSvc = inject(NotificationService);

  leaves  = signal<LeaveRequest[]>([]);
  loading = signal(true);
  expandedReason = signal<string | null>(null);
  toggleReason(id: string) { this.expandedReason.update(v => v === id ? null : id); }

  ngOnInit() { this.load(); }

  load() {
    this.loading.set(true);
    this.svc.getMyLeaves().subscribe({
      next: d => { this.leaves.set(d); this.loading.set(false); this.notifSvc.checkLeaveUpdates(d); },
      error: () => this.loading.set(false)
    });
  }

  openSubmit() {
    this.dialog.open(SubmitDialogComponent, { width: '640px', maxHeight: '90vh' })
      .afterClosed().subscribe(ok => { if (ok) this.load(); });
  }

  withdraw(id: string) {
    this.svc.withdraw(id).subscribe({
      next:  () => { this.toast.success('Leave request withdrawn.'); this.load(); },
      error: e  => this.toast.fromError(e)
    });
  }

  cancel(id: string) {
    this.svc.cancel(id).subscribe({
      next:  () => { this.toast.success('Leave request cancelled.'); this.load(); },
      error: e  => this.toast.fromError(e)
    });
  }

  statusLabel(s: string): string {
    const m: Record<string, string> = {
      Submitted: 'Pending', ManagerApproved: 'Mgr Approved', HrApproved: 'Approved',
      ManagerRejected: 'Mgr Rejected', HrRejected: 'HR Rejected',
      Withdrawn: 'Withdrawn', Cancelled: 'Cancelled'
    };
    return m[s] ?? s;
  }

  badgeClass(s: string) {
    const m: Record<string, string> = {
      Submitted:'badge badge-blue', ManagerApproved:'badge badge-amber', HrApproved:'badge badge-green',
      ManagerRejected:'badge badge-red', HrRejected:'badge badge-red',
      Withdrawn:'badge badge-gray', Cancelled:'badge badge-gray'
    };
    return m[s] ?? 'badge badge-gray';
  }

  typeColor(t: string) {
    const m: Record<string, string> = {
      Annual:'#2563eb', Sick:'#dc2626', Casual:'#16a34a',
      Maternity:'#7c3aed', Paternity:'#0891b2', Unpaid:'#9ca3af'
    };
    return m[t] ?? '#9ca3af';
  }
}
