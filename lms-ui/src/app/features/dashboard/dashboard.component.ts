import { Component, OnInit, signal, inject } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { MatDialogModule, MatDialog } from '@angular/material/dialog';
import { SkeletonComponent } from '../../shared/skeleton.component';
import { LeaveService, LeaveRequest, LeaveBalance } from '../../core/leave.service';
import { AuthService } from '../../core/auth.service';
import { NotificationService } from '../../core/notification.service';
import { SubmitDialogComponent } from '../leaves/submit-dialog.component';

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [DatePipe, RouterLink, MatIconModule, MatButtonModule, MatDialogModule, SkeletonComponent],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.scss',
})
export class DashboardComponent implements OnInit {
  private svc     = inject(LeaveService);
  private dialog  = inject(MatDialog);
  private notifSvc = inject(NotificationService);
  auth            = inject(AuthService);

  leaves   = signal<LeaveRequest[]>([]);
  balances = signal<LeaveBalance[]>([]);
  loading  = signal(true);

  firstName  = () => this.auth.name()?.split(' ')[0] ?? 'there';
  timeOfDay  = () => { const h = new Date().getHours(); return h < 12 ? 'morning' : h < 17 ? 'afternoon' : 'evening'; };
  recent        = () => this.leaves().slice(0, 5);
  totalRequests = () => this.leaves().length;
  pendingCount  = () => this.leaves().filter(l => l.status === 'Submitted' || l.status === 'ManagerApproved').length;
  approvedCount = () => this.leaves().filter(l => l.status === 'HrApproved').length;
  annualBalance = () => this.balances().find(b => b.leaveType === 'Annual')?.availableDays ?? '—';

  ngOnInit() {
    this.svc.getMyLeaves().subscribe(data => {
      this.leaves.set(data);
      this.loading.set(false);
      this.notifSvc.checkLeaveUpdates(data);
    });
    this.svc.getMyBalances().subscribe(data => this.balances.set(data));
  }

  openSubmit() {
    this.dialog.open(SubmitDialogComponent, { width: '620px', maxHeight: '90vh' })
      .afterClosed().subscribe(ok => { if (ok) this.ngOnInit(); });
  }

  statusLabel(s: string): string {
    const m: Record<string, string> = {
      Submitted: 'Pending', ManagerApproved: 'Mgr Approved', HrApproved: 'Approved',
      ManagerRejected: 'Mgr Rejected', HrRejected: 'HR Rejected',
      Withdrawn: 'Withdrawn', Cancelled: 'Cancelled'
    };
    return m[s] ?? s;
  }

  badgeClass(status: string) {
    const map: Record<string, string> = {
      Submitted: 'badge badge-blue', ManagerApproved: 'badge badge-amber',
      HrApproved: 'badge badge-green', ManagerRejected: 'badge badge-red',
      HrRejected: 'badge badge-red', Withdrawn: 'badge badge-gray', Cancelled: 'badge badge-gray'
    };
    return map[status] ?? 'badge badge-gray';
  }
}
