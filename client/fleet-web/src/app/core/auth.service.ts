import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { tap } from 'rxjs';

export interface LoginResponse {
  accessToken: string;
  expiresAtUtc: string;
  roles: string[];
  tenantId: string | null;
}

function normalizeLoginPayload(raw: unknown): LoginResponse {
  const o = raw as Record<string, unknown>;
  const accessToken = String(o['accessToken'] ?? o['AccessToken'] ?? '').trim();
  const expiresAtUtc = String(o['expiresAtUtc'] ?? o['ExpiresAtUtc'] ?? '');
  const rawRoles = o['roles'] ?? o['Roles'];
  const roles = Array.isArray(rawRoles) ? rawRoles.map(String) : [];
  const tid = o['tenantId'] ?? o['TenantId'];
  const tenantId = tid == null || tid === '' ? null : String(tid);
  return { accessToken, expiresAtUtc, roles, tenantId };
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);

  readonly token = signal<string | null>(localStorage.getItem('access_token'));
  readonly roles = signal<string[]>(this.readRoles());
  readonly tenantId = signal<string | null>(localStorage.getItem('tenant_id'));

  readonly isPlatformAdmin = computed(() => this.roles().includes('PlatformAdmin'));
  readonly isTenantAdmin = computed(() => this.roles().includes('TenantAdmin'));
  readonly isTenantUser = computed(() =>
    this.roles().includes('TenantAdmin') || this.roles().includes('TenantMember')
  );

  login(email: string, password: string) {
    return this.http.post<LoginResponse>('/api/auth/login', { email, password }).pipe(
      tap((r) => {
        const { accessToken, expiresAtUtc, roles, tenantId } = normalizeLoginPayload(r);
        if (!accessToken) throw new Error('Login response missing access token.');
        localStorage.setItem('access_token', accessToken);
        localStorage.setItem('expires_at', expiresAtUtc);
        localStorage.setItem('roles', JSON.stringify(roles));
        if (tenantId) localStorage.setItem('tenant_id', tenantId);
        else localStorage.removeItem('tenant_id');
        this.token.set(accessToken);
        this.roles.set(roles);
        this.tenantId.set(tenantId);
      })
    );
  }

  logout(): void {
    localStorage.removeItem('access_token');
    localStorage.removeItem('expires_at');
    localStorage.removeItem('roles');
    localStorage.removeItem('tenant_id');
    this.token.set(null);
    this.roles.set([]);
    this.tenantId.set(null);
    void this.router.navigateByUrl('/login');
  }

  private readRoles(): string[] {
    try {
      return JSON.parse(localStorage.getItem('roles') ?? '[]') as string[];
    } catch {
      return [];
    }
  }
}
