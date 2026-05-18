import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';

export interface TenantUiConfig {
  currencyCode: string;
  currencySymbol: string | null;
  googleMapsApiKey: string;
}

@Injectable({ providedIn: 'root' })
export class TenantUiConfigService {
  private readonly http = inject(HttpClient);

  readonly config = signal<TenantUiConfig | null>(null);

  ensureLoaded(): void {
    if (this.config()) return;
    this.http.get<TenantUiConfig>('/api/tenant/config/ui').subscribe({
      next: (c) => this.config.set(c),
      error: () =>
        this.config.set({ currencyCode: 'ILS', currencySymbol: '₪', googleMapsApiKey: '' }),
    });
  }

  formatMoney(amount: number): string {
    const c = this.config();
    const code = c?.currencyCode ?? 'ILS';
    try {
      return new Intl.NumberFormat(undefined, { style: 'currency', currency: code }).format(amount);
    } catch {
      const sym = c?.currencySymbol ?? code;
      return `${sym} ${amount}`;
    }
  }
}
