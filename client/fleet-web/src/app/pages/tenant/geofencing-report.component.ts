import {
  afterNextRender,
  Component,
  ElementRef,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { DatePipe } from '@angular/common';
import { HttpClient, HttpParams } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { RouterLink } from '@angular/router';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { MatIconModule } from '@angular/material/icon';
import { firstValueFrom } from 'rxjs';
import { GeofencingReport, GeofenceStaySegment, Person, Vehicle } from '../../models';
import { applyGoogleMapResize, ensureGoogleMapsReady } from '../../core/google-maps-bootstrap';
import { TenantUiConfig, TenantUiConfigService } from '../../core/tenant-ui-config.service';
import { AuthService } from '../../core/auth.service';
import { I18nService } from '../../core/i18n.service';
import { TranslatePipe } from '../../core/translate.pipe';

const TRACK_COLORS = ['#1a73e8', '#d93025', '#188038', '#f9ab00', '#9334e6', '#00a790', '#c5221f', '#1967d2'];

@Component({
  selector: 'app-geofencing-report',
  standalone: true,
  imports: [
    FormsModule,
    DatePipe,
    MatCardModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatTableModule,
    TranslatePipe,
    RouterLink,
    MatIconModule,
  ],
  template: `
    <mat-card>
      <mat-card-title class="title-row">
        <span>{{ 'geofencing.title' | t }}</span>
        @if (auth.isTenantAdmin()) {
          <a mat-stroked-button routerLink="/app/geofences">{{ 'nav.geofences' | t }}</a>
        }
      </mat-card-title>
      <mat-card-subtitle>{{ 'geofencing.subtitle' | t }}</mat-card-subtitle>
      <mat-card-content class="content">
        @if (hint()) {
          <p class="hint">{{ hint() }}</p>
        }
        <div class="controls">
          <mat-form-field appearance="outline">
            <mat-label>{{ 'geofencing.from' | t }}</mat-label>
            <input matInput type="datetime-local" [(ngModel)]="fromLocal" name="from" />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>{{ 'geofencing.to' | t }}</mat-label>
            <input matInput type="datetime-local" [(ngModel)]="toLocal" name="to" />
          </mat-form-field>
          <mat-form-field appearance="outline" class="vehicles-field">
            <mat-label>{{ 'geofencing.vehicles' | t }}</mat-label>
            <mat-select multiple [(ngModel)]="selectedVehicleIds" name="vids">
              @for (v of vehicles(); track v.id) {
                <mat-option [value]="v.id">{{ v.plateNumber }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
          <mat-form-field appearance="outline" class="vehicles-field">
            <mat-label>{{ 'geofencing.persons' | t }}</mat-label>
            <mat-select multiple [(ngModel)]="selectedPersonIds" name="pids">
              @for (p of persons(); track p.id) {
                <mat-option [value]="p.id">{{ p.firstName }} {{ p.lastName }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
          <button mat-raised-button color="primary" type="button" (click)="load()">
            {{ 'geofencing.load' | t }}
          </button>
        </div>
        <p class="muted">{{ 'geofencing.allSubjectsHint' | t }}</p>

        <div class="map-wrap">
          <div #mapEl class="map-canvas"></div>
        </div>

        <h3 class="table-title">{{ 'geofencing.segmentsTitle' | t }}</h3>
        <table mat-table [dataSource]="sortedSegments()" class="table">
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
          <ng-container matColumnDef="zone">
            <th mat-header-cell *matHeaderCellDef>{{ 'geofencing.zone' | t }}</th>
            <td mat-cell *matCellDef="let s">
              {{ s.geofenceName ?? ('geofencing.outside' | t) }}
            </td>
          </ng-container>
          <ng-container matColumnDef="entered">
            <th mat-header-cell *matHeaderCellDef>{{ 'geofencing.entered' | t }}</th>
            <td mat-cell *matCellDef="let s">{{ s.enteredAtUtc | date: 'short' }}</td>
          </ng-container>
          <ng-container matColumnDef="exited">
            <th mat-header-cell *matHeaderCellDef>{{ 'geofencing.exited' | t }}</th>
            <td mat-cell *matCellDef="let s">{{ s.exitedAtUtc ? (s.exitedAtUtc | date: 'short') : '—' }}</td>
          </ng-container>
          <ng-container matColumnDef="duration">
            <th mat-header-cell *matHeaderCellDef>{{ 'geofencing.duration' | t }}</th>
            <td mat-cell *matCellDef="let s">{{ durationLabel(s) }}</td>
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
      height: 480px;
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
    .title-row {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: 0.75rem;
    }
  `,
})
export class GeofencingReportComponent {
  private readonly http = inject(HttpClient);
  private readonly uiConfig = inject(TenantUiConfigService);
  private readonly i18n = inject(I18nService);
  readonly auth = inject(AuthService);
  readonly mapEl = viewChild<ElementRef<HTMLElement>>('mapEl');

  readonly vehicles = signal<Vehicle[]>([]);
  readonly persons = signal<Person[]>([]);
  readonly sortedSegments = signal<GeofenceStaySegment[]>([]);
  readonly hint = signal<string | null>(null);

  fromLocal = '';
  toLocal = '';
  selectedVehicleIds: string[] = [];
  selectedPersonIds: string[] = [];

  readonly cols = ['kind', 'name', 'zone', 'entered', 'exited', 'duration'];

  private map: google.maps.Map | null = null;
  private mapOverlays: Array<google.maps.Polygon | google.maps.Polyline> = [];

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

  durationLabel(s: GeofenceStaySegment): string {
    this.i18n.lang();
    const a = new Date(s.enteredAtUtc).getTime();
    const b = s.exitedAtUtc ? new Date(s.exitedAtUtc).getTime() : Date.now();
    const ms = Math.max(0, b - a);
    const m = Math.floor(ms / 60000);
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
      this.hint.set(this.i18n.t('geofencing.badRange'));
      return;
    }
    let params = new HttpParams().set('fromUtc', from.toISOString()).set('toUtc', to.toISOString());
    if (this.selectedVehicleIds.length > 0) {
      params = params.set('vehicleIds', this.selectedVehicleIds.join(','));
    }
    if (this.selectedPersonIds.length > 0) {
      params = params.set('personIds', this.selectedPersonIds.join(','));
    }
    try {
      const data = await firstValueFrom(
        this.http.get<GeofencingReport>('/api/tenant/geofencing/report', { params }),
      );
      const segs = [...data.segments].sort(
        (x, y) => new Date(x.enteredAtUtc).getTime() - new Date(y.enteredAtUtc).getTime(),
      );
      this.sortedSegments.set(segs);
      await this.drawMap(data);
    } catch {
      this.sortedSegments.set([]);
      this.hint.set(this.i18n.t('geofencing.loadFailed'));
      this.clearOverlays();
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

  private clearOverlays(): void {
    for (const o of this.mapOverlays) {
      o.setMap(null);
    }
    this.mapOverlays = [];
  }

  private async drawMap(data: GeofencingReport): Promise<void> {
    if (!this.map) await this.initMapShell();
    if (!this.map) return;
    this.clearOverlays();
    const bounds = new google.maps.LatLngBounds();
    let has = false;

    for (const z of data.geofences) {
      if (z.ring.length < 3) continue;
      const path = z.ring.map((p) => ({ lat: p.latitude, lng: p.longitude }));
      const stroke = z.colorHex?.trim() || '#666666';
      const poly = new google.maps.Polygon({
        paths: path,
        strokeColor: stroke,
        strokeOpacity: z.isActive ? 0.95 : 0.5,
        strokeWeight: 2,
        fillColor: stroke,
        fillOpacity: z.isActive ? 0.12 : 0.04,
        map: this.map,
      });
      this.mapOverlays.push(poly);
      for (const p of path) {
        bounds.extend(p);
        has = true;
      }
    }

    data.tracks.forEach((tr, i) => {
      const pts = tr.points;
      if (pts.length < 2) return;
      const path = pts.map((p) => ({ lat: p.latitude, lng: p.longitude }));
      const color = TRACK_COLORS[i % TRACK_COLORS.length];
      const line = new google.maps.Polyline({
        path,
        geodesic: true,
        strokeColor: color,
        strokeOpacity: 0.9,
        strokeWeight: tr.subjectKind === 'person' ? 2 : 3,
        map: this.map,
      });
      if (tr.subjectKind === 'person') {
        line.setOptions({
          icons: [
            {
              icon: { path: 'M 0,-1 0,1', strokeOpacity: 1, scale: 2 },
              offset: '0',
              repeat: '14px',
            },
          ],
        });
      }
      this.mapOverlays.push(line);
      for (const p of path) {
        bounds.extend(p);
        has = true;
      }
    });

    if (has) {
      this.map.fitBounds(bounds, 48);
      applyGoogleMapResize(this.map);
    }
  }
}
