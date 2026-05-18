import { Component, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { DecimalPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { FleetAnalyticsOverview } from '../../models';
import { I18nService } from '../../core/i18n.service';
import { TenantUiConfigService } from '../../core/tenant-ui-config.service';
import { TranslatePipe } from '../../core/translate.pipe';

@Component({
  selector: 'app-analytics-overview',
  standalone: true,
  imports: [MatCardModule, TranslatePipe, DecimalPipe, RouterLink, MatButtonModule],
  template: `
    <mat-card>
      <mat-card-title>{{ 'analytics.title' | t }}</mat-card-title>
      <mat-card-subtitle>{{ 'analytics.subtitle' | t }}</mat-card-subtitle>
      <mat-card-actions>
        <a mat-raised-button color="primary" routerLink="/app/driver-behavior">{{
          'nav.driverBehavior' | t
        }}</a>
      </mat-card-actions>
    </mat-card>
    <div class="grid">
      @if (overview(); as a) {
        <mat-card class="tile">
          <mat-card-title>{{ 'analytics.liveActive' | t }}</mat-card-title>
          <mat-card-content class="metric">{{ a.vehiclesActiveLive }}</mat-card-content>
        </mat-card>
        <mat-card class="tile">
          <mat-card-title>{{ 'analytics.liveIdle' | t }}</mat-card-title>
          <mat-card-content class="metric">{{ a.vehiclesIdleLive }}</mat-card-content>
        </mat-card>
        <mat-card class="tile">
          <mat-card-title>{{ 'analytics.liveOffline' | t }}</mat-card-title>
          <mat-card-content class="metric">{{ a.vehiclesOfflineLive }}</mat-card-content>
        </mat-card>
        <mat-card class="tile">
          <mat-card-title>{{ 'analytics.avgSafety' | t }}</mat-card-title>
          <mat-card-content class="metric">{{ fmt(a.averageDriverSafetyScore) }}</mat-card-content>
        </mat-card>
        <mat-card class="tile">
          <mat-card-title>{{ 'analytics.avgRating' | t }}</mat-card-title>
          <mat-card-content class="metric">{{ fmt(a.averageDriverStarRating) }}</mat-card-content>
        </mat-card>
        <mat-card class="tile">
          <mat-card-title>{{ 'analytics.violations' | t }}</mat-card-title>
          <mat-card-content class="metric">{{ a.totalDriverViolations }}</mat-card-content>
        </mat-card>
        <mat-card class="tile">
          <mat-card-title>{{ 'analytics.maintDue' | t }}</mat-card-title>
          <mat-card-content class="metric">{{ a.vehiclesOdometerPastMaintenanceThreshold }}</mat-card-content>
        </mat-card>
        <mat-card class="tile wide">
          <mat-card-title>{{ 'analytics.fuel30d' | t }}</mat-card-title>
          <mat-card-content class="metric-block">
            <div>{{ 'fuel.cost' | t }}: {{ fuelMoney(a.fuelCostLast30Days) }}</div>
            <div>{{ 'fuel.liters' | t }}: {{ a.fuelLitersLast30Days | number : '1.0-2' : i18n.localeId() }}</div>
          </mat-card-content>
        </mat-card>
      }
    </div>
  `,
  styles: `
    .grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(200px, 1fr));
      gap: 1rem;
      margin-top: 1rem;
    }
    .tile.wide {
      grid-column: span 2;
    }
    @media (max-width: 600px) {
      .tile.wide {
        grid-column: span 1;
      }
    }
    .metric {
      font-size: 1.75rem;
      font-weight: 600;
    }
    .metric-block {
      font-size: 1.1rem;
      line-height: 1.6;
    }
  `,
})
export class AnalyticsOverviewComponent {
  private readonly http = inject(HttpClient);
  readonly i18n = inject(I18nService);
  private readonly ui = inject(TenantUiConfigService);

  readonly overview = signal<FleetAnalyticsOverview | null>(null);

  constructor() {
    this.ui.ensureLoaded();
    this.http.get<FleetAnalyticsOverview>('/api/tenant/analytics/overview').subscribe((o) => this.overview.set(o));
  }

  fuelMoney(amount: number): string {
    this.ui.config();
    return this.ui.formatMoney(amount);
  }

  fmt(n: number | null): string {
    if (n == null) return '—';
    return new Intl.NumberFormat(this.i18n.localeId(), { maximumFractionDigits: 1 }).format(n);
  }
}
