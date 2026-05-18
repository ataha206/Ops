import { afterNextRender, Component, ElementRef, inject, viewChild } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { firstValueFrom } from 'rxjs';
import { Geofence } from '../models';
import { applyGoogleMapResize, ensureGoogleMapsReady } from '../core/google-maps-bootstrap';
import { TranslatePipe } from '../core/translate.pipe';
import { I18nService } from '../core/i18n.service';
import { TenantUiConfig, TenantUiConfigService } from '../core/tenant-ui-config.service';

export interface GeofenceFormDialogData {
  geofence: Geofence | null;
}

@Component({
  selector: 'app-geofence-form-dialog',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    MatDialogModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatCheckboxModule,
    TranslatePipe,
  ],
  template: `
    <h2 mat-dialog-title>
      {{ data.geofence ? ('geofences.edit' | t) : ('geofences.add' | t) }}
    </h2>
    <mat-dialog-content class="scrollable">
      <form [formGroup]="form" id="gf" (ngSubmit)="save()" class="dialog-form wide">
        <mat-form-field appearance="outline">
          <mat-label>{{ 'geofences.name' | t }}</mat-label>
          <input matInput formControlName="name" />
        </mat-form-field>
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'geofences.description' | t }}</mat-label>
          <textarea matInput rows="2" formControlName="description"></textarea>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'geofences.color' | t }}</mat-label>
          <input matInput type="text" formControlName="colorHex" placeholder="#4285F4" />
        </mat-form-field>
        <mat-checkbox formControlName="isActive">{{ 'geofences.active' | t }}</mat-checkbox>

        <h4 class="section-title">{{ 'geofences.drawOnMap' | t }}</h4>
        <p class="hint-text">{{ 'geofences.drawHint' | t }}</p>
        <div class="map-actions">
          <button mat-stroked-button type="button" (click)="undo()">{{ 'geofences.undoPoint' | t }}</button>
          <button mat-stroked-button type="button" (click)="clear()">{{ 'geofences.clearPolygon' | t }}</button>
          <span class="vertex-count">{{ 'geofences.vertexCount' | t }}: {{ path.length }}</span>
        </div>
        <div class="map-wrap">
          <div #mapEl class="map-canvas"></div>
        </div>
      </form>
    </mat-dialog-content>
    <mat-dialog-actions align="end" class="dialog-actions">
      <button mat-button type="button" mat-dialog-close>{{ 'common.cancel' | t }}</button>
      <button mat-raised-button color="primary" type="submit" form="gf" [disabled]="form.invalid || path.length < 3">
        {{ 'common.save' | t }}
      </button>
    </mat-dialog-actions>
  `,
  styleUrl: './form-dialog.shared.scss',
  styles: `
    .hint-text {
      grid-column: 1 / -1;
      margin: 0;
      font-size: 0.875rem;
      opacity: 0.85;
    }
    .map-actions {
      grid-column: 1 / -1;
      display: flex;
      flex-wrap: wrap;
      gap: 0.5rem;
      align-items: center;
    }
    .vertex-count {
      font-size: 0.875rem;
    }
    .map-wrap {
      grid-column: 1 / -1;
    }
    .map-canvas {
      width: 100%;
      height: 360px;
      border-radius: 8px;
      background: color-mix(in srgb, var(--mat-sys-outline) 12%, transparent);
    }
  `,
})
export class GeofenceFormDialogComponent {
  private readonly http = inject(HttpClient);
  private readonly fb = inject(FormBuilder);
  private readonly i18n = inject(I18nService);
  private readonly uiConfig = inject(TenantUiConfigService);
  readonly dialogRef = inject(MatDialogRef<GeofenceFormDialogComponent, boolean>);
  readonly data = inject<GeofenceFormDialogData>(MAT_DIALOG_DATA);
  readonly mapEl = viewChild<ElementRef<HTMLElement>>('mapEl');

  path: google.maps.LatLngLiteral[] = [];
  private map: google.maps.Map | null = null;
  private polygon: google.maps.Polygon | null = null;
  private markers: google.maps.Marker[] = [];

  readonly form = this.fb.nonNullable.group({
    name: ['', Validators.required],
    description: [''],
    colorHex: ['#4285F4'],
    isActive: [true],
  });

  constructor() {
    const g = this.data.geofence;
    if (g) {
      this.path = g.ring.map((p) => ({ lat: p.latitude, lng: p.longitude }));
      this.form.patchValue({
        name: g.name,
        description: g.description ?? '',
        colorHex: g.colorHex?.trim() || '#4285F4',
        isActive: g.isActive,
      });
    }
    this.uiConfig.ensureLoaded();
    afterNextRender(() => {
      void this.initMap();
    });
  }

  undo(): void {
    this.path.pop();
    this.refreshPolygon();
  }

  clear(): void {
    this.path = [];
    this.refreshPolygon();
  }

  private async initMap(): Promise<void> {
    const el = this.mapEl()?.nativeElement;
    if (!el) return;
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
    if (!key) return;
    try {
      await ensureGoogleMapsReady(key);
      const center =
        this.path.length > 0
          ? this.path[0]
          : { lat: 31.9, lng: 35.2 };
      this.map = new google.maps.Map(el, { center, zoom: this.path.length ? 12 : 8 });
      applyGoogleMapResize(this.map);
      this.map.addListener('click', (e: google.maps.MapMouseEvent) => {
        if (!e.latLng) return;
        this.path.push({ lat: e.latLng.lat(), lng: e.latLng.lng() });
        this.refreshPolygon();
      });
      this.form.controls.colorHex.valueChanges.subscribe(() => {
        if (this.path.length >= 3) this.refreshPolygon();
      });
      this.refreshPolygon();
    } catch {
      /* ignore */
    }
  }

  private refreshPolygon(): void {
    for (const m of this.markers) m.setMap(null);
    this.markers = [];
    this.polygon?.setMap(null);
    this.polygon = null;
    if (!this.map) return;
    const stroke = this.form.controls.colorHex.value?.trim() || '#4285F4';
    for (const p of this.path) {
      const m = new google.maps.Marker({ position: p, map: this.map });
      this.markers.push(m);
    }
    if (this.path.length >= 3) {
      this.polygon = new google.maps.Polygon({
        paths: this.path,
        strokeColor: stroke,
        strokeOpacity: 0.95,
        strokeWeight: 2,
        fillColor: stroke,
        fillOpacity: 0.18,
        map: this.map,
      });
      const bounds = new google.maps.LatLngBounds();
      for (const p of this.path) bounds.extend(p);
      this.map.fitBounds(bounds, 32);
      applyGoogleMapResize(this.map);
    } else if (this.path.length === 1) {
      this.map.setCenter(this.path[0]);
      this.map.setZoom(14);
      applyGoogleMapResize(this.map);
    }
  }

  save(): void {
    if (this.form.invalid || this.path.length < 3) return;
    const v = this.form.getRawValue();
    const ring = this.path.map((p) => ({ latitude: p.lat, longitude: p.lng }));
    const payload = {
      name: v.name.trim(),
      description: v.description?.trim() || null,
      ring,
      colorHex: v.colorHex?.trim() || null,
      isActive: v.isActive,
    };
    const id = this.data.geofence?.id;
    if (id) {
      this.http.put(`/api/tenant/geofences/${id}`, payload).subscribe({
        next: () => this.dialogRef.close(true),
        error: () => this.i18n.lang(),
      });
    } else {
      this.http.post('/api/tenant/geofences', payload).subscribe({
        next: () => this.dialogRef.close(true),
        error: () => this.i18n.lang(),
      });
    }
  }
}
