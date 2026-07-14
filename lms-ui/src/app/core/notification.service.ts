import { Injectable, signal, computed, inject, effect } from '@angular/core';
import { AuthService } from './auth.service';

export interface AppNotification {
  id: string;
  message: string;
  icon: string;
  read: boolean;
  createdAt: number;
}

@Injectable({ providedIn: 'root' })
export class NotificationService {
  private auth = inject(AuthService);
  private _items = signal<AppNotification[]>([]);
  private _pendingCount = signal(0);

  readonly all          = this._items.asReadonly();
  readonly unreadCount  = computed(() => this._items().filter(n => !n.read).length);
  readonly pendingCount = this._pendingCount.asReadonly();

  setPendingCount(n: number) { this._pendingCount.set(n); }

  // Keys are scoped per user so different users on the same browser don't share state
  private get notifsKey()   { return `lms_notifs_${this.auth.userId() ?? 'anon'}`; }
  private get statusesKey() { return `lms_statuses_${this.auth.userId() ?? 'anon'}`; }

  constructor() {
    // Reload notifications whenever the logged-in user changes
    effect(() => {
      const uid = this.auth.userId();
      if (uid) this.load();
      else     this._items.set([]);
    });
  }

  // Called by ApprovalsComponent after loading manager/HR queue.
  // New items that haven't been seen before generate an in-app notification.
  checkPendingQueue(
    items: Array<{ id: string; employeeId: string; leaveType: string; fromDate: string; toDate: string }>,
    queueType: 'manager-queue' | 'hr-queue',
    getName: (id: string) => string
  ) {
    const seenKey = `lms_seen_${queueType}_${this.auth.userId() ?? 'anon'}`;
    const seen = new Set<string>(JSON.parse(localStorage.getItem(seenKey) ?? '[]'));
    const fresh: AppNotification[] = [];

    for (const item of items) {
      if (!seen.has(item.id)) {
        const name  = getName(item.employeeId);
        const range = `${this.fmt(item.fromDate)} – ${this.fmt(item.toDate)}`;
        const text  = queueType === 'manager-queue'
          ? `${name} submitted a ${item.leaveType} leave request (${range}).`
          : `${name}'s ${item.leaveType} leave (${range}) is awaiting your HR approval.`;
        const icon  = queueType === 'manager-queue' ? 'assignment_ind' : 'pending_actions';
        fresh.push({ id: `${item.id}-${queueType}`, message: text, icon, read: false, createdAt: Date.now() });
        seen.add(item.id);
      }
    }

    localStorage.setItem(seenKey, JSON.stringify([...seen]));
    if (fresh.length) {
      this._items.update(existing => [...fresh, ...existing].slice(0, 30));
      this.save();
    }
  }

  checkLeaveUpdates(leaves: Array<{ id: string; status: string; leaveType: string; fromDate: string; toDate: string }>) {
    const prev: Record<string, string> = JSON.parse(localStorage.getItem(this.statusesKey) ?? '{}');
    const fresh: AppNotification[] = [];

    for (const leave of leaves) {
      const oldStatus = prev[leave.id];
      if (oldStatus && oldStatus !== leave.status) {
        const msg = this.buildMessage(leave);
        if (msg) {
          fresh.push({
            id: `${leave.id}-${leave.status}`,
            message: msg.text,
            icon: msg.icon,
            read: false,
            createdAt: Date.now(),
          });
        }
      }
    }

    // Persist current statuses under this user's key
    const current: Record<string, string> = {};
    leaves.forEach(l => (current[l.id] = l.status));
    localStorage.setItem(this.statusesKey, JSON.stringify(current));

    if (fresh.length) {
      this._items.update(existing => [...fresh, ...existing].slice(0, 30));
      this.save();
    }
  }

  markAllRead() {
    this._items.update(items => items.map(n => ({ ...n, read: true })));
    this.save();
  }

  clearAll() {
    this._items.set([]);
    localStorage.removeItem(this.notifsKey);
    localStorage.removeItem(this.statusesKey);
  }

  private load() {
    try {
      const raw = localStorage.getItem(this.notifsKey);
      this._items.set(raw ? JSON.parse(raw) : []);
    } catch { this._items.set([]); }
  }

  private save() {
    localStorage.setItem(this.notifsKey, JSON.stringify(this._items()));
  }

  private buildMessage(l: { status: string; leaveType: string; fromDate: string; toDate: string }): { text: string; icon: string } | null {
    const range = `${this.fmt(l.fromDate)} – ${this.fmt(l.toDate)}`;
    const map: Record<string, { text: string; icon: string }> = {
      ManagerApproved: { text: `Your ${l.leaveType} leave (${range}) was approved by your manager.`, icon: 'thumb_up'     },
      HrApproved:      { text: `Your ${l.leaveType} leave (${range}) was fully approved by HR.`,     icon: 'check_circle' },
      ManagerRejected: { text: `Your ${l.leaveType} leave (${range}) was rejected by your manager.`, icon: 'thumb_down'   },
      HrRejected:      { text: `Your ${l.leaveType} leave (${range}) was rejected by HR.`,           icon: 'cancel'       },
      Cancelled:       { text: `Your ${l.leaveType} leave (${range}) has been cancelled.`,           icon: 'event_busy'   },
      Withdrawn:       { text: `Your ${l.leaveType} leave (${range}) was withdrawn.`,                icon: 'undo'         },
    };
    return map[l.status] ?? null;
  }

  private fmt(d: string): string {
    if (!d) return '';
    const dt = new Date(d);
    return dt.toLocaleDateString('en-GB', { day: 'numeric', month: 'short' });
  }
}
