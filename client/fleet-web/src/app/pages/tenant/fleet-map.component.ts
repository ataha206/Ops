import { HttpClient } from '@angular/common/http';
import {
  afterNextRender,
  Component,
  computed,
  ElementRef,
  inject,
  input,
  OnDestroy,
  signal,
  viewChild,
} from '@angular/core';
import { MatCardModule } from '@angular/material/card';
import { MatTableModule } from '@angular/material/table';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { firstValueFrom } from 'rxjs';
import { LiveFleetMapResponse } from '../../models';
import { applyGoogleMapResize, ensureGoogleMapsReady } from '../../core/google-maps-bootstrap';
import { TenantUiConfig } from '../../core/tenant-ui-config.service';
import { I18nService } from '../../core/i18n.service';
import { TranslatePipe } from '../../core/translate.pipe';

/** Re-fetch live pins and refresh the table + marker positions while this page is open. */
const LIVE_REFRESH_MS = 5000;

/** Min move (meters) before we accept a new heading from successive fixes. */
const MIN_MOVE_METERS_FOR_HEADING = 2;

const LIVE_STATE_COLOR: Record<number, string> = {
  0: '#188038',
  1: '#f9ab00',
  2: '#80868b',
};

function liveStateColor(liveState: number): string {
  return LIVE_STATE_COLOR[liveState] ?? '#5f6368';
}

function buildCarIconDataUrl(fill: string, headingDeg: number, size = 44): string {
  const c = document.createElement('canvas');
  c.width = size;
  c.height = size;
  const ctx = c.getContext('2d');
  if (!ctx) return '';
  const cx = size / 2;
  const cy = size / 2;
  ctx.translate(cx, cy);
  ctx.rotate((headingDeg * Math.PI) / 180);
  ctx.fillStyle = fill;
  ctx.strokeStyle = 'rgba(0,0,0,0.35)';
  ctx.lineWidth = 1.25;
  ctx.lineJoin = 'round';

  ctx.beginPath();
  ctx.roundRect(-8, 6, 16, 5, 2);
  ctx.fill();
  ctx.stroke();

  ctx.beginPath();
  ctx.roundRect(-9, -5, 18, 13, 3);
  ctx.fill();
  ctx.stroke();

  ctx.beginPath();
  ctx.roundRect(-7, -13, 14, 9, 2);
  ctx.fill();
  ctx.stroke();

  ctx.beginPath();
  ctx.moveTo(-6, -13);
  ctx.lineTo(0, -19);
  ctx.lineTo(6, -13);
  ctx.closePath();
  ctx.fill();
  ctx.stroke();

  return c.toDataURL('image/png');
}

/** Standing figure; facing top of canvas = north before rotation. */
function buildPersonIconDataUrl(fill: string, headingDeg: number, size = 40): string {
  const c = document.createElement('canvas');
  c.width = size;
  c.height = size;
  const ctx = c.getContext('2d');
  if (!ctx) return '';
  const cx = size / 2;
  const cy = size / 2;
  ctx.translate(cx, cy);
  ctx.rotate((headingDeg * Math.PI) / 180);
  ctx.fillStyle = fill;
  ctx.strokeStyle = 'rgba(0,0,0,0.35)';
  ctx.lineWidth = 1.25;

  ctx.beginPath();
  ctx.arc(0, -10, 5, 0, Math.PI * 2);
  ctx.fill();
  ctx.stroke();

  ctx.beginPath();
  ctx.roundRect(-6, -3, 12, 14, 3);
  ctx.fill();
  ctx.stroke();

  ctx.beginPath();
  ctx.moveTo(-6, 2);
  ctx.lineTo(-10, 12);
  ctx.moveTo(6, 2);
  ctx.lineTo(10, 12);
  ctx.stroke();

  return c.toDataURL('image/png');
}

export type FleetMapTableRow =
  | {
      kind: 'vehicle';
      id: string;
      label: string;
      liveState: number;
      lastSpeedKph: number | null;
      driverDisplayName: string | null;
    }
  | {
      kind: 'person';
      id: string;
      label: string;
      liveState: number;
      lastSpeedKph: number | null;
      driverDisplayName: null;
    };

@Component({
  selector: 'app-fleet-map',
  standalone: true,
  imports: [MatCardModule, MatTableModule, MatButtonModule, MatIconModule, TranslatePipe],
  template: `
    @if (variant() === 'dashboard') {
      <div class="embed">
        @if (mapHint()) {
          <p class="hint">{{ mapHint() }}</p>
        }
        <div class="map-wrap">
          <div #mapEl class="map-canvas dashboard"></div>
        </div>
        <p class="embed-caption">{{ 'fleetMap.dashboardCaption' | t }}</p>
      </div>
    } @else {
      <mat-card>
        <mat-card-title>{{ 'fleetMap.title' | t }}</mat-card-title>
        <mat-card-subtitle>{{ 'fleetMap.subtitleGoogle' | t }}</mat-card-subtitle>
        <mat-card-content>
          @if (mapHint()) {
            <p class="hint">{{ mapHint() }}</p>
          }
          <div class="map-wrap">
            <div #mapEl class="map-canvas"></div>
          </div>
          <table mat-table [dataSource]="rows()" class="table">
            <ng-container matColumnDef="kind">
              <th mat-header-cell *matHeaderCellDef>{{ 'fleetMap.entity' | t }}</th>
              <td mat-cell *matCellDef="let row">
                <mat-icon class="kind-ico" aria-hidden="true">{{
                  row.kind === 'vehicle' ? 'directions_car' : 'person'
                }}</mat-icon>
              </td>
            </ng-container>
            <ng-container matColumnDef="name">
              <th mat-header-cell *matHeaderCellDef>{{ 'fleetMap.name' | t }}</th>
              <td mat-cell *matCellDef="let row">{{ row.label }}</td>
            </ng-container>
            <ng-container matColumnDef="live">
              <th mat-header-cell *matHeaderCellDef>{{ 'fleetMap.liveState' | t }}</th>
              <td mat-cell *matCellDef="let row">{{ liveLabel(row.liveState) }}</td>
            </ng-container>
            <ng-container matColumnDef="speed">
              <th mat-header-cell *matHeaderCellDef>{{ 'fleetMap.speed' | t }}</th>
              <td mat-cell *matCellDef="let row">{{ row.lastSpeedKph ?? '—' }}</td>
            </ng-container>
            <ng-container matColumnDef="driver">
              <th mat-header-cell *matHeaderCellDef>{{ 'fleetMap.assignedOrDriver' | t }}</th>
              <td mat-cell *matCellDef="let row">
                {{
                  row.kind === 'vehicle'
                    ? (row.driverDisplayName ?? ('common.none' | t))
                    : ('fleetMap.fieldPerson' | t)
                }}
              </td>
            </ng-container>
            <tr mat-header-row *matHeaderRowDef="cols"></tr>
            <tr mat-row *matRowDef="let row; columns: cols"></tr>
          </table>
        </mat-card-content>
      </mat-card>
    }
  `,
  styles: `
    .map-wrap {
      margin-bottom: 1rem;
    }
    .map-canvas {
      width: 100%;
      height: 420px;
      border-radius: 8px;
      background: color-mix(in srgb, var(--mat-sys-outline) 12%, transparent);
    }
    .map-canvas.dashboard {
      height: 280px;
    }
    .embed-caption {
      margin: 0.5rem 0 0;
      font-size: 0.8rem;
      opacity: 0.75;
    }
    .hint {
      color: var(--mat-sys-error);
      margin: 0 0 0.75rem;
    }
    .table {
      width: 100%;
    }
    .kind-ico {
      vertical-align: middle;
      font-size: 1.25rem;
      width: 1.25rem;
      height: 1.25rem;
    }
  `,
})
export class FleetMapComponent implements OnDestroy {
  private readonly http = inject(HttpClient);
  private readonly i18n = inject(I18nService);
  readonly mapEl = viewChild<ElementRef<HTMLElement>>('mapEl');

  /** When <code>dashboard</code>, render compact map only (for home dashboard). */
  readonly variant = input<'full' | 'dashboard'>('full');

  readonly cols = ['kind', 'name', 'live', 'speed', 'driver'];
  private readonly livePayload = signal<LiveFleetMapResponse | null>(null);

  readonly rows = computed(() => toTableRows(this.livePayload()));

  readonly mapHint = signal<string | null>(null);

  private map: google.maps.Map | null = null;
  private readonly markersByKey = new Map<string, google.maps.Marker>();
  private readonly prevLatLngByKey = new Map<string, google.maps.LatLng>();
  private readonly lastHeadingByKey = new Map<string, number>();
  private readonly carIconUrlCache = new Map<string, string>();
  private readonly personIconUrlCache = new Map<string, string>();
  private refreshHandle: ReturnType<typeof setInterval> | null = null;
  private destroyed = false;

  constructor() {
    afterNextRender(() => {
      void this.bootstrap();
    });
  }

  ngOnDestroy(): void {
    this.destroyed = true;
    if (this.refreshHandle != null) {
      clearInterval(this.refreshHandle);
      this.refreshHandle = null;
    }
    for (const m of this.markersByKey.values()) m.setMap(null);
    this.markersByKey.clear();
    this.prevLatLngByKey.clear();
    this.lastHeadingByKey.clear();
    this.carIconUrlCache.clear();
    this.personIconUrlCache.clear();
    this.map = null;
  }

  private async bootstrap(): Promise<void> {
    const [cfg, live] = await Promise.all([
      firstValueFrom(this.http.get<TenantUiConfig>('/api/tenant/config/ui')),
      firstValueFrom(this.http.get<LiveFleetMapResponse>('/api/tenant/fleet-map/live')),
    ]);
    if (this.destroyed) return;
    this.livePayload.set(live);
    if (!cfg.googleMapsApiKey?.trim()) {
      this.mapHint.set(this.i18n.t('fleetMap.mapsKeyMissing'));
      return;
    }
    const el = this.mapEl()?.nativeElement;
    if (!el) return;
    try {
      await ensureGoogleMapsReady(cfg.googleMapsApiKey);
      if (this.destroyed) return;
      const valid = allValidPositions(live);
      const center =
        valid.length > 0 ? { lat: valid[0].lat, lng: valid[0].lng } : { lat: 31.9, lng: 35.2 };
      this.map = new google.maps.Map(el, { center, zoom: valid.length ? 10 : 8 });
      applyGoogleMapResize(this.map);
      this.syncMarkers(live);
      if (this.variant() !== 'dashboard') {
        this.startLiveRefresh();
      }
    } catch {
      this.mapHint.set(this.i18n.t('fleetMap.mapsLoadFailed'));
    }
  }

  private startLiveRefresh(): void {
    if (this.refreshHandle != null) clearInterval(this.refreshHandle);
    this.refreshHandle = setInterval(() => {
      void this.refreshLivePins();
    }, LIVE_REFRESH_MS);
  }

  private async refreshLivePins(): Promise<void> {
    if (this.destroyed || !this.map || this.variant() === 'dashboard') return;
    try {
      const live = await firstValueFrom(this.http.get<LiveFleetMapResponse>('/api/tenant/fleet-map/live'));
      if (this.destroyed || !this.map) return;
      this.livePayload.set(live);
      this.syncMarkers(live);
    } catch {
      /* keep last good data */
    }
  }

  private syncMarkers(live: LiveFleetMapResponse): void {
    if (!this.map) return;
    const seen = new Set<string>();

    for (const p of live.vehicles) {
      const key = `v:${p.vehicleId}`;
      seen.add(key);
      if (p.latitude == null || p.longitude == null) {
        this.removeMarker(key);
        continue;
      }
      const pos = { lat: p.latitude, lng: p.longitude };
      const latLng = new google.maps.LatLng(pos.lat, pos.lng);
      const heading = this.resolveHeading(key, latLng, p.lastHeadingDegrees);
      const icon = this.vehicleMarkerIcon(p.liveState, heading);

      let m = this.markersByKey.get(key);
      if (!m) {
        m = new google.maps.Marker({
          map: this.map,
          position: pos,
          title: p.plateNumber,
          icon,
          optimized: false,
        });
        this.markersByKey.set(key, m);
      } else {
        m.setPosition(pos);
        m.setTitle(p.plateNumber);
        m.setIcon(icon);
        m.setMap(this.map);
      }
    }

    for (const p of live.persons) {
      const key = `p:${p.personId}`;
      seen.add(key);
      if (p.latitude == null || p.longitude == null) {
        this.removeMarker(key);
        continue;
      }
      const pos = { lat: p.latitude, lng: p.longitude };
      const latLng = new google.maps.LatLng(pos.lat, pos.lng);
      const heading = this.resolveHeading(key, latLng, p.lastHeadingDegrees);
      const icon = this.personMarkerIcon(p.liveState, heading);
      const title = `${p.firstName} ${p.lastName}`.trim();

      let m = this.markersByKey.get(key);
      if (!m) {
        m = new google.maps.Marker({
          map: this.map,
          position: pos,
          title,
          icon,
          optimized: false,
        });
        this.markersByKey.set(key, m);
      } else {
        m.setPosition(pos);
        m.setTitle(title);
        m.setIcon(icon);
        m.setMap(this.map);
      }
    }

    for (const [key, marker] of this.markersByKey) {
      if (!seen.has(key)) {
        marker.setMap(null);
        this.markersByKey.delete(key);
        this.prevLatLngByKey.delete(key);
        this.lastHeadingByKey.delete(key);
      }
    }
  }

  private removeMarker(key: string): void {
    const existing = this.markersByKey.get(key);
    if (existing) {
      existing.setMap(null);
      this.markersByKey.delete(key);
    }
    this.prevLatLngByKey.delete(key);
    this.lastHeadingByKey.delete(key);
  }

  private resolveHeading(
    key: string,
    current: google.maps.LatLng,
    serverHeadingDegrees: number | null | undefined,
  ): number {
    if (serverHeadingDegrees != null && Number.isFinite(serverHeadingDegrees)) {
      const h = ((serverHeadingDegrees % 360) + 360) % 360;
      this.prevLatLngByKey.set(key, current);
      this.lastHeadingByKey.set(key, h);
      return h;
    }

    const prev = this.prevLatLngByKey.get(key);
    let heading = this.lastHeadingByKey.get(key) ?? 0;
    if (prev && google.maps.geometry?.spherical) {
      const moved = google.maps.geometry.spherical.computeDistanceBetween(prev, current);
      if (moved >= MIN_MOVE_METERS_FOR_HEADING) {
        heading = google.maps.geometry.spherical.computeHeading(prev, current);
        this.lastHeadingByKey.set(key, heading);
      }
    }
    this.prevLatLngByKey.set(key, current);
    return heading;
  }

  private vehicleMarkerIcon(liveState: number, headingDeg: number): google.maps.Icon {
    const snap = Math.round(headingDeg / 5) * 5;
    const fill = liveStateColor(liveState);
    const cacheKey = `${liveState}:${snap}`;
    let url = this.carIconUrlCache.get(cacheKey);
    if (!url) {
      url = buildCarIconDataUrl(fill, snap);
      if (this.carIconUrlCache.size > 300) this.carIconUrlCache.clear();
      this.carIconUrlCache.set(cacheKey, url);
    }
    const s = 44;
    return {
      url,
      scaledSize: new google.maps.Size(s, s),
      anchor: new google.maps.Point(s / 2, s / 2),
    };
  }

  private personMarkerIcon(liveState: number, headingDeg: number): google.maps.Icon {
    const snap = Math.round(headingDeg / 5) * 5;
    const fill = liveStateColor(liveState);
    const cacheKey = `${liveState}:${snap}`;
    let url = this.personIconUrlCache.get(cacheKey);
    if (!url) {
      url = buildPersonIconDataUrl(fill, snap);
      if (this.personIconUrlCache.size > 300) this.personIconUrlCache.clear();
      this.personIconUrlCache.set(cacheKey, url);
    }
    const s = 40;
    return {
      url,
      scaledSize: new google.maps.Size(s, s),
      anchor: new google.maps.Point(s / 2, s / 2),
    };
  }

  liveLabel(v: number): string {
    this.i18n.lang();
    return this.i18n.t('vehicleLiveState.' + v);
  }
}

function toTableRows(live: LiveFleetMapResponse | null): FleetMapTableRow[] {
  if (!live) return [];
  const vRows: FleetMapTableRow[] = live.vehicles.map((p) => ({
    kind: 'vehicle' as const,
    id: p.vehicleId,
    label: p.plateNumber,
    liveState: p.liveState,
    lastSpeedKph: p.lastSpeedKph,
    driverDisplayName: p.driverDisplayName,
  }));
  const pRows: FleetMapTableRow[] = live.persons.map((p) => ({
    kind: 'person' as const,
    id: p.personId,
    label: `${p.firstName} ${p.lastName}`.trim(),
    liveState: p.liveState,
    lastSpeedKph: p.lastSpeedKph,
    driverDisplayName: null,
  }));
  return [...vRows, ...pRows].sort((a, b) => a.label.localeCompare(b.label));
}

function allValidPositions(live: LiveFleetMapResponse): { lat: number; lng: number }[] {
  const out: { lat: number; lng: number }[] = [];
  for (const p of live.vehicles) {
    if (p.latitude != null && p.longitude != null) out.push({ lat: p.latitude, lng: p.longitude });
  }
  for (const p of live.persons) {
    if (p.latitude != null && p.longitude != null) out.push({ lat: p.latitude, lng: p.longitude });
  }
  return out;
}

