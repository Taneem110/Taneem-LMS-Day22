import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { AuthService } from './auth.service';
import { environment } from '../../environments/environment';

export interface LeaveRequest {
  id:              string;
  employeeId:      string;
  leaveType:       string;
  fromDate:        string;
  toDate:          string;
  status:          string;
  totalDays:       number;
  rejectionReason?: string;
}

export interface PagedResult<T> {
  items:    T[];
  total:    number;
  page:     number;
  pageSize: number;
}

export interface LeaveBalance {
  leaveType:     string;
  availableDays: number;
}

export interface SubmitLeaveDto {
  leaveType: string;
  fromDate:  string;
  toDate:    string;
}

@Injectable({ providedIn: 'root' })
export class LeaveService {
  private http = inject(HttpClient);
  private auth = inject(AuthService);

  private get uid()  { return this.auth.userId()!; }
  private base = `${environment.apiBase}/leaves`;

  getMyLeaves()   { return this.http.get<LeaveRequest[]>(`${this.base}/${this.uid}`); }
  getMyBalances() { return this.http.get<LeaveBalance[]>(`${this.base}/${this.uid}/balance`); }

  submit(dto: SubmitLeaveDto) {
    return this.http.post<string>(`${this.base}/`, dto);
  }

  withdraw(id: string) {
    return this.http.patch(`${this.base}/${id}/withdraw`, null);
  }

  cancel(id: string) {
    const d = new Date();
    const today = `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
    return this.http.patch(`${this.base}/${id}/cancel`, { cancelledOn: today });
  }

  approveByManager(id: string, comment: string) {
    return this.http.patch(`${this.base}/${id}/manager-approve`, { comment });
  }
  rejectByManager(id: string, reason: string) {
    return this.http.patch(`${this.base}/${id}/manager-reject`, { reason });
  }

  approveByHr(id: string, comment: string) {
    return this.http.patch(`${this.base}/${id}/hr-approve`, { comment });
  }
  rejectByHr(id: string, reason: string) {
    return this.http.patch(`${this.base}/${id}/hr-reject`, { reason });
  }

  getPendingForManager() {
    return this.http.get<PagedResult<LeaveRequest>>(`${this.base}/pending?status=Submitted`);
  }
  getPendingForHr() {
    return this.http.get<PagedResult<LeaveRequest>>(`${this.base}/pending?status=ManagerApproved`);
  }
  getAllLeaves(status?: string, employeeName?: string, page = 1, pageSize = 20) {
    let params = new HttpParams();
    if (status)       params = params.set('status', status);
    if (employeeName) params = params.set('employeeName', employeeName);
    params = params.set('page', page).set('pageSize', pageSize);
    return this.http.get<PagedResult<LeaveRequest>>(`${this.base}/all`, { params });
  }
}
