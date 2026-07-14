import { Injectable, signal, computed } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { from, tap, switchMap, map, catchError, of } from 'rxjs';
import { PublicClientApplication } from '@azure/msal-browser';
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
  gender:    string;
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
  readonly gender    = computed(() => this._user()?.gender    ?? 'Other');

  readonly secondsLeft = computed(() => {
    const exp = this._user()?.expiresAt;
    return exp ? Math.floor(exp - Date.now() / 1000) : null;
  });

  private msalApp: PublicClientApplication | null = null;

  constructor(private http: HttpClient) {}

  private getMsalApp() {
    if (this.msalApp) return from(Promise.resolve(this.msalApp));
    const app = new PublicClientApplication({
      auth: {
        clientId:    environment.msalClientId,
        authority:   `https://login.microsoftonline.com/${environment.msalTenantId}`,
        redirectUri: window.location.origin,
      },
      cache: { cacheLocation: 'sessionStorage' },
    });
    return from(app.initialize()).pipe(
      tap(() => { this.msalApp = app; }),
      map(() => app),
    );
  }

  loginWithMicrosoft() {
    return this.getMsalApp().pipe(
      switchMap(app => from(app.loginPopup({
        scopes: [environment.msalScope],
        redirectUri: `${window.location.origin}/redirect.html`,
      }))),
      switchMap(result => {
        const rawToken = result.accessToken || result.idToken;
        const b64 = rawToken.split('.')[1].replace(/-/g, '+').replace(/_/g, '/');
        const payload = JSON.parse(atob(b64));
        const userId = payload.oid ?? result.account?.homeAccountId?.split('.')[0];
        const user: ParsedUser = {
          userId,
          role:      (payload['roles']?.[0] ?? 'Manager') as Role,
          token:     rawToken,
          name:      payload['name'] ?? result.account?.name ?? '',
          expiresAt: payload.exp,
          gender:    'Other',
        };
        this._user.set(user);
        sessionStorage.setItem(SESSION_KEY, JSON.stringify(user));

        // Look up gender from the employee directory (token is now set for the interceptor)
        return this.http.get<{ id: string; gender?: string }[]>(`${environment.apiBase}/employees`).pipe(
          tap(employees => {
            const emp = employees.find(e => e.id === userId);
            if (emp?.gender) {
              const updated = { ...user, gender: emp.gender };
              this._user.set(updated);
              sessionStorage.setItem(SESSION_KEY, JSON.stringify(updated));
            }
          }),
          map(() => void 0),
          catchError(() => of(void 0)),
        );
      }),
    );
  }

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
          gender:    payload['gender'] ?? 'Other',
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
