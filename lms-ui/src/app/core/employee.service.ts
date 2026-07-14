import { Injectable, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { environment } from '../../environments/environment';

export interface Employee { id: string; name: string; role: string; gender?: string; }

@Injectable({ providedIn: 'root' })
export class EmployeeService {
  private http = inject(HttpClient);
  private _dir = signal<Record<string, Employee>>({});

  /** Call once after the user authenticates. */
  load() {
    this.http.get<Employee[]>(`${environment.apiBase}/employees`).subscribe({
      next: list => {
        const map: Record<string, Employee> = {};
        list.forEach(e => { map[e.id] = e; });
        this._dir.set(map);
      },
      error: () => {}
    });
  }

  getName(id: string): string {
    return this._dir()[id]?.name ?? `Employee ${id.slice(0, 8)}…`;
  }

  getInitial(id: string): string {
    return this.getName(id)[0]?.toUpperCase() ?? '?';
  }

  getAll(): Employee[] {
    return Object.values(this._dir());
  }
}
