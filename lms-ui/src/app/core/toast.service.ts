import { Injectable, inject } from '@angular/core';
import { MatSnackBar } from '@angular/material/snack-bar';

@Injectable({ providedIn: 'root' })
export class ToastService {
  private snack = inject(MatSnackBar);

  success(msg: string) {
    this.snack.open(msg, '✕', { duration: 3500, panelClass: ['toast-success'] });
  }

  error(msg: string) {
    this.snack.open(msg, '✕', { duration: 6000, panelClass: ['toast-error'] });
  }

  /** Show a toast from any caught HTTP error. */
  fromError(e: unknown) {
    this.error(ToastService.extractError(e));
  }

  /** Convert any HTTP / JS error to a one-line human-readable string. */
  static extractError(e: unknown): string {
    if (!e) return 'An unexpected error occurred.';

    const err = e as Record<string, any>;

    // No network connection
    if (err['status'] === 0)
      return 'Cannot reach the server. Check your internet connection.';

    // Session expired
    if (err['status'] === 401)
      return 'Your session has expired. Please sign in again.';

    // Permission denied — try to use the backend reason if available
    if (err['status'] === 403)
      return err['error']?.['detail'] ?? 'You do not have permission to perform this action.';

    // Not found
    if (err['status'] === 404)
      return 'The requested record was not found.';

    // ProblemDetails "detail" field (our GlobalExceptionHandler always sets this)
    const detail: string | undefined = err['error']?.['detail'];
    if (detail) return detail;

    // ASP.NET ModelState validation errors  { errors: { field: ["msg1"] } }
    const modelErrors = err['error']?.['errors'];
    if (modelErrors && typeof modelErrors === 'object') {
      const msgs = (Object.values(modelErrors) as string[][]).flat().filter(Boolean);
      if (msgs.length) return msgs.join(' ');
    }

    // ProblemDetails title fallback
    const title: string | undefined = err['error']?.['title'];
    if (title && title !== 'Internal Server Error') return title;

    // 5xx server fault
    if (typeof err['status'] === 'number' && err['status'] >= 500)
      return 'Something went wrong on the server. Please try again later.';

    // Angular HTTP error.message (avoid the raw "Http failure response…" noise)
    const msg: string | undefined = err['message'];
    if (msg && !msg.startsWith('Http failure')) return msg;

    return 'An unexpected error occurred. Please try again.';
  }
}
