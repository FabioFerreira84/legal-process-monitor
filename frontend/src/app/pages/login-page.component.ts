import { Component, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../services/auth.service';

@Component({
  selector: 'app-login-page',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  template: `
    <div class="auth-shell">
      <div class="auth-card">
        <div class="auth-brand">
          <div class="brand-mark">LF</div>
          <div>
            <h1>LexFerreira</h1>
            <p>Acesso seguro ao workspace jurídico</p>
          </div>
        </div>

        <div class="auth-tabs">
          <button type="button" [class.active]="modo() === 'login'" (click)="modo.set('login'); erro.set(null)">Entrar</button>
          <button type="button" [class.active]="modo() === 'register'" (click)="modo.set('register'); erro.set(null)">Criar conta</button>
        </div>

        @if (erro()) {
          <div class="auth-error">{{ erro() }}</div>
        }

        <form class="auth-form" (ngSubmit)="enviar()">
          @if (modo() === 'register') {
            <label>
              <span>Nome completo</span>
              <input type="text" [(ngModel)]="nome" name="nome" placeholder="Dr(a). Nome Sobrenome" required />
            </label>
            <label>
              <span>Identificador do escritório (TenantId)</span>
              <input type="text" [(ngModel)]="tenantId" name="tenantId" placeholder="escritorio-ferreira" required />
            </label>
            <label>
              <span>Perfil</span>
              <select [(ngModel)]="role" name="role">
                <option value="Advogado">Advogado</option>
                <option value="Admin">Administrador</option>
                <option value="Estagiario">Estagiário</option>
              </select>
            </label>
          }

          <label>
            <span>E-mail</span>
            <input type="email" [(ngModel)]="email" name="email" placeholder="voce@escritorio.com.br" required />
          </label>

          <label>
            <span>Senha</span>
            <input type="password" [(ngModel)]="senha" name="senha" placeholder="Mínimo 8 caracteres" minlength="8" required />
          </label>

          <button type="submit" class="btn-submit" [disabled]="carregando()">
            {{ carregando() ? 'Autenticando...' : (modo() === 'login' ? 'Entrar com JWT' : 'Criar workspace / conta') }}
          </button>
        </form>

        <div class="auth-footer">
          <a routerLink="/">← Voltar para o modo demo</a>
        </div>
      </div>
    </div>
  `,
  styles: [`
    .auth-shell { min-height: 100vh; display: grid; place-items: center; padding: 1.5rem; background: var(--lex-bg-canvas, #090b10); }
    .auth-card { width: 100%; max-width: 420px; padding: 2rem; border-radius: 14px; background: var(--lex-bg-surface, #111520); border: 1px solid var(--lex-border, #1f2637); box-shadow: 0 20px 50px rgba(0, 0, 0, 0.55); display: flex; flex-direction: column; gap: 1.25rem; }
    .auth-brand { display: flex; align-items: center; gap: 0.85rem; }
    .brand-mark { width: 42px; height: 42px; border-radius: 10px; display: grid; place-items: center; font-weight: 800; background: linear-gradient(135deg, #2563eb, #1d4ed8); color: #fff; border: 1px solid rgba(201, 162, 75, 0.65); }
    .auth-brand h1 { margin: 0; font-size: 1.25rem; color: var(--lex-text-primary, #f1f5f9); }
    .auth-brand p { margin: 0.15rem 0 0; font-size: 0.8rem; color: var(--lex-text-secondary, #94a3b8); }
    .auth-tabs { display: grid; grid-template-columns: 1fr 1fr; gap: 0.35rem; padding: 0.25rem; border-radius: 10px; background: #090b10; border: 1px solid var(--lex-border, #1f2637); }
    .auth-tabs button { padding: 0.5rem; border: none; border-radius: 7px; background: transparent; color: #94a3b8; font-weight: 600; font-size: 0.82rem; cursor: pointer; }
    .auth-tabs button.active { background: var(--lex-primary, #2563eb); color: #fff; }
    .auth-form { display: flex; flex-direction: column; gap: 0.85rem; }
    .auth-form label { display: flex; flex-direction: column; gap: 0.3rem; font-size: 0.78rem; color: #cbd5e1; }
    .auth-form input, .auth-form select { padding: 0.65rem 0.75rem; border-radius: 8px; border: 1px solid var(--lex-border-strong, #2e3852); background: #090b10; color: #f1f5f9; font-size: 0.86rem; }
    .btn-submit { margin-top: 0.35rem; padding: 0.75rem; border: none; border-radius: 9px; background: var(--lex-primary, #2563eb); color: #fff; font-weight: 700; cursor: pointer; }
    .btn-submit:disabled { opacity: 0.65; cursor: not-allowed; }
    .auth-error { padding: 0.65rem 0.8rem; border-radius: 8px; background: rgba(239, 68, 68, 0.14); border: 1px solid rgba(239, 68, 68, 0.35); color: #fca5a5; font-size: 0.8rem; }
    .auth-footer { text-align: center; font-size: 0.8rem; }
    .auth-footer a { color: #94a3b8; text-decoration: none; }
    .auth-footer a:hover { color: #f1f5f9; }
  `]
})
export class LoginPageComponent {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  readonly modo = signal<'login' | 'register'>('login');
  readonly carregando = signal(false);
  readonly erro = signal<string | null>(null);

  email = '';
  senha = '';
  nome = '';
  tenantId = 'escritorio-ferreira';
  role: 'Admin' | 'Advogado' | 'Estagiario' = 'Advogado';

  enviar(): void {
    this.carregando.set(true);
    this.erro.set(null);

    const obs =
      this.modo() === 'login'
        ? this.auth.login(this.email.trim(), this.senha)
        : this.auth.register({
            email: this.email.trim(),
            nome: this.nome.trim(),
            senha: this.senha,
            tenantId: this.tenantId.trim(),
            role: this.role
          });

    obs.subscribe({
      next: () => {
        this.carregando.set(false);
        void this.router.navigateByUrl('/');
      },
      error: err => {
        this.carregando.set(false);
        this.erro.set(err?.error?.title || err?.error?.detail || 'Não foi possível autenticar.');
      }
    });
  }
}
