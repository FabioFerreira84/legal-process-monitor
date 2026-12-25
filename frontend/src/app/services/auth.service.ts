import { Injectable, inject, signal, computed } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, tap } from 'rxjs';

export interface UsuarioPublico {
  id: string;
  tenantId: string;
  email: string;
  nome: string;
  role: 'Admin' | 'Advogado' | 'Estagiario';
  criadoEmUtc: string;
}

export interface AuthResponse {
  token: string;
  expiresAtUtc: string;
  usuario: UsuarioPublico;
}

const TOKEN_STORAGE_KEY = 'lexferreira_jwt';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl =
    typeof window !== 'undefined' && window.location.hostname === 'localhost'
      ? 'http://localhost:5000/api/auth'
      : 'https://legal-process-monitor-api.onrender.com/api/auth';

  readonly token = signal<string | null>(
    typeof sessionStorage !== 'undefined' ? sessionStorage.getItem(TOKEN_STORAGE_KEY) : null
  );
  readonly usuario = signal<UsuarioPublico | null>(null);
  readonly autenticado = computed(() => Boolean(this.token()));

  login(email: string, senha: string): Observable<AuthResponse> {
    return this.http.post<AuthResponse>(`${this.baseUrl}/login`, { email, senha }).pipe(
      tap(res => this.salvarSessao(res))
    );
  }

  register(payload: {
    email: string;
    nome: string;
    senha: string;
    tenantId: string;
    role?: 'Admin' | 'Advogado' | 'Estagiario';
  }): Observable<AuthResponse> {
    return this.http.post<AuthResponse>(`${this.baseUrl}/register`, payload).pipe(
      tap(res => this.salvarSessao(res))
    );
  }

  logout(): void {
    this.token.set(null);
    this.usuario.set(null);
    if (typeof sessionStorage !== 'undefined') {
      sessionStorage.removeItem(TOKEN_STORAGE_KEY);
    }
  }

  private salvarSessao(res: AuthResponse): void {
    this.token.set(res.token);
    this.usuario.set(res.usuario);
    if (typeof sessionStorage !== 'undefined') {
      sessionStorage.setItem(TOKEN_STORAGE_KEY, res.token);
    }
  }
}
