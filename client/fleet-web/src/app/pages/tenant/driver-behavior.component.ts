import { Component, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpClient, HttpParams } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatExpansionModule } from '@angular/material/expansion';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { MatTabsModule } from '@angular/material/tabs';
import { firstValueFrom } from 'rxjs';
import {
  Driver,
  DriverBehaviorAlert,
  DriverBehaviorLeaderboardRow,
  DriverBehaviorSummary,
  DriverBehaviorWeeklySlice,
} from '../../models';
import { AuthService } from '../../core/auth.service';
import { I18nService } from '../../core/i18n.service';
import { TranslatePipe } from '../../core/translate.pipe';

@Component({
  selector: 'app-driver-behavior',
  standalone: true,
  imports: [
    FormsModule,
    RouterLink,
    DatePipe,
    DecimalPipe,
    MatCardModule,
    MatTabsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatTableModule,
    MatExpansionModule,
    TranslatePipe,
  ],
  template: `
    <mat-card class="head">
      <mat-card-title>{{ 'behavior.title' | t }}</mat-card-title>
      <mat-card-subtitle>{{ 'behavior.subtitle' | t }}</mat-card-subtitle>
      <a mat-button routerLink="/app/analytics">{{ 'behavior.backAnalytics' | t }}</a>
    </mat-card>

    <div class="range-row">
      <mat-form-field appearance="outline">
        <mat-label>{{ 'behavior.from' | t }}</mat-label>
        <input matInput type="datetime-local" [(ngModel)]="fromLocal" name="from" />
      </mat-form-field>
      <mat-form-field appearance="outline">
        <mat-label>{{ 'behavior.to' | t }}</mat-label>
        <input matInput type="datetime-local" [(ngModel)]="toLocal" name="to" />
      </mat-form-field>
      <mat-form-field appearance="outline" class="driver-field">
        <mat-label>{{ 'behavior.driver' | t }}</mat-label>
        <mat-select [(ngModel)]="selectedDriverId" name="driver">
          <mat-option [value]="''">{{ 'behavior.allDrivers' | t }}</mat-option>
          @for (d of drivers(); track d.id) {
            <mat-option [value]="d.id">{{ d.firstName }} {{ d.lastName }}</mat-option>
          }
        </mat-select>
      </mat-form-field>
      <button mat-raised-button color="primary" type="button" (click)="reloadAll()">
        {{ 'behavior.refresh' | t }}
      </button>
      @if (auth.isTenantAdmin()) {
        <button mat-stroked-button color="primary" type="button" (click)="rebuild()">
          {{ 'behavior.rebuild' | t }}
        </button>
      }
    </div>
    @if (hint()) {
      <p class="hint">{{ hint() }}</p>
    }

    <mat-tab-group>
      <mat-tab [label]="'behavior.tabSummary' | t">
        @if (summary(); as s) {
          <div class="tab-pad">
            <div class="score-hero" [class.weak]="(s.avgScore ?? 0) < 70">
              {{ 'behavior.driverScore' | t }}: {{ s.avgScore ?? '—' }}
              <span class="max">/100</span>
            </div>
            <div class="metrics-grid">
              <div class="metric">
                <span class="label">{{ 'behavior.overspeed' | t }}</span>
                <span class="val">{{ s.overspeedCount }}</span>
              </div>
              <div class="metric">
                <span class="label">{{ 'behavior.harshBrake' | t }}</span>
                <span class="val">{{ s.harshBrakingCount }}</span>
              </div>
              <div class="metric">
                <span class="label">{{ 'behavior.harshAccel' | t }}</span>
                <span class="val">{{ s.harshAccelerationCount }}</span>
              </div>
              <div class="metric">
                <span class="label">{{ 'behavior.sharpCorner' | t }}</span>
                <span class="val">{{ s.sharpCorneringCount }}</span>
              </div>
              <div class="metric">
                <span class="label">{{ 'behavior.excessIdle' | t }}</span>
                <span class="val">{{ s.excessiveIdleMinutes }} {{ 'behavior.min' | t }}</span>
              </div>
              <div class="metric">
                <span class="label">{{ 'behavior.distance' | t }}</span>
                <span class="val">{{ s.distanceKm | number: '1.1-1' }}</span>
              </div>
              <div class="metric">
                <span class="label">{{ 'behavior.drivingTime' | t }}</span>
                <span class="val">{{ s.drivingTimeMinutes }} {{ 'behavior.min' | t }}</span>
              </div>
            </div>
          </div>
        }
      </mat-tab>
      <mat-tab [label]="'behavior.tabLeaderboard' | t">
        <div class="tab-pad">
          <table mat-table [dataSource]="leaderboard()" class="table">
            <ng-container matColumnDef="rank">
              <th mat-header-cell *matHeaderCellDef>#</th>
              <td mat-cell *matCellDef="let r">{{ r.rank }}</td>
            </ng-container>
            <ng-container matColumnDef="name">
              <th mat-header-cell *matHeaderCellDef>{{ 'drivers.title' | t }}</th>
              <td mat-cell *matCellDef="let r">{{ r.driverName }}</td>
            </ng-container>
            <ng-container matColumnDef="score">
              <th mat-header-cell *matHeaderCellDef>{{ 'behavior.avgScore' | t }}</th>
              <td mat-cell *matCellDef="let r">{{ r.avgScore | number: '1.1-1' }}</td>
            </ng-container>
            <ng-container matColumnDef="days">
              <th mat-header-cell *matHeaderCellDef>{{ 'behavior.days' | t }}</th>
              <td mat-cell *matCellDef="let r">{{ r.daysScored }}</td>
            </ng-container>
            <ng-container matColumnDef="dist">
              <th mat-header-cell *matHeaderCellDef>{{ 'behavior.distance' | t }}</th>
              <td mat-cell *matCellDef="let r">{{ r.distanceKm | number: '1.0-0' }}</td>
            </ng-container>
            <tr mat-header-row *matHeaderRowDef="lbCols"></tr>
            <tr mat-row *matRowDef="let row; columns: lbCols"></tr>
          </table>
        </div>
      </mat-tab>
      <mat-tab [label]="'behavior.tabAlerts' | t">
        <div class="tab-pad">
          <table mat-table [dataSource]="alerts()" class="table">
            <ng-container matColumnDef="when">
              <th mat-header-cell *matHeaderCellDef>{{ 'common.when' | t }}</th>
              <td mat-cell *matCellDef="let a">{{ a.occurredAtUtc | date: 'short' }}</td>
            </ng-container>
            <ng-container matColumnDef="type">
              <th mat-header-cell *matHeaderCellDef>{{ 'common.status' | t }}</th>
              <td mat-cell *matCellDef="let a">{{ alertLabel(a.alertType) }}</td>
            </ng-container>
            <ng-container matColumnDef="driver">
              <th mat-header-cell *matHeaderCellDef>{{ 'common.driver' | t }}</th>
              <td mat-cell *matCellDef="let a">{{ a.driverName }}</td>
            </ng-container>
            <ng-container matColumnDef="plate">
              <th mat-header-cell *matHeaderCellDef>{{ 'vehicles.plate' | t }}</th>
              <td mat-cell *matCellDef="let a">{{ a.plateNumber }}</td>
            </ng-container>
            <ng-container matColumnDef="detail">
              <th mat-header-cell *matHeaderCellDef>{{ 'behavior.metric' | t }}</th>
              <td mat-cell *matCellDef="let a">{{ alertDetail(a) }}</td>
            </ng-container>
            <ng-container matColumnDef="ack">
              <th mat-header-cell *matHeaderCellDef></th>
              <td mat-cell *matCellDef="let a">
                @if (auth.isTenantAdmin() && !a.acknowledgedAtUtc) {
                  <button mat-button type="button" (click)="ack(a)">{{ 'behavior.ack' | t }}</button>
                }
                @if (a.acknowledgedAtUtc) {
                  <span class="muted">{{ 'behavior.acked' | t }}</span>
                }
              </td>
            </ng-container>
            <tr mat-header-row *matHeaderRowDef="alertCols"></tr>
            <tr mat-row *matRowDef="let row; columns: alertCols"></tr>
          </table>
        </div>
      </mat-tab>
      <mat-tab [label]="'behavior.tabWeekly' | t">
        <div class="tab-pad">
          <mat-accordion>
            @for (w of weekly(); track w.isoYear + '-' + w.isoWeek) {
              <mat-expansion-panel>
                <mat-expansion-panel-header>
                  <mat-panel-title
                    >{{ 'behavior.week' | t }} {{ w.isoYear }}-W{{ w.isoWeek }} ({{
                      w.weekStartUtc | date: 'mediumDate'
                    }})</mat-panel-title
                  >
                </mat-expansion-panel-header>
                <table mat-table [dataSource]="w.rows" class="table nested">
                  <ng-container matColumnDef="name">
                    <th mat-header-cell *matHeaderCellDef>{{ 'drivers.title' | t }}</th>
                    <td mat-cell *matCellDef="let r">{{ r.driverName }}</td>
                  </ng-container>
                  <ng-container matColumnDef="score">
                    <th mat-header-cell *matHeaderCellDef>{{ 'behavior.avgScore' | t }}</th>
                    <td mat-cell *matCellDef="let r">{{ r.avgScore | number: '1.1-1' }}</td>
                  </ng-container>
                  <ng-container matColumnDef="events">
                    <th mat-header-cell *matHeaderCellDef>{{ 'behavior.events' | t }}</th>
                    <td mat-cell *matCellDef="let r">{{ r.eventTotal }}</td>
                  </ng-container>
                  <ng-container matColumnDef="dist">
                    <th mat-header-cell *matHeaderCellDef>{{ 'behavior.distance' | t }}</th>
                    <td mat-cell *matCellDef="let r">{{ r.distanceKm | number: '1.0-0' }}</td>
                  </ng-container>
                  <tr mat-header-row *matHeaderRowDef="wkCols"></tr>
                  <tr mat-row *matRowDef="let row; columns: wkCols"></tr>
                </table>
              </mat-expansion-panel>
            }
          </mat-accordion>
        </div>
      </mat-tab>
    </mat-tab-group>
  `,
  styles: `
    .head {
      margin-bottom: 1rem;
    }
    .head a {
      margin-top: 0.5rem;
      display: inline-block;
    }
    .range-row {
      display: flex;
      flex-wrap: wrap;
      gap: 0.75rem;
      align-items: center;
      margin-bottom: 0.5rem;
    }
    .driver-field {
      min-width: 200px;
    }
    .hint {
      color: var(--mat-sys-error);
    }
    .tab-pad {
      padding: 1rem 0;
    }
    .score-hero {
      font-size: 2rem;
      font-weight: 700;
      margin-bottom: 1rem;
    }
    .score-hero.weak {
      color: var(--mat-sys-error);
    }
    .max {
      font-size: 1.25rem;
      opacity: 0.75;
    }
    .metrics-grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(160px, 1fr));
      gap: 0.75rem;
    }
    .metric {
      padding: 0.75rem;
      border-radius: 8px;
      background: color-mix(in srgb, var(--mat-sys-primary) 8%, transparent);
    }
    .metric .label {
      display: block;
      font-size: 0.8rem;
      opacity: 0.85;
    }
    .metric .val {
      font-size: 1.15rem;
      font-weight: 600;
    }
    .table {
      width: 100%;
    }
    .nested {
      margin: 0.5rem 0;
    }
    .muted {
      opacity: 0.7;
      font-size: 0.875rem;
    }
  `,
})
export class DriverBehaviorComponent {
  private readonly http = inject(HttpClient);
  private readonly i18n = inject(I18nService);
  readonly auth = inject(AuthService);

  readonly drivers = signal<Driver[]>([]);
  readonly summary = signal<DriverBehaviorSummary | null>(null);
  readonly leaderboard = signal<DriverBehaviorLeaderboardRow[]>([]);
  readonly alerts = signal<DriverBehaviorAlert[]>([]);
  readonly weekly = signal<DriverBehaviorWeeklySlice[]>([]);
  readonly hint = signal<string | null>(null);

  fromLocal = '';
  toLocal = '';
  selectedDriverId = '';

  readonly lbCols = ['rank', 'name', 'score', 'days', 'dist'];
  readonly alertCols = ['when', 'type', 'driver', 'plate', 'detail', 'ack'];
  readonly wkCols = ['name', 'score', 'events', 'dist'];

  constructor() {
    const to = new Date();
    const from = new Date(to.getTime() - 7 * 24 * 3600 * 1000);
    this.toLocal = this.toLocalInput(to);
    this.fromLocal = this.toLocalInput(from);
    this.http.get<Driver[]>('/api/tenant/drivers').subscribe((d) => this.drivers.set(d));
    void this.reloadAll();
  }

  alertLabel(type: number): string {
    this.i18n.lang();
    return this.i18n.t(`behavior.alertType.${type}`);
  }

  alertDetail(a: DriverBehaviorAlert): string {
    if (a.speedKph != null && a.alertType === 0) return `${a.speedKph} km/h`;
    if (a.metricValue != null && (a.alertType === 1 || a.alertType === 2))
      return `${a.metricValue.toFixed(2)} m/s²`;
    if (a.metricValue != null && a.alertType === 3) return `${a.metricValue.toFixed(1)} °/s`;
    if (a.alertType === 4 && a.metricValue != null)
      return `${Math.round(a.metricValue / 60)} ${this.i18n.t('behavior.min')}`;
    return '—';
  }

  async reloadAll(): Promise<void> {
    this.hint.set(null);
    const from = new Date(this.fromLocal);
    const to = new Date(this.toLocal);
    if (Number.isNaN(+from) || Number.isNaN(+to) || to <= from) {
      this.hint.set(this.i18n.t('behavior.badRange'));
      return;
    }
    let params = new HttpParams().set('fromUtc', from.toISOString()).set('toUtc', to.toISOString());
    if (this.selectedDriverId) params = params.set('driverId', this.selectedDriverId);
    try {
      const s = await firstValueFrom(
        this.http.get<DriverBehaviorSummary>('/api/tenant/driver-behavior/summary', { params }),
      );
      this.summary.set(s);
    } catch {
      this.summary.set(null);
      this.hint.set(this.i18n.t('behavior.loadFailed'));
    }
    try {
      const lb = await firstValueFrom(
        this.http.get<DriverBehaviorLeaderboardRow[]>('/api/tenant/driver-behavior/leaderboard', {
          params: new HttpParams().set('fromUtc', from.toISOString()).set('toUtc', to.toISOString()),
        }),
      );
      this.leaderboard.set(lb);
    } catch {
      this.leaderboard.set([]);
    }
    try {
      const al = await firstValueFrom(
        this.http.get<DriverBehaviorAlert[]>('/api/tenant/driver-behavior/alerts', {
          params: new HttpParams().set('fromUtc', from.toISOString()).set('take', '80'),
        }),
      );
      this.alerts.set(al);
    } catch {
      this.alerts.set([]);
    }
    try {
      const wk = await firstValueFrom(
        this.http.get<DriverBehaviorWeeklySlice[]>('/api/tenant/driver-behavior/weekly-report?weeks=4'),
      );
      this.weekly.set(wk);
    } catch {
      this.weekly.set([]);
    }
  }

  async rebuild(): Promise<void> {
    const from = new Date(this.fromLocal);
    const to = new Date(this.toLocal);
    if (Number.isNaN(+from) || Number.isNaN(+to) || to <= from) {
      this.hint.set(this.i18n.t('behavior.badRange'));
      return;
    }
    const params = new HttpParams().set('fromUtc', from.toISOString()).set('toUtc', to.toISOString());
    try {
      await firstValueFrom(this.http.post('/api/tenant/driver-behavior/rebuild', null, { params }));
      this.hint.set(this.i18n.t('behavior.rebuildDone'));
      await this.reloadAll();
    } catch {
      this.hint.set(this.i18n.t('behavior.rebuildFailed'));
    }
  }

  async ack(a: DriverBehaviorAlert): Promise<void> {
    try {
      await firstValueFrom(
        this.http.post(`/api/tenant/driver-behavior/alerts/${a.id}/acknowledge`, null),
      );
      await this.reloadAll();
    } catch {
      this.hint.set(this.i18n.t('behavior.ackFailed'));
    }
  }

  private toLocalInput(d: Date): string {
    return new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
  }
}
