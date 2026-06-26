import { Component, Inject, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { LeaveService, LeaveRequest } from '../../core/leave.service';
import { ToastService } from '../../core/toast.service';

interface DialogData { leave: LeaveRequest; level: string; action: 'approve' | 'reject'; }

@Component({
  selector: 'app-action-dialog',
  standalone: true,
  imports: [FormsModule, MatDialogModule, MatFormFieldModule, MatInputModule, MatButtonModule, MatIconModule],
  templateUrl: './action-dialog.component.html',
  styleUrl: './action-dialog.component.scss',
})
export class ActionDialogComponent {
  data    = inject<DialogData>(MAT_DIALOG_DATA);
  private svc = inject(LeaveService);
  private ref = inject(MatDialogRef<ActionDialogComponent>);

  comment = '';
  loading = false;
  error   = '';

  confirm() {
    if (this.data.action === 'reject' && !this.comment.trim()) {
      this.error = 'Reason is required when rejecting.'; return;
    }
    this.loading = true;
    const id  = this.data.leave.id;
    const obs = this.data.level === 'manager'
      ? (this.data.action === 'approve' ? this.svc.approveByManager(id, this.comment) : this.svc.rejectByManager(id, this.comment))
      : (this.data.action === 'approve' ? this.svc.approveByHr(id, this.comment)      : this.svc.rejectByHr(id, this.comment));
    obs.subscribe({
      next:  () => this.ref.close(true),
      error: e  => { this.error = ToastService.extractError(e); this.loading = false; }
    });
  }
}
