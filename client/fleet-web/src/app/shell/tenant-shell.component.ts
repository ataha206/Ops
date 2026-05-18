import { Dir } from '@angular/cdk/bidi';
import { Component, computed, inject } from '@angular/core';
import { RouterLink, RouterOutlet } from '@angular/router';
import { MatSidenavModule } from '@angular/material/sidenav';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatListModule } from '@angular/material/list';
import { MatDividerModule } from '@angular/material/divider';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { AuthService } from '../core/auth.service';
import { LangSwitchComponent } from '../core/lang-switch.component';
import { TranslatePipe } from '../core/translate.pipe';
import { I18nService } from '../core/i18n.service';
import { TenantUiConfigService } from '../core/tenant-ui-config.service';

@Component({
  selector: 'app-tenant-shell',
  standalone: true,
  imports: [
    Dir,
    RouterOutlet,
    RouterLink,
    MatSidenavModule,
    MatToolbarModule,
    MatListModule,
    MatDividerModule,
    MatIconModule,
    MatButtonModule,
    TranslatePipe,
    LangSwitchComponent,
  ],
  template: `
    <div class="shell-root" [dir]="shellDir()">
      <mat-sidenav-container class="shell">
        <mat-sidenav mode="side" opened position="start" class="nav">
          <div class="brand">{{ 'app.brandShort' | t }}</div>
          <mat-nav-list>
            <a mat-list-item routerLink="/app/dashboard" routerLinkActive="active">
              <mat-icon matListItemIcon>dashboard</mat-icon>
              {{ 'nav.dashboard' | t }}
            </a>

            <h3 class="nav-section">{{ 'nav.section.maps' | t }}</h3>
            <a mat-list-item routerLink="/app/fleet-map" routerLinkActive="active">
              <mat-icon matListItemIcon>map</mat-icon>
              {{ 'nav.fleetMap' | t }}
            </a>
            <a mat-list-item routerLink="/app/vehicle-track" routerLinkActive="active">
              <mat-icon matListItemIcon>route</mat-icon>
              {{ 'nav.vehicleTrack' | t }}
            </a>
            <a mat-list-item routerLink="/app/geofencing" routerLinkActive="active">
              <mat-icon matListItemIcon>location_searching</mat-icon>
              {{ 'nav.geofencing' | t }}
            </a>
            <a mat-list-item routerLink="/app/stop-periods" routerLinkActive="active">
              <mat-icon matListItemIcon>local_parking</mat-icon>
              {{ 'nav.stopPeriods' | t }}
            </a>
            <a mat-list-item routerLink="/app/trips" routerLinkActive="active">
              <mat-icon matListItemIcon>timeline</mat-icon>
              {{ 'nav.trips' | t }}
            </a>
            @if (auth.isTenantAdmin()) {
              <a mat-list-item routerLink="/app/geofences" routerLinkActive="active">
                <mat-icon matListItemIcon>format_shapes</mat-icon>
                {{ 'nav.geofences' | t }}
              </a>
            }

            <mat-divider class="nav-divider" />

            <h3 class="nav-section">{{ 'nav.section.field' | t }}</h3>
            <a mat-list-item routerLink="/app/persons" routerLinkActive="active">
              <mat-icon matListItemIcon>person</mat-icon>
              {{ 'nav.persons' | t }}
            </a>
            <a mat-list-item routerLink="/app/jobs" routerLinkActive="active">
              <mat-icon matListItemIcon>assignment</mat-icon>
              {{ 'nav.jobs' | t }}
            </a>
            <a mat-list-item routerLink="/app/ptt" routerLinkActive="active">
              <mat-icon matListItemIcon>mic</mat-icon>
              {{ 'nav.ptt' | t }}
            </a>
            <a mat-list-item routerLink="/app/incidents" routerLinkActive="active">
              <mat-icon matListItemIcon>report_problem</mat-icon>
              {{ 'nav.incidents' | t }}
            </a>

            <mat-divider class="nav-divider" />

            <h3 class="nav-section">{{ 'nav.section.fleet' | t }}</h3>
            <a mat-list-item routerLink="/app/vehicles" routerLinkActive="active">
              <mat-icon matListItemIcon>directions_car</mat-icon>
              {{ 'nav.vehicles' | t }}
            </a>
            <a mat-list-item routerLink="/app/vehicle-health" routerLinkActive="active">
              <mat-icon matListItemIcon>health_and_safety</mat-icon>
              {{ 'nav.vehicleHealth' | t }}
            </a>
            <a mat-list-item routerLink="/app/drivers" routerLinkActive="active">
              <mat-icon matListItemIcon>badge</mat-icon>
              {{ 'nav.drivers' | t }}
            </a>
            <a mat-list-item routerLink="/app/maintenance" routerLinkActive="active">
              <mat-icon matListItemIcon>build</mat-icon>
              {{ 'nav.maintenance' | t }}
            </a>
            <a mat-list-item routerLink="/app/fuel" routerLinkActive="active">
              <mat-icon matListItemIcon>local_gas_station</mat-icon>
              {{ 'nav.fuel' | t }}
            </a>
            <a mat-list-item routerLink="/app/analytics" routerLinkActive="active">
              <mat-icon matListItemIcon>insights</mat-icon>
              {{ 'nav.analytics' | t }}
            </a>
            <a mat-list-item routerLink="/app/driver-behavior" routerLinkActive="active">
              <mat-icon matListItemIcon>psychology</mat-icon>
              {{ 'nav.driverBehavior' | t }}
            </a>
            <a mat-list-item routerLink="/app/fleet-alerts" routerLinkActive="active">
              <mat-icon matListItemIcon>notifications_active</mat-icon>
              {{ 'nav.fleetAlerts' | t }}
            </a>
            <a mat-list-item routerLink="/app/documents-expiring" routerLinkActive="active">
              <mat-icon matListItemIcon>schedule</mat-icon>
              {{ 'nav.documentsExpiring' | t }}
            </a>

            <mat-divider class="nav-divider" />

            <h3 class="nav-section">{{ 'nav.section.settings' | t }}</h3>
            <a mat-list-item routerLink="/app/organization" routerLinkActive="active">
              <mat-icon matListItemIcon>business</mat-icon>
              {{ 'nav.organization' | t }}
            </a>
            @if (auth.isTenantAdmin()) {
              <a mat-list-item routerLink="/app/users" routerLinkActive="active">
                <mat-icon matListItemIcon>group</mat-icon>
                {{ 'nav.users' | t }}
              </a>
            }
          </mat-nav-list>
        </mat-sidenav>
        <mat-sidenav-content>
          <mat-toolbar color="primary">
            <span>{{ 'app.operationsToolbar' | t }}</span>
            <span class="spacer"></span>
            <app-lang-switch />
            <button
              mat-icon-button
              type="button"
              (click)="auth.logout()"
              [attr.aria-label]="'common.logoutAria' | t"
            >
              <mat-icon>logout</mat-icon>
            </button>
          </mat-toolbar>
          <div class="content">
            <router-outlet />
          </div>
        </mat-sidenav-content>
      </mat-sidenav-container>
    </div>
  `,
  styles: `
    .shell-root {
      height: 100vh;
      width: 100%;
      box-sizing: border-box;
    }
    .shell {
      height: 100%;
    }
    .nav {
      width: 260px;
      box-sizing: border-box;
    }
    .brand {
      padding: 1rem 1rem 0.5rem;
      font-weight: 600;
      letter-spacing: 0.02em;
    }
    .nav-section {
      margin: 0;
      padding: 0.85rem 1rem 0.35rem;
      font-size: 0.7rem;
      font-weight: 700;
      line-height: 1.2;
      letter-spacing: 0.08em;
      text-transform: uppercase;
      color: color-mix(in srgb, var(--mat-sys-on-surface) 58%, transparent);
    }
    .nav-divider {
      margin: 0.35rem 0;
    }
    .active {
      background: color-mix(in srgb, var(--mat-sys-primary) 12%, transparent);
    }
    .spacer {
      flex: 1;
    }
    .content {
      padding: 1rem;
      max-width: 1200px;
      margin: 0 auto;
    }
  `,
})
export class TenantShellComponent {
  readonly auth = inject(AuthService);
  private readonly i18n = inject(I18nService);
  private readonly uiConfig = inject(TenantUiConfigService);

  constructor() {
    this.uiConfig.ensureLoaded();
  }

  /** Drives CDK Directionality so MatDrawer recalculates content margins in RTL. */
  readonly shellDir = computed(() => (this.i18n.lang() === 'ar' ? 'rtl' : 'ltr'));
}
