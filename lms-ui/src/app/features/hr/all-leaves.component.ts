import { Component, OnInit, signal, inject, computed } from '@angular/core';
import { DatePipe } from '@angular/common';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { FormsModule } from '@angular/forms';
import { LeaveService, LeaveRequest } from '../../core/leave.service';
import { EmployeeService } from '../../core/employee.service';
import { SkeletonComponent } from '../../shared/skeleton.component';

const STATUSES = ['All', 'Submitted', 'ManagerApproved', 'HrApproved', 'ManagerRejected', 'HrRejected', 'Withdrawn', 'Cancelled'];

@Component({
  selector: 'app-all-leaves',
  standalone: true,
  imports: [DatePipe, MatIconModule, MatButtonModule, FormsModule, SkeletonComponent],
  templateUrl: './all-leaves.component.html',
  styleUrl: './all-leaves.component.scss',
})
export class AllLeavesComponent implements OnInit {
  private svc = inject(LeaveService);
  empSvc      = inject(EmployeeService);

  leaves      = signal<LeaveRequest[]>([]);
  loading     = signal(true);
  statusFilter = 'All';
  searchQuery  = '';
  statuses     = STATUSES;

  filtered = computed(() => {
    const q = this.searchQuery.toLowerCase();
    return this.leaves().filter(r => {
      const nameMatch = !q || this.empSvc.getName(r.employeeId).toLowerCase().includes(q);
      return nameMatch;
    });
  });

  ngOnInit() { this.load(); }

  load() {
    this.loading.set(true);
    const status = this.statusFilter === 'All' ? undefined : this.statusFilter;
    this.svc.getAllLeaves(status).subscribe({
      next:  d  => { this.leaves.set(d.items); this.loading.set(false); },
      error: () => this.loading.set(false)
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
