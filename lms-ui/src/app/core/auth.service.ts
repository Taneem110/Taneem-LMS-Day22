import { Injectable, signal, computed } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { tap } from 'rxjs';
import { environment } from '../../environments/environment';

export type Role = 'Employee' | 'Manager' | 'HR';

const SESSION_KEY = 'lms_user';

interface TokenResponse { token: string; }

interface ParsedUser {
  userId:    string;
  role:      Role;
  token:     string;
  name:      string;
  expiresAt: number;
}

function loadFromSession(): ParsedUser | null {
  try {
    const raw = sessionStorage.getItem(SESSION_KEY);
    if (!raw) return null;
    const user = JSON.parse(raw) as ParsedUser;
    if (user.expiresAt && Date.now() / 1000 > user.expiresAt) {
      sessionStorage.removeItem(SESSION_KEY);
      return null;
    }
    return user;
  } catch {
    return null;
  }
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private _user = signal<ParsedUser | null>(loadFromSession());

  readonly user      = this._user.asReadonly();
  readonly isAuth    = computed(() => this._user() !== null);
  readonly role      = computed(() => this._user()?.role      ?? null);
  readonly userId    = computed(() => this._user()?.userId    ?? null);
  readonly token     = computed(() => this._user()?.token     ?? null);
  readonly name      = computed(() => this._user()?.name      ?? null);
  readonly expiresAt = computed(() => this._user()?.expiresAt ?? null);

  readonly secondsLeft = computed(() => {
    const exp = this._user()?.expiresAt;
    return exp ? Math.floor(exp - Date.now() / 1000) : null;
  });

  constructor(private http: HttpClient) {}

  login(email: string, password: string) {
    return this.http
      .post<TokenResponse>(environment.loginUrl, { email, password })
      .pipe(tap(res => {
        const payload = JSON.parse(atob(res.token.split('.')[1]));
        // ClaimTypes.Role serialises to the long XML name in JWTs; we also emit a short "role" claim
        const roleClaim = 'http://schemas.microsoft.com/ws/2008/06/identity/claims/role';
        const user: ParsedUser = {
          userId:    payload.oid,
          role:      (payload['role'] ?? payload[roleClaim]) as Role,
          token:     res.token,
          name:      payload['name'],
          expiresAt: payload.exp,
        };
        this._user.set(user);
        sessionStorage.setItem(SESSION_KEY, JSON.stringify(user));
      }));
  }

  logout() {
    this._user.set(null);
    sessionStorage.removeItem(SESSION_KEY);
  }
}
