import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { MAT_DIALOG_DATA, MatDialogModule } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { TripTimelineItem, TripTimelineResponse } from '../models';
import { TranslatePipe } from '../core/translate.pipe';
import { I18nService } from '../core/i18n.service';
import { firstValueFrom } from 'rxjs';

export interface TripTimelineDialogData {
  tripId: string;
}

@Component({
  selector: 'app-trip-timeline-dialog',
  standalone: true,
  imports: [
    MatDialogModule,
    MatButtonModule,
    MatIconModule,
    MatProgressSpinnerModule,
    TranslatePipe,
    DatePipe,
    DecimalPipe,
  ],
  template: `
    <div class="dialog-head">
      <div>
        <h2 mat-dialog-title class="title">{{ 'tripsTimeline.title' | t }}</h2>
        @if (data(); as d) {
          <p class="sub">{{ d.trip.plateNumber }} · {{ d.trip.startedAtUtc | date: 'medium' }} – {{ d.trip.endedAtUtc | date: 'medium' }}</p>
        }
      </div>
      <button mat-icon-button type="button" mat-dialog-close [attr.aria-label]="'common.cancel' | t">
        <mat-icon>close</mat-icon>
      </button>
    </div>

    <mat-dialog-content class="body">
      @if (loading()) {
        <div class="loading">
          <mat-spinner diameter="40" />
        </div>
      } @else {
        @if (error()) {
          <p class="err">{{ error() }}</p>
        } @else {
          @if (data(); as d) {
            <section class="summary">
              <div class="stat">
                <span class="stat-label">{{ 'tripsTimeline.summary.distance' | t }}</span>
                <span class="stat-value">{{ d.trip.distanceKm | number: '1.2-3' }} km</span>
              </div>
              <div class="stat">
                <span class="stat-label">{{ 'tripsTimeline.summary.duration' | t }}</span>
                <span class="stat-value">{{ formatDur(d.trip.durationSeconds) }}</span>
              </div>
              <div class="stat">
                <span class="stat-label">{{ 'tripsTimeline.summary.idle' | t }}</span>
                <span class="stat-value">{{ formatDur(d.trip.idleSeconds) }}</span>
              </div>
              <div class="stat">
                <span class="stat-label">{{ 'tripsTimeline.summary.points' | t }}</span>
                <span class="stat-value">{{ d.trip.pointCount }}</span>
              </div>
              @if (d.trip.maxSpeedKph != null) {
                <div class="stat">
                  <span class="stat-label">{{ 'tripsTimeline.summary.maxSpeed' | t }}</span>
                  <span class="stat-value">{{ d.trip.maxSpeedKph }} km/h</span>
                </div>
              }
            </section>

            <div class="timeline">
              @for (item of d.items; track trackItem(item, $index); let i = $index) {
                <div class="tl-row" [class]="'kind-' + item.kind">
                  <div class="tl-rail">
                    @if (i < d.items.length - 1) {
                      <span class="tl-line"></span>
                    }
                    <span class="tl-dot">
                      <mat-icon class="tl-icon">{{ iconFor(item.kind) }}</mat-icon>
                    </span>
                  </div>
                  <article class="tl-card">
                    <header class="tl-card-head">
                      <span class="tl-time">{{ item.atUtc | date: 'HH:mm:ss' }}</span>
                      @if (item.endUtc) {
                        <span class="tl-end">→ {{ item.endUtc | date: 'HH:mm:ss' }}</span>
                      }
                    </header>
                    <h3 class="tl-title">{{ item.title }}</h3>
                    @if (item.subtitle) {
                      <p class="tl-sub">{{ item.subtitle }}</p>
                    }
                    @if (item.durationSeconds != null && item.kind !== 'driving') {
                      <p class="tl-meta">{{ 'tripsTimeline.duration' | t }}: {{ formatDur(item.durationSeconds) }}</p>
                    }
                    @if (item.detail) {
                      <p class="tl-detail">{{ item.detail }}</p>
                    }
                    @if (item.latitude != null && item.longitude != null) {
                      <p class="tl-coords">{{ item.latitude | number: '1.5-5' }}, {{ item.longitude | number: '1.5-5' }}</p>
                    }
                  </article>
                </div>
              }
            </div>
          }
        }
      }
    </mat-dialog-content>

    <mat-dialog-actions align="end">
      <button mat-stroked-button mat-dialog-close type="button">{{ 'common.cancel' | t }}</button>
    </mat-dialog-actions>
  `,
  styles: `
    .dialog-head {
      display: flex;
      align-items: flex-start;
      justify-content: space-between;
      gap: 0.5rem;
      padding-right: 0.25rem;
    }
    .title {
      margin: 0;
      font-size: 1.25rem;
      font-weight: 600;
      letter-spacing: 0.01em;
    }
    .sub {
      margin: 0.25rem 0 0;
      font-size: 0.85rem;
      opacity: 0.85;
    }
    .body {
      min-height: 200px;
      max-height: min(78vh, 720px);
    }
    .loading {
      display: flex;
      justify-content: center;
      padding: 2rem;
    }
    .err {
      color: var(--mat-sys-error);
    }
    .summary {
      display: flex;
      flex-wrap: wrap;
      gap: 0.75rem 1.5rem;
      padding: 0.75rem 0 1.25rem;
      margin-bottom: 0.5rem;
      border-bottom: 1px solid color-mix(in srgb, var(--mat-sys-outline) 35%, transparent);
    }
    .stat {
      display: flex;
      flex-direction: column;
      gap: 0.1rem;
      min-width: 5.5rem;
    }
    .stat-label {
      font-size: 0.7rem;
      text-transform: uppercase;
      letter-spacing: 0.06em;
      opacity: 0.7;
    }
    .stat-value {
      font-weight: 600;
      font-size: 0.95rem;
    }
    .timeline {
      display: flex;
      flex-direction: column;
      padding-left: 0.25rem;
    }
    .tl-row {
      display: flex;
      gap: 0.85rem;
      position: relative;
    }
    .tl-rail {
      position: relative;
      width: 36px;
      flex-shrink: 0;
      display: flex;
      flex-direction: column;
      align-items: center;
    }
    .tl-line {
      position: absolute;
      top: 36px;
      bottom: -8px;
      width: 3px;
      border-radius: 2px;
      background: linear-gradient(180deg, color-mix(in srgb, var(--mat-sys-primary) 55%, transparent), var(--mat-sys-outline-variant));
    }
    .tl-dot {
      z-index: 1;
      width: 36px;
      height: 36px;
      border-radius: 50%;
      display: flex;
      align-items: center;
      justify-content: center;
      background: color-mix(in srgb, var(--mat-sys-surface) 88%, var(--mat-sys-primary));
      border: 2px solid color-mix(in srgb, var(--mat-sys-primary) 45%, transparent);
      box-shadow: 0 1px 4px color-mix(in srgb, var(--mat-sys-shadow) 18%, transparent);
    }
    .tl-icon {
      font-size: 20px;
      width: 20px;
      height: 20px;
      color: var(--mat-sys-primary);
    }
    .kind-stop .tl-dot {
      background: color-mix(in srgb, var(--mat-sys-surface) 80%, var(--mat-sys-tertiary));
      border-color: color-mix(in srgb, var(--mat-sys-tertiary) 50%, transparent);
    }
    .kind-stop .tl-icon {
      color: var(--mat-sys-tertiary);
    }
    .kind-idle .tl-dot {
      border-color: color-mix(in srgb, var(--mat-sys-secondary) 45%, transparent);
    }
    .kind-idle .tl-icon {
      color: var(--mat-sys-secondary);
    }
    .kind-geofence_enter .tl-dot,
    .kind-geofence_exit .tl-dot {
      border-color: color-mix(in srgb, #1976d2 45%, transparent);
    }
    .kind-alert .tl-dot,
    .kind-behavior .tl-dot {
      border-color: color-mix(in srgb, var(--mat-sys-error) 40%, transparent);
    }
    .kind-alert .tl-icon,
    .kind-behavior .tl-icon {
      color: var(--mat-sys-error);
    }
    .tl-card {
      flex: 1;
      margin-bottom: 1rem;
      padding: 0.65rem 0.85rem 0.85rem;
      border-radius: 12px;
      background: color-mix(in srgb, var(--mat-sys-surface-container) 88%, var(--mat-sys-surface));
      border: 1px solid color-mix(in srgb, var(--mat-sys-outline) 22%, transparent);
    }
    .tl-card-head {
      display: flex;
      flex-wrap: wrap;
      gap: 0.35rem 0.75rem;
      font-size: 0.8rem;
      font-variant-numeric: tabular-nums;
      opacity: 0.85;
      margin-bottom: 0.2rem;
    }
    .tl-end {
      font-weight: 500;
    }
    .tl-title {
      margin: 0;
      font-size: 0.98rem;
      font-weight: 600;
    }
    .tl-sub {
      margin: 0.15rem 0 0;
      font-size: 0.85rem;
      opacity: 0.9;
    }
    .tl-meta,
    .tl-detail,
    .tl-coords {
      margin: 0.2rem 0 0;
      font-size: 0.78rem;
      opacity: 0.8;
    }
    .tl-detail {
      font-family: ui-monospace, monospace;
    }
    .tl-coords {
      font-variant-numeric: tabular-nums;
    }
  `,
})
export class TripTimelineDialogComponent {
  readonly dialogData = inject<TripTimelineDialogData>(MAT_DIALOG_DATA);
  private readonly http = inject(HttpClient);
  private readonly i18n = inject(I18nService);

  readonly loading = signal(true);
  readonly error = signal<string | null>(null);
  readonly data = signal<TripTimelineResponse | null>(null);

  constructor() {
    void this.load();
  }

  trackItem(item: TripTimelineItem, i: number): string {
    return `${item.kind}-${item.atUtc}-${i}`;
  }

  iconFor(kind: string): string {
    switch (kind) {
      case 'start':
        return 'play_circle';
      case 'stop':
        return 'flag';
      case 'driving':
        return 'directions_car';
      case 'idle':
        return 'pause_circle';
      case 'geofence_enter':
        return 'login';
      case 'geofence_exit':
        return 'logout';
      case 'alert':
        return 'notifications_active';
      case 'behavior':
        return 'bolt';
      default:
        return 'place';
    }
  }

  formatDur(seconds: number): string {
    this.i18n.lang();
    if (seconds < 60) return `${seconds} ${this.i18n.t('trips.seconds')}`;
    const m = Math.floor(seconds / 60);
    if (m < 60) return `${m} ${this.i18n.t('geofencing.minutes')}`;
    const h = Math.floor(m / 60);
    const rm = m % 60;
    return `${h} ${this.i18n.t('geofencing.hours')} ${rm} ${this.i18n.t('geofencing.minutes')}`;
  }

  private async load(): Promise<void> {
    this.loading.set(true);
    this.error.set(null);
    try {
      const res = await firstValueFrom(
        this.http.get<TripTimelineResponse>(`/api/tenant/trips/${this.dialogData.tripId}/timeline`),
      );
      this.data.set(res);
    } catch {
      this.error.set(this.i18n.t('tripsTimeline.loadFailed'));
    } finally {
      this.loading.set(false);
    }
  }
}
