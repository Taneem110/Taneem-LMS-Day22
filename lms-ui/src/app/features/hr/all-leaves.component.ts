import { Component, OnInit, signal, inject } from '@angular/core';
import { DatePipe } from '@angular/common';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { FormsModule } from '@angular/forms';
import { LeaveService, LeaveRequest } from '../../core/leave.service';
import { EmployeeService } from '../../core/employee.service';
import { SkeletonComponent } from '../../shared/skeleton.component';

const STATUSES = ['All', 'Submitted', 'ManagerApproved', 'HrApproved', 'ManagerRejected', 'HrRejected', 'Withdrawn', 'Cancelled'];
const PAGE_SIZE = 20;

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

  leaves       = signal<LeaveRequest[]>([]);
  loading      = signal(true);
  total        = signal(0);
  page         = signal(1);
  statusFilter = 'All';
  searchQuery  = signal('');
  statuses     = STATUSES;

  get totalPages() { return Math.max(1, Math.ceil(this.total() / PAGE_SIZE)); }

  expandedReason = signal<string | null>(null);
  toggleReason(id: string) { this.expandedReason.update(v => v === id ? null : id); }

  private searchDebounce?: ReturnType<typeof setTimeout>;

  // Status filter change always resets to page 1
  onStatusChange() { this.load(1); }

  // Search: debounce 300 ms, reset to page 1
  onSearchChange(q: string) {
    this.searchQuery.set(q);
    clearTimeout(this.searchDebounce);
    this.searchDebounce = setTimeout(() => this.load(1), 300);
  }

  ngOnInit() { this.load(1); }

  load(p = this.page()) {
    this.page.set(p);
    this.loading.set(true);
    const status = this.statusFilter === 'All' ? undefined : this.statusFilter;
    const name   = this.searchQuery().trim() || undefined;
    this.svc.getAllLeaves(status, name, p, PAGE_SIZE).subscribe({
      next:  d  => { this.leaves.set(d.items); this.total.set(d.total); this.loading.set(false); },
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
