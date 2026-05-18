import { HttpClient, HttpParams } from '@angular/common/http';
import {
  afterNextRender,
  Component,
  ElementRef,
  OnDestroy,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { firstValueFrom } from 'rxjs';
import { TrackPoint, Vehicle, VehiclePlaybackMarker, Person } from '../../models';
import { applyGoogleMapResize, ensureGoogleMapsReady } from '../../core/google-maps-bootstrap';
import { I18nService } from '../../core/i18n.service';
import { TenantUiConfig, TenantUiConfigService } from '../../core/tenant-ui-config.service';
import { TrackPlaybackEngine } from '../../core/track-playback.engine';
import { TranslatePipe } from '../../core/translate.pipe';

@Component({
  selector: 'app-vehicle-track',
  standalone: true,
  imports: [
    FormsModule,
    MatCardModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatButtonModule,
    MatCheckboxModule,
    TranslatePipe,
  ],
  template: `
    <mat-card>
      <mat-card-title>{{ 'vehicleTrack.title' | t }}</mat-card-title>
      <mat-card-subtitle>{{ 'vehicleTrack.subtitle' | t }}</mat-card-subtitle>
      <mat-card-content class="content">
        @if (hint()) {
          <p class="hint">{{ hint() }}</p>
        }
        <div class="controls">
          <mat-form-field appearance="outline">
            <mat-label>{{ 'vehicleTrack.subject' | t }}</mat-label>
            <mat-select [(ngModel)]="trackKind" name="tk">
              <mat-option value="vehicle">{{ 'vehicleTrack.optionVehicle' | t }}</mat-option>
              <mat-option value="person">{{ 'vehicleTrack.optionPerson' | t }}</mat-option>
            </mat-select>
          </mat-form-field>
          @if (trackKind === 'vehicle') {
            <mat-form-field appearance="outline">
              <mat-label>{{ 'vehicleTrack.vehicle' | t }}</mat-label>
              <mat-select [(ngModel)]="vehicleId" name="vid">
                <mat-option [value]="''">{{ 'common.none' | t }}</mat-option>
                @for (v of vehicles(); track v.id) {
                  <mat-option [value]="v.id">{{ v.plateNumber }}</mat-option>
                }
              </mat-select>
            </mat-form-field>
          } @else {
            <mat-form-field appearance="outline">
              <mat-label>{{ 'vehicleTrack.person' | t }}</mat-label>
              <mat-select [(ngModel)]="personId" name="pid">
                <mat-option [value]="''">{{ 'common.none' | t }}</mat-option>
                @for (p of persons(); track p.id) {
                  <mat-option [value]="p.id">{{ p.firstName }} {{ p.lastName }}</mat-option>
                }
              </mat-select>
            </mat-form-field>
          }
          <mat-form-field appearance="outline">
            <mat-label>{{ 'vehicleTrack.fromUtc' | t }}</mat-label>
            <input matInput type="datetime-local" [(ngModel)]="fromLocal" name="from" />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>{{ 'vehicleTrack.toUtc' | t }}</mat-label>
            <input matInput type="datetime-local" [(ngModel)]="toLocal" name="to" />
          </mat-form-field>
          <button mat-raised-button color="primary" type="button" (click)="loadTrack()">
            {{ 'vehicleTrack.load' | t }}
          </button>
        </div>
        @if (points().length > 0) {
          <div class="playback">
            <button mat-stroked-button type="button" (click)="togglePlay()" [disabled]="engine.timespanMs <= 0">
              {{ isPlaying() ? ('vehicleTrack.pause' | t) : ('vehicleTrack.play' | t) }}
            </button>
            <button mat-button type="button" (click)="resetPlayback()">{{ 'vehicleTrack.reset' | t }}</button>
            <mat-form-field appearance="outline" class="speed-field">
              <mat-label>{{ 'vehicleTrack.playbackSpeed' | t }}</mat-label>
              <mat-select [(ngModel)]="speedMultiplier" name="spdm">
                @for (x of speedOptions; track x) {
                  <mat-option [value]="x">{{ x }}×</mat-option>
                }
              </mat-select>
            </mat-form-field>
            <mat-checkbox class="follow-chk" [(ngModel)]="followCamera" name="follow">
              {{ 'vehicleTrack.followVehicle' | t }}
            </mat-checkbox>
            <span class="meta">{{ playbackLabel() }}</span>
          </div>
          <input
            type="range"
            class="slider"
            min="0"
            max="1"
            step="0.001"
            [(ngModel)]="playProgress"
            name="prog"
            (ngModelChange)="onScrub()"
          />
        }
        <div class="map-wrap">
          <div #mapEl class="map-canvas"></div>
        </div>
      </mat-card-content>
    </mat-card>
  `,
  styles: `
    .content {
      display: flex;
      flex-direction: column;
      gap: 1rem;
    }
    .controls {
      display: flex;
      flex-wrap: wrap;
      gap: 0.75rem;
      align-items: center;
    }
    .playback {
      display: flex;
      flex-wrap: wrap;
      gap: 0.5rem;
      align-items: center;
    }
    .speed-field {
      width: 8rem;
      margin-bottom: -1.25rem;
    }
    .follow-chk {
      margin-left: 0.25rem;
    }
    .meta {
      font-size: 0.875rem;
      opacity: 0.85;
      flex: 1 1 auto;
      min-width: 12rem;
    }
    .slider {
      width: 100%;
      min-width: 200px;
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
    .hint {
      color: var(--mat-sys-error);
      margin: 0;
    }
  `,
})
export class VehicleTrackComponent implements OnDestroy {
  private readonly http = inject(HttpClient);
  private readonly uiConfig = inject(TenantUiConfigService);
  private readonly i18n = inject(I18nService);
  readonly mapEl = viewChild<ElementRef<HTMLElement>>('mapEl');

  readonly vehicles = signal<Vehicle[]>([]);
  readonly persons = signal<Person[]>([]);
  readonly points = signal<TrackPoint[]>([]);
  readonly playbackMarkers = signal<VehiclePlaybackMarker[]>([]);
  readonly hint = signal<string | null>(null);
  readonly isPlaying = signal(false);

  readonly engine = new TrackPlaybackEngine();
  readonly speedOptions = [0.25, 0.5, 1, 2, 4, 8, 16];

  trackKind: 'vehicle' | 'person' = 'vehicle';
  vehicleId = '';
  personId = '';
  fromLocal = '';
  toLocal = '';
  /** Position along the track in wall-clock time, 0…1. */
  playProgress = 0;
  speedMultiplier = 1;
  followCamera = true;

  private map: google.maps.Map | null = null;
  private polyline: google.maps.Polyline | null = null;
  private vehicleMarker: google.maps.Marker | null = null;
  private eventMarkerObjs: google.maps.Marker[] = [];
  private rafId = 0;
  private lastFrameMs = 0;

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

  ngOnDestroy(): void {
    this.stopPlaybackLoop();
  }

  playbackLabel(): string {
    this.i18n.lang();
    const pts = this.points();
    if (!pts.length) return '';
    const s = this.engine.sample(this.playProgress);
    if (!s) return '';
    const t = new Date(s.atUtcMs).toLocaleString();
    const sp = s.speedKph != null ? ` · ${s.speedKph} km/h` : '';
    const approxIdx =
      pts.length > 1 ? Math.round(this.playProgress * (pts.length - 1)) + 1 : 1;
    return `${approxIdx} / ${pts.length} · ${t}${sp}`;
  }

  async loadTrack(): Promise<void> {
    this.hint.set(null);
    this.stopPlaybackLoop();
    this.isPlaying.set(false);
    if (this.trackKind === 'vehicle') {
      if (!this.vehicleId) {
        this.hint.set(this.i18n.t('vehicleTrack.pickVehicle'));
        return;
      }
    } else if (!this.personId) {
      this.hint.set(this.i18n.t('vehicleTrack.pickPerson'));
      return;
    }
    const from = new Date(this.fromLocal);
    const to = new Date(this.toLocal);
    if (Number.isNaN(+from) || Number.isNaN(+to) || to <= from) {
      this.hint.set(this.i18n.t('vehicleTrack.badRange'));
      return;
    }
    const params = new HttpParams()
      .set('fromUtc', from.toISOString())
      .set('toUtc', to.toISOString());
    const base =
      this.trackKind === 'vehicle'
        ? `/api/tenant/vehicles/${this.vehicleId}`
        : `/api/tenant/persons/${this.personId}`;
    try {
      const pts = await firstValueFrom(this.http.get<TrackPoint[]>(`${base}/track`, { params }));
      this.points.set(pts);
      this.engine.setTrack(pts);
      this.playProgress = 0;

      let markers: VehiclePlaybackMarker[] = [];
      if (this.trackKind === 'vehicle') {
        try {
          markers = await firstValueFrom(
            this.http.get<VehiclePlaybackMarker[]>(`${base}/playback-markers`, { params }),
          );
        } catch {
          markers = [];
        }
      }
      this.playbackMarkers.set(markers);

      if (!pts.length) this.hint.set(this.i18n.t('vehicleTrack.noPoints'));
      await this.drawRoute();
      this.applySample();
    } catch {
      this.points.set([]);
      this.playbackMarkers.set([]);
      this.engine.setTrack([]);
      this.hint.set(this.i18n.t('vehicleTrack.loadFailed'));
    }
  }

  togglePlay(): void {
    if (this.points().length < 2 || this.engine.timespanMs <= 0) return;
    if (this.isPlaying()) {
      this.stopPlaybackLoop();
      this.isPlaying.set(false);
      return;
    }
    if (this.playProgress >= 0.999) this.playProgress = 0;
    this.isPlaying.set(true);
    this.lastFrameMs = 0;
    this.scheduleFrame();
  }

  resetPlayback(): void {
    this.stopPlaybackLoop();
    this.isPlaying.set(false);
    this.playProgress = 0;
    this.applySample();
  }

  onScrub(): void {
    if (this.isPlaying()) {
      this.stopPlaybackLoop();
      this.isPlaying.set(false);
    }
    this.applySample();
  }

  private scheduleFrame(): void {
    this.rafId = requestAnimationFrame((ts) => this.onAnimationFrame(ts));
  }

  private onAnimationFrame(ts: number): void {
    if (!this.isPlaying()) return;
    if (this.lastFrameMs === 0) this.lastFrameMs = ts;
    const dt = ts - this.lastFrameMs;
    this.lastFrameMs = ts;
    const span = this.engine.timespanMs;
    if (span <= 0) {
      this.stopPlaybackLoop();
      this.isPlaying.set(false);
      return;
    }
    this.playProgress = Math.min(1, this.playProgress + (dt * this.speedMultiplier) / span);
    this.applySample();
    if (this.playProgress >= 1) {
      this.stopPlaybackLoop();
      this.isPlaying.set(false);
      return;
    }
    this.scheduleFrame();
  }

  private stopPlaybackLoop(): void {
    if (this.rafId !== 0) {
      cancelAnimationFrame(this.rafId);
      this.rafId = 0;
    }
    this.lastFrameMs = 0;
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
        const cfg = await firstValueFrom(
          this.http.get<TenantUiConfig>('/api/tenant/config/ui'),
        );
        this.uiConfig.config.set(cfg);
        key = cfg.googleMapsApiKey?.trim();
      } catch {
        /* ignore */
      }
    }
    if (!key) {
      this.hint.set(this.i18n.t('fleetMap.mapsKeyMissing'));
      return;
    }
    try {
      await ensureGoogleMapsReady(key);
      this.map = new google.maps.Map(el, {
        center: { lat: 31.9, lng: 35.2 },
        zoom: 8,
      });
      applyGoogleMapResize(this.map);
    } catch {
      this.hint.set(this.i18n.t('fleetMap.mapsLoadFailed'));
    }
  }

  private async drawRoute(): Promise<void> {
    const pts = this.points();
    if (!this.map) await this.initMapShell();
    if (!this.map) return;

    this.polyline?.setMap(null);
    this.polyline = null;
    this.vehicleMarker?.setMap(null);
    this.vehicleMarker = null;
    this.clearEventMarkers();

    if (!pts.length) return;

    const path = pts.map((p) => ({ lat: p.latitude, lng: p.longitude }));
    const lineColor = this.trackKind === 'person' ? '#1565c0' : '#1a73e8';
    this.polyline = new google.maps.Polyline({
      path,
      geodesic: true,
      strokeColor: lineColor,
      strokeOpacity: 0.9,
      strokeWeight: 4,
    });
    this.polyline.setMap(this.map);

    const bounds = new google.maps.LatLngBounds();
    for (const p of path) bounds.extend(p);
    this.map.fitBounds(bounds, 48);
    applyGoogleMapResize(this.map);

    this.drawEventPins();
    this.vehicleMarker = new google.maps.Marker({
      map: this.map,
      position: path[0],
      zIndex: 4,
      title: 'playback',
      icon: this.buildPlaybackSymbol(0),
    });
  }

  private drawEventPins(): void {
    const map = this.map;
    if (!map) return;
    for (const m of this.playbackMarkers()) {
      if (m.latitude == null || m.longitude == null) continue;
      const obj = new google.maps.Marker({
        map,
        position: { lat: m.latitude, lng: m.longitude },
        title: `${m.title}${m.subtitle ? ` — ${m.subtitle}` : ''}`,
        zIndex: 2,
        icon: {
          path: google.maps.SymbolPath.CIRCLE,
          scale: 5,
          strokeWeight: 2,
          strokeColor: '#ffffff',
          fillColor: colorForPlaybackKind(m.kind),
          fillOpacity: 0.94,
        },
      });
      this.eventMarkerObjs.push(obj);
    }
  }

  private clearEventMarkers(): void {
    for (const m of this.eventMarkerObjs) m.setMap(null);
    this.eventMarkerObjs = [];
  }

  private applySample(): void {
    if (!this.vehicleMarker || !this.map) return;
    const pts = this.points();
    if (!pts.length) return;
    const s = this.engine.sample(this.playProgress);
    if (!s) return;
    const pos = { lat: s.latitude, lng: s.longitude };
    this.vehicleMarker.setPosition(pos);
    this.vehicleMarker.setIcon(this.buildPlaybackSymbol(s.bearingDeg));
    if (this.followCamera) {
      this.map.panTo(pos);
    }
  }

  private buildPlaybackSymbol(bearingDeg: number): google.maps.Symbol {
    if (this.trackKind === 'person') {
      return {
        path: google.maps.SymbolPath.CIRCLE,
        scale: 8,
        strokeWeight: 2,
        strokeColor: '#0d47a1',
        fillColor: '#1976d2',
        fillOpacity: 1,
      };
    }
    return {
      path: google.maps.SymbolPath.FORWARD_CLOSED_ARROW,
      scale: 5.5,
      strokeWeight: 2,
      strokeColor: '#880e4f',
      fillColor: '#d81b60',
      fillOpacity: 1,
      rotation: bearingDeg,
      anchor: new google.maps.Point(0, 0),
    };
  }
}

function colorForPlaybackKind(kind: string): string {
  switch (kind) {
    case 'start':
      return '#2e7d32';
    case 'stop':
      return '#c62828';
    case 'idle':
      return '#f57c00';
    case 'geofence_enter':
      return '#1565c0';
    case 'geofence_exit':
      return '#6a1b9a';
    case 'alert':
    case 'behavior':
      return '#b71c1c';
    default:
      return '#5f6368';
  }
}
