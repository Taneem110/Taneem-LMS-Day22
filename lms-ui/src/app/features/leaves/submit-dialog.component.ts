import { Component, inject, signal, computed } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { MatInputModule } from '@angular/material/input';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatNativeDateModule } from '@angular/material/core';
import { MatTooltipModule } from '@angular/material/tooltip';
import { LeaveService } from '../../core/leave.service';
import { ToastService } from '../../core/toast.service';
import { AuthService } from '../../core/auth.service';

const LEAVE_OPTIONS = [
  { value: 'Annual',    label: 'Annual',    icon: 'beach_access',    color: '#2563eb', notice: true,  maxDays: null, hint: '3 days notice required' },
  { value: 'Sick',      label: 'Sick',      icon: 'local_hospital',  color: '#dc2626', notice: false, maxDays: null, hint: null },
  { value: 'Casual',    label: 'Casual',    icon: 'coffee',          color: '#16a34a', notice: false, maxDays: 3,    hint: 'Max 3 days' },
  { value: 'Maternity', label: 'Maternity', icon: 'child_care',      color: '#7c3aed', notice: false, maxDays: 90,   hint: '90 calendar days' },
  { value: 'Paternity', label: 'Paternity', icon: 'family_restroom', color: '#0891b2', notice: false, maxDays: 7,    hint: '7 calendar days' },
  { value: 'Unpaid',    label: 'Unpaid',    icon: 'money_off',       color: '#9ca3af', notice: true,  maxDays: null, hint: '3 days notice required' },
];

@Component({
  selector: 'app-submit-dialog',
  standalone: true,
  imports: [FormsModule, MatDialogModule, MatFormFieldModule, MatSelectModule,
            MatInputModule, MatButtonModule, MatIconModule, MatDatepickerModule,
            MatNativeDateModule, MatTooltipModule],
  templateUrl: './submit-dialog.component.html',
  styleUrl: './submit-dialog.component.scss',
})
export class SubmitDialogComponent {
  private svc   = inject(LeaveService);
  private toast = inject(ToastService);
  private ref   = inject(MatDialogRef<SubmitDialogComponent>);
  private auth  = inject(AuthService);

  options   = computed(() => {
    const gender = this.auth.gender();
    return LEAVE_OPTIONS.filter(o => {
      if (o.value === 'Maternity' && gender !== 'Female') return false;
      if (o.value === 'Paternity' && gender !== 'Male')   return false;
      return true;
    });
  });
  leaveType = signal('Annual');
  fromDate: Date | null = null;
  toDate:   Date | null = null;
  loading   = signal(false);
  error     = signal('');

  selectedOption = computed(() => this.options().find(o => o.value === this.leaveType()));

  selectType(value: string) {
    this.leaveType.set(value);
    this.fromDate = null;
    this.toDate   = null;
    this.error.set('');
  }

  minFromDate(): Date {
    const today = new Date();
    today.setHours(0, 0, 0, 0);
    const opt = this.selectedOption();
    if (opt?.notice) {
      // Skip weekends when advancing 3 days so user isn't blocked on Friday
      let d = new Date(today);
      let added = 0;
      while (added < 3) {
        d.setDate(d.getDate() + 1);
        if (d.getDay() !== 0 && d.getDay() !== 6) added++;
      }
      return d;
    }
    // For other types, must be today or future (skip to Monday if today is weekend)
    const day = today.getDay();
    if (day === 6) { today.setDate(today.getDate() + 2); }
    if (day === 0) { today.setDate(today.getDate() + 1); }
    return today;
  }

  // Block weekends in the calendar for non-Maternity/Paternity types
  workdayFilter = (d: Date | null): boolean => {
    if (!d) return false;
    const lt = this.leaveType();
    if (lt === 'Maternity' || lt === 'Paternity') return true;
    const day = d.getDay();
    return day !== 0 && day !== 6;
  };

  calcDays(): number {
    if (!this.fromDate || !this.toDate) return 0;
    const lt = this.leaveType();
    if (lt === 'Maternity' || lt === 'Paternity') {
      return Math.round((this.toDate.getTime() - this.fromDate.getTime()) / 86400000) + 1;
    }
    let count = 0;
    const cur = new Date(this.fromDate);
    while (cur <= this.toDate) {
      const d = cur.getDay();
      if (d !== 0 && d !== 6) count++;
      cur.setDate(cur.getDate() + 1);
    }
    return count;
  }

  submit() {
    if (!this.fromDate || !this.toDate) {
      this.error.set('Please select both start and end dates.'); return;
    }
    if (this.toDate < this.fromDate) {
      this.error.set('End date must be on or after start date.'); return;
    }
    const opt  = this.selectedOption();
    const days = this.calcDays();
    if (opt?.maxDays && days > opt.maxDays) {
      const unit = (opt.value === 'Maternity' || opt.value === 'Paternity') ? 'calendar days' : 'working days';
      this.error.set(`${opt.label} leave cannot exceed ${opt.maxDays} ${unit}.`); return;
    }
    this.loading.set(true);
    this.error.set('');
    this.svc.submit({
      leaveType: this.leaveType(),
      fromDate: this.localIso(this.fromDate),
      toDate:   this.localIso(this.toDate)
    }).subscribe({
      next: () => {
        this.toast.success('Leave request submitted successfully.');
        this.ref.close(true);
      },
      error: e => {
        this.error.set(ToastService.extractError(e));
        this.loading.set(false);
      }
    });
  }

  formatDate(d: Date): string {
    return d.toLocaleDateString('en-GB', { day: '2-digit', month: 'short', year: 'numeric' });
  }

  private localIso(d: Date): string {
    const y = d.getFullYear();
    const m = String(d.getMonth() + 1).padStart(2, '0');
    const day = String(d.getDate()).padStart(2, '0');
    return `${y}-${m}-${day}`;
  }
}
