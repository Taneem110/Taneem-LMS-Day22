import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { AuthService } from '../../core/auth.service';
import { ToastService } from '../../core/toast.service';

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [FormsModule, MatFormFieldModule, MatInputModule, MatButtonModule, MatIconModule],
  templateUrl: './login.component.html',
  styleUrl: './login.component.scss',
})
export class LoginComponent {
  private auth   = inject(AuthService);
  private router = inject(Router);

  email    = '';
  password = '';
  showPwd  = false;
  loading  = signal(false);
  error    = signal('');

  fillDemo(email: string) {
    this.email    = email;
    this.password = 'ThinkSchool@123';
    this.error.set('');
  }

  login() {
    if (!this.email || !this.password) {
      this.error.set('Please enter your email and password.'); return;
    }
    this.error.set('');
    this.loading.set(true);
    this.auth.login(this.email, this.password).subscribe({
      next:  () => this.router.navigate(['/dashboard']),
      error: (e) => {
        this.error.set(ToastService.extractError(e));
        this.loading.set(false);
      }
    });
  }

  loginWithMicrosoft() {
    this.error.set('');
    this.loading.set(true);
    this.auth.loginWithMicrosoft().subscribe({
      next:  () => this.router.navigate(['/dashboard']),
      error: (e) => {
        this.loading.set(false);
        const code: string = e?.errorCode ?? e?.message ?? '';
        if (code.includes('user_cancelled') || code.includes('popup_window_error')) return;
        this.error.set(code || 'Microsoft sign-in failed.');
      }
    });
  }
}
