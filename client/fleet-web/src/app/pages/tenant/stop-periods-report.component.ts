import {
  afterNextRender,
  Component,
  ElementRef,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpClient, HttpParams } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { MatIconModule } from '@angular/material/icon';
import { firstValueFrom } from 'rxjs';
import { StopPeriodRow, Person, Vehicle } from '../../models';
import { applyGoogleMapResize, ensureGoogleMapsReady } from '../../core/google-maps-bootstrap';
import { TenantUiConfig, TenantUiConfigService } from '../../core/tenant-ui-config.service';
import { I18nService } from '../../core/i18n.service';
import { TranslatePipe } from '../../core/translate.pipe';

const MARKER_COLORS = ['#1a73e8', '#d93025', '#188038', '#f9ab00', '#9334e6'];

@Component({
  selector: 'app-stop-periods-report',
  standalone: true,
  imports: [
    FormsModule,
    DatePipe,
    DecimalPipe,
    MatCardModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatTableModule,
    MatIconModule,
    TranslatePipe,
  ],
  template: `
    <mat-card>
      <mat-card-title>{{ 'stopReport.title' | t }}</mat-card-title>
      <mat-card-subtitle>{{ 'stopReport.subtitle' | t }}</mat-card-subtitle>
      <mat-card-content class="content">
        @if (hint()) {
          <p class="hint">{{ hint() }}</p>
        }
        <div class="controls">
          <mat-form-field appearance="outline">
            <mat-label>{{ 'stopReport.from' | t }}</mat-label>
            <input matInput type="datetime-local" [(ngModel)]="fromLocal" name="from" />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>{{ 'stopReport.to' | t }}</mat-label>
            <input matInput type="datetime-local" [(ngModel)]="toLocal" name="to" />
          </mat-form-field>
          <mat-form-field appearance="outline" class="vehicles-field">
            <mat-label>{{ 'stopReport.vehicles' | t }}</mat-label>
            <mat-select multiple [(ngModel)]="selectedVehicleIds" name="vids">
              @for (v of vehicles(); track v.id) {
                <mat-option [value]="v.id">{{ v.plateNumber }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
          <mat-form-field appearance="outline" class="vehicles-field">
            <mat-label>{{ 'stopReport.persons' | t }}</mat-label>
            <mat-select multiple [(ngModel)]="selectedPersonIds" name="pids">
              @for (p of persons(); track p.id) {
                <mat-option [value]="p.id">{{ p.firstName }} {{ p.lastName }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
        </div>
        <div class="controls tuning">
          <mat-form-field appearance="outline">
            <mat-label>{{ 'stopReport.minStopMinutes' | t }}</mat-label>
            <input matInput type="number" [(ngModel)]="minStopMinutes" name="minm" min="1" max="120" />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>{{ 'stopReport.maxSpeedKph' | t }}</mat-label>
            <input matInput type="number" [(ngModel)]="maxSpeedKph" name="maxs" min="1" max="40" />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>{{ 'stopReport.radiusMeters' | t }}</mat-label>
            <input matInput type="number" [(ngModel)]="radiusMeters" name="rad" min="15" max="500" />
          </mat-form-field>
          <button mat-raised-button color="primary" type="button" (click)="load()">
            {{ 'stopReport.load' | t }}
          </button>
        </div>
        <p class="muted">{{ 'stopReport.allSubjectsHint' | t }}</p>

        <div class="map-wrap">
          <div #mapEl class="map-canvas"></div>
        </div>

        <h3 class="table-title">{{ 'stopReport.tableTitle' | t }}</h3>
        <table mat-table [dataSource]="rows()" class="table">
          <ng-container matColumnDef="kind">
            <th mat-header-cell *matHeaderCellDef>{{ 'geofencing.entity' | t }}</th>
            <td mat-cell *matCellDef="let s">
              <mat-icon class="seg-ico" aria-hidden="true">{{
                s.subjectKind === 'vehicle' ? 'directions_car' : 'person'
              }}</mat-icon>
            </td>
          </ng-container>
          <ng-container matColumnDef="name">
            <th mat-header-cell *matHeaderCellDef>{{ 'fleetMap.name' | t }}</th>
            <td mat-cell *matCellDef="let s">{{ s.displayName }}</td>
          </ng-container>
          <ng-container matColumnDef="started">
            <th mat-header-cell *matHeaderCellDef>{{ 'stopReport.started' | t }}</th>
            <td mat-cell *matCellDef="let s">{{ s.startedAtUtc | date: 'short' }}</td>
          </ng-container>
          <ng-container matColumnDef="ended">
            <th mat-header-cell *matHeaderCellDef>{{ 'stopReport.ended' | t }}</th>
            <td mat-cell *matCellDef="let s">{{ s.endedAtUtc | date: 'short' }}</td>
          </ng-container>
          <ng-container matColumnDef="duration">
            <th mat-header-cell *matHeaderCellDef>{{ 'stopReport.duration' | t }}</th>
            <td mat-cell *matCellDef="let s">{{ durationLabel(s) }}</td>
          </ng-container>
          <ng-container matColumnDef="position">
            <th mat-header-cell *matHeaderCellDef>{{ 'stopReport.position' | t }}</th>
            <td mat-cell *matCellDef="let s">
              {{ s.latitude | number: '1.5-5' }}, {{ s.longitude | number: '1.5-5' }}
            </td>
          </ng-container>
          <ng-container matColumnDef="radius">
            <th mat-header-cell *matHeaderCellDef>{{ 'stopReport.spread' | t }}</th>
            <td mat-cell *matCellDef="let s">{{ s.maxRadiusMeters | number: '1.0-0' }} m</td>
          </ng-container>
          <tr mat-header-row *matHeaderRowDef="cols"></tr>
          <tr mat-row *matRowDef="let row; columns: cols"></tr>
        </table>
      </mat-card-content>
    </mat-card>
  `,
  styles: `
    .content {
      display: flex;
      flex-direction: column;
      gap: 0.75rem;
    }
    .controls {
      display: flex;
      flex-wrap: wrap;
      gap: 0.75rem;
      align-items: center;
    }
    .tuning mat-form-field {
      width: 140px;
    }
    .vehicles-field {
      min-width: 240px;
      flex: 1 1 260px;
    }
    .muted {
      margin: 0;
      font-size: 0.875rem;
      opacity: 0.85;
    }
    .hint {
      color: var(--mat-sys-error);
      margin: 0;
    }
    .map-wrap {
      width: 100%;
    }
    .map-canvas {
      width: 100%;
      height: 420px;
      border-radius: 8px;
      background: color-mix(in srgb, var(--mat-sys-outline) 12%, transparent);
    }
    .table-title {
      margin: 0.5rem 0 0;
      font-size: 1rem;
      font-weight: 600;
    }
    .table {
      width: 100%;
    }
    .seg-ico {
      font-size: 1.15rem;
      width: 1.15rem;
      height: 1.15rem;
      vertical-align: middle;
    }
  `,
})
export class StopPeriodsReportComponent {
  private readonly http = inject(HttpClient);
  private readonly uiConfig = inject(TenantUiConfigService);
  private readonly i18n = inject(I18nService);
  readonly mapEl = viewChild<ElementRef<HTMLElement>>('mapEl');

  readonly vehicles = signal<Vehicle[]>([]);
  readonly persons = signal<Person[]>([]);
  readonly rows = signal<StopPeriodRow[]>([]);
  readonly hint = signal<string | null>(null);

  fromLocal = '';
  toLocal = '';
  selectedVehicleIds: string[] = [];
  selectedPersonIds: string[] = [];
  minStopMinutes = 3;
  maxSpeedKph = 5;
  radiusMeters = 50;

  readonly cols = ['kind', 'name', 'started', 'ended', 'duration', 'position', 'radius'];

  private map: google.maps.Map | null = null;
  private mapMarkers: google.maps.Marker[] = [];

  constructor() {
    this.uiConfig.ensureLoaded();
    const to = new Date();
    const from = new Date(to.getTime() - 24 * 3600 * 1000);
    this.toLocal = this.toLocalInput(to);
    this.fromLocal = this.toLocalInput(from);
    this.http.get<Vehicle[]>('/api/tenant/vehicles').subscribe((v) => this.vehicles.set(v));
    this.http.get<Person[]>('/api/tenant/persons').subscribe((p) => this.persons.set(p));
    afterNextRender(() => {
      void this.initMapShell();
    });
  }

  durationLabel(s: StopPeriodRow): string {
    this.i18n.lang();
    const m = Math.floor(s.durationSeconds / 60);
    if (m < 60) return `${m} ${this.i18n.t('geofencing.minutes')}`;
    const h = Math.floor(m / 60);
    const rm = m % 60;
    return `${h} ${this.i18n.t('geofencing.hours')} ${rm} ${this.i18n.t('geofencing.minutes')}`;
  }

  async load(): Promise<void> {
    this.hint.set(null);
    const from = new Date(this.fromLocal);
    const to = new Date(this.toLocal);
    if (Number.isNaN(+from) || Number.isNaN(+to) || to <= from) {
      this.hint.set(this.i18n.t('stopReport.badRange'));
      return;
    }
    let params = new HttpParams()
      .set('fromUtc', from.toISOString())
      .set('toUtc', to.toISOString())
      .set('minStopMinutes', String(this.minStopMinutes))
      .set('maxSpeedKph', String(this.maxSpeedKph))
      .set('radiusMeters', String(this.radiusMeters));
    if (this.selectedVehicleIds.length > 0) {
      params = params.set('vehicleIds', this.selectedVehicleIds.join(','));
    }
    if (this.selectedPersonIds.length > 0) {
      params = params.set('personIds', this.selectedPersonIds.join(','));
    }
    try {
      const data = await firstValueFrom(
        this.http.get<StopPeriodRow[]>('/api/tenant/reports/stop-periods', { params }),
      );
      const ordered = [...data].sort(
        (a, b) => new Date(b.startedAtUtc).getTime() - new Date(a.startedAtUtc).getTime(),
      );
      this.rows.set(ordered);
      await this.drawStops(ordered);
    } catch {
      this.rows.set([]);
      this.hint.set(this.i18n.t('stopReport.loadFailed'));
      this.clearMarkers();
    }
  }

  private toLocalInput(d: Date): string {
    return new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
  }

  private async initMapShell(): Promise<void> {
    const el = this.mapEl()?.nativeElement;
    if (!el || this.map) return;
    let key = this.uiConfig.config()?.googleMapsApiKey?.trim();
    if (!key) {
      try {
        const cfg = await firstValueFrom(this.http.get<TenantUiConfig>('/api/tenant/config/ui'));
        this.uiConfig.config.set(cfg);
        key = cfg.googleMapsApiKey?.trim();
      } catch {
        return;
      }
    }
    if (!key) {
      this.hint.set(this.i18n.t('fleetMap.mapsKeyMissing'));
      return;
    }
    try {
      await ensureGoogleMapsReady(key);
      this.map = new google.maps.Map(el, { center: { lat: 31.9, lng: 35.2 }, zoom: 8 });
      applyGoogleMapResize(this.map);
    } catch {
      this.hint.set(this.i18n.t('fleetMap.mapsLoadFailed'));
    }
  }

  private clearMarkers(): void {
    for (const m of this.mapMarkers) {
      m.setMap(null);
    }
    this.mapMarkers = [];
  }

  private async drawStops(stops: StopPeriodRow[]): Promise<void> {
    if (!this.map) await this.initMapShell();
    if (!this.map) return;
    this.clearMarkers();
    if (stops.length === 0) return;

    const colorForSubject = new Map<string, string>();
    let ci = 0;
    for (const s of stops) {
      const key = `${s.subjectKind}:${s.subjectId}`;
      if (!colorForSubject.has(key)) {
        colorForSubject.set(key, MARKER_COLORS[ci % MARKER_COLORS.length]);
        ci++;
      }
    }

    const bounds = new google.maps.LatLngBounds();
    stops.forEach((s, i) => {
      const key = `${s.subjectKind}:${s.subjectId}`;
      const color = colorForSubject.get(key) ?? '#666';
      const marker = new google.maps.Marker({
        map: this.map!,
        position: { lat: s.latitude, lng: s.longitude },
        label: { text: String(i + 1), color: '#fff', fontSize: '11px', fontWeight: '600' },
        icon: {
          path: google.maps.SymbolPath.CIRCLE,
          scale: 10,
          fillColor: color,
          fillOpacity: 0.95,
          strokeColor: '#1a1a1a',
          strokeWeight: 1,
        },
        title: `${s.displayName} · ${s.startedAtUtc}`,
        zIndex: i,
      });
      this.mapMarkers.push(marker);
      bounds.extend({ lat: s.latitude, lng: s.longitude });
    });
    this.map.fitBounds(bounds, 56);
    applyGoogleMapResize(this.map);
  }
}
