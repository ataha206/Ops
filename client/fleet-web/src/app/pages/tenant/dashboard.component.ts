import { Component, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { MatCardModule } from '@angular/material/card';
import { DashboardSummary } from '../../models';
import { FleetMapComponent } from './fleet-map.component';
import { I18nService } from '../../core/i18n.service';
import { TenantUiConfigService } from '../../core/tenant-ui-config.service';
import { TranslatePipe } from '../../core/translate.pipe';

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [MatCardModule, TranslatePipe, FleetMapComponent],
  template: `
    <h1 class="title">{{ 'dashboard.title' | t }}</h1>
    <div class="grid">
      @for (c of cards(); track c.label) {
        <mat-card class="tile">
          <h2>{{ c.value }}</h2>
          <p>{{ c.label }}</p>
        </mat-card>
      }
    </div>
    <section class="live-map-section">
      <h2 class="section-title">{{ 'fleetMap.dashboardSectionTitle' | t }}</h2>
      <app-fleet-map variant="dashboard" />
    </section>
    <p class="hint">{{ 'dashboard.hint' | t }}</p>
  `,
  styles: `
    .title {
      margin-top: 0;
    }
    .grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(160px, 1fr));
      gap: 1rem;
    }
    .tile h2 {
      margin: 0;
      font-size: 1.75rem;
    }
    .tile p {
      margin: 0.25rem 0 0;
      opacity: 0.85;
    }
    .live-map-section {
      margin-top: 1.5rem;
    }
    .section-title {
      margin: 0 0 0.75rem;
      font-size: 1.1rem;
      font-weight: 600;
    }
    .hint {
      margin-top: 1rem;
      opacity: 0.7;
      font-size: 0.875rem;
    }
  `,
})
export class DashboardComponent {
  private readonly http = inject(HttpClient);
  private readonly i18n = inject(I18nService);
  private readonly ui = inject(TenantUiConfigService);
  private readonly summary = signal<DashboardSummary | null>(null);

  readonly cards = computed(() => {
    this.i18n.lang();
    this.ui.config();
    const s = this.summary();
    if (!s) return [];
    return [
      { label: this.i18n.t('dashboard.card.vehicles'), value: String(s.vehicles) },
      { label: this.i18n.t('dashboard.card.drivers'), value: String(s.drivers) },
      { label: this.i18n.t('dashboard.card.openJobs'), value: String(s.openJobs) },
      { label: this.i18n.t('dashboard.card.maintenance'), value: String(s.scheduledMaintenance) },
      { label: this.i18n.t('dashboard.card.incidents'), value: String(s.incidentsLast30Days) },
      { label: this.i18n.t('dashboard.card.fuelCost'), value: this.ui.formatMoney(s.fuelCostLast30Days) },
    ];
  });

  constructor() {
    this.ui.ensureLoaded();
    this.http.get<DashboardSummary>('/api/tenant/dashboard/summary').subscribe((d) => this.summary.set(d));
  }
}
