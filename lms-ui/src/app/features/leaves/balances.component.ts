import { Component, OnInit, signal, inject } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import { LeaveService, LeaveBalance } from '../../core/leave.service';
import { SkeletonComponent } from '../../shared/skeleton.component';

const TYPE_META: Record<string, { icon: string; color: string; bg: string; total: number }> = {
  Annual:    { icon: 'beach_access',   color: '#2563eb', bg: '#dbeafe', total: 20 },
  Sick:      { icon: 'local_hospital', color: '#dc2626', bg: '#fee2e2', total: 10 },
  Casual:    { icon: 'coffee',         color: '#16a34a', bg: '#dcfce7', total: 10 },
  Maternity: { icon: 'child_care',     color: '#7c3aed', bg: '#ede9fe', total: 90 },
  Paternity: { icon: 'family_restroom',color: '#0891b2', bg: '#cffafe', total: 7  },
  Unpaid:    { icon: 'money_off',      color: '#9ca3af', bg: '#f3f4f6', total: 30 },
};

@Component({
  selector: 'app-balances',
  standalone: true,
  imports: [MatIconModule, SkeletonComponent],
  templateUrl: './balances.component.html',
  styleUrl: './balances.component.scss',
})
export class BalancesComponent implements OnInit {
  private svc = inject(LeaveService);

  balances = signal<LeaveBalance[]>([]);
  loading  = signal(true);

  ngOnInit() {
    this.svc.getMyBalances().subscribe({
      next: d => { this.balances.set(d); this.loading.set(false); },
      error: () => this.loading.set(false)
    });
  }

  meta(type: string) { return TYPE_META[type] ?? { icon: 'event', color: '#6b7280', bg: '#f3f4f6', total: 0 }; }
  used(b: LeaveBalance) { return Math.max(0, this.meta(b.leaveType).total - b.availableDays); }
  pct(b: LeaveBalance)  { const t = this.meta(b.leaveType).total; return t ? Math.round((b.availableDays / t) * 100) : 0; }
}
