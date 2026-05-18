import { Component, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpClient, HttpParams } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatTableModule } from '@angular/material/table';
import { MatDialog, MatDialogModule } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { firstValueFrom } from 'rxjs';
import { TripRow, Vehicle } from '../../models';
import { AuthService } from '../../core/auth.service';
import { I18nService } from '../../core/i18n.service';
import { TranslatePipe } from '../../core/translate.pipe';
import { TripTimelineDialogComponent } from '../../dialogs/trip-timeline-dialog.component';

@Component({
  selector: 'app-trips-report',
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
    MatDialogModule,
    MatIconModule,
    TranslatePipe,
  ],
  template: `
    <mat-card>
      <mat-card-title>{{ 'trips.title' | t }}</mat-card-title>
      <mat-card-subtitle>{{ 'trips.subtitle' | t }}</mat-card-subtitle>
      <mat-card-content class="content">
        @if (hint()) {
          <p class="hint">{{ hint() }}</p>
        }
        <div class="controls">
          <mat-form-field appearance="outline">
            <mat-label>{{ 'trips.from' | t }}</mat-label>
            <input matInput type="datetime-local" [(ngModel)]="fromLocal" name="from" />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>{{ 'trips.to' | t }}</mat-label>
            <input matInput type="datetime-local" [(ngModel)]="toLocal" name="to" />
          </mat-form-field>
          <mat-form-field appearance="outline" class="vehicles-field">
            <mat-label>{{ 'trips.vehicles' | t }}</mat-label>
            <mat-select multiple [(ngModel)]="selectedVehicleIds" name="vids">
              @for (v of vehicles(); track v.id) {
                <mat-option [value]="v.id">{{ v.plateNumber }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
          <button mat-raised-button color="primary" type="button" (click)="load()">
            {{ 'trips.load' | t }}
          </button>
          @if (auth.isTenantAdmin()) {
            <button mat-stroked-button color="primary" type="button" (click)="rebuild()">
              {{ 'trips.rebuild' | t }}
            </button>
          }
        </div>
        @if (auth.isTenantAdmin()) {
          <p class="muted">{{ 'trips.rebuildHint' | t }}</p>
        }
        <p class="muted">{{ 'trips.allVehiclesHint' | t }}</p>

        <h3 class="table-title">{{ 'trips.tableTitle' | t }}</h3>
        <table mat-table [dataSource]="rows()" class="table">
          <ng-container matColumnDef="plate">
            <th mat-header-cell *matHeaderCellDef>{{ 'vehicles.plate' | t }}</th>
            <td mat-cell *matCellDef="let r">{{ r.plateNumber }}</td>
          </ng-container>
          <ng-container matColumnDef="started">
            <th mat-header-cell *matHeaderCellDef>{{ 'trips.started' | t }}</th>
            <td mat-cell *matCellDef="let r">{{ r.startedAtUtc | date: 'short' }}</td>
          </ng-container>
          <ng-container matColumnDef="ended">
            <th mat-header-cell *matHeaderCellDef>{{ 'trips.ended' | t }}</th>
            <td mat-cell *matCellDef="let r">{{ r.endedAtUtc | date: 'short' }}</td>
          </ng-container>
          <ng-container matColumnDef="distance">
            <th mat-header-cell *matHeaderCellDef>{{ 'trips.distanceKm' | t }}</th>
            <td mat-cell *matCellDef="let r">{{ r.distanceKm | number: '1.2-3' }}</td>
          </ng-container>
          <ng-container matColumnDef="duration">
            <th mat-header-cell *matHeaderCellDef>{{ 'trips.duration' | t }}</th>
            <td mat-cell *matCellDef="let r">{{ durationLabel(r) }}</td>
          </ng-container>
          <ng-container matColumnDef="idle">
            <th mat-header-cell *matHeaderCellDef>{{ 'trips.idle' | t }}</th>
            <td mat-cell *matCellDef="let r">{{ idleLabel(r) }}</td>
          </ng-container>
          <ng-container matColumnDef="maxSpeed">
            <th mat-header-cell *matHeaderCellDef>{{ 'trips.maxSpeed' | t }}</th>
            <td mat-cell *matCellDef="let r">{{ r.maxSpeedKph ?? '—' }}</td>
          </ng-container>
          <ng-container matColumnDef="points">
            <th mat-header-cell *matHeaderCellDef>{{ 'trips.points' | t }}</th>
            <td mat-cell *matCellDef="let r">{{ r.pointCount }}</td>
          </ng-container>
          <ng-container matColumnDef="startPos">
            <th mat-header-cell *matHeaderCellDef>{{ 'trips.startPos' | t }}</th>
            <td mat-cell *matCellDef="let r">
              {{ r.startLatitude | number: '1.5-5' }}, {{ r.startLongitude | number: '1.5-5' }}
            </td>
          </ng-container>
          <ng-container matColumnDef="endPos">
            <th mat-header-cell *matHeaderCellDef>{{ 'trips.endPos' | t }}</th>
            <td mat-cell *matCellDef="let r">
              {{ r.endLatitude | number: '1.5-5' }}, {{ r.endLongitude | number: '1.5-5' }}
            </td>
          </ng-container>
          <ng-container matColumnDef="timeline">
            <th mat-header-cell *matHeaderCellDef class="col-timeline">{{ 'trips.timeline' | t }}</th>
            <td mat-cell *matCellDef="let r" class="col-timeline">
              <button
                mat-icon-button
                type="button"
                class="timeline-btn"
                (click)="openTimeline(r)"
                [attr.aria-label]="'trips.timeline' | t"
              >
                <mat-icon>timeline</mat-icon>
              </button>
            </td>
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
    .table-title {
      margin: 0.5rem 0 0;
      font-size: 1rem;
      font-weight: 600;
    }
    .table {
      width: 100%;
    }
    .col-timeline {
      width: 4.5rem;
      text-align: center;
    }
    .timeline-btn mat-icon {
      color: var(--mat-sys-primary);
    }
  `,
})
export class TripsReportComponent {
  private readonly http = inject(HttpClient);
  private readonly i18n = inject(I18nService);
  private readonly dialog = inject(MatDialog);
  readonly auth = inject(AuthService);

  readonly vehicles = signal<Vehicle[]>([]);
  readonly rows = signal<TripRow[]>([]);
  readonly hint = signal<string | null>(null);

  fromLocal = '';
  toLocal = '';
  selectedVehicleIds: string[] = [];

  readonly cols = [
    'plate',
    'started',
    'ended',
    'distance',
    'duration',
    'idle',
    'maxSpeed',
    'points',
    'startPos',
    'endPos',
    'timeline',
  ];

  constructor() {
    const to = new Date();
    const from = new Date(to.getTime() - 24 * 3600 * 1000);
    this.toLocal = this.toLocalInput(to);
    this.fromLocal = this.toLocalInput(from);
    this.http.get<Vehicle[]>('/api/tenant/vehicles').subscribe((v) => this.vehicles.set(v));
  }

  durationLabel(r: TripRow): string {
    this.i18n.lang();
    const m = Math.floor(r.durationSeconds / 60);
    if (m < 60) return `${m} ${this.i18n.t('geofencing.minutes')}`;
    const h = Math.floor(m / 60);
    const rm = m % 60;
    return `${h} ${this.i18n.t('geofencing.hours')} ${rm} ${this.i18n.t('geofencing.minutes')}`;
  }

  idleLabel(r: TripRow): string {
    this.i18n.lang();
    const sec = r.idleSeconds;
    const m = Math.floor(sec / 60);
    if (m > 0) {
      if (m < 60) return `${m} ${this.i18n.t('geofencing.minutes')}`;
      const h = Math.floor(m / 60);
      const rm = m % 60;
      return `${h} ${this.i18n.t('geofencing.hours')} ${rm} ${this.i18n.t('geofencing.minutes')}`;
    }
    return `${sec} ${this.i18n.t('trips.seconds')}`;
  }

  openTimeline(r: TripRow): void {
    this.dialog.open(TripTimelineDialogComponent, {
      width: 'min(560px, 94vw)',
      maxWidth: '96vw',
      data: { tripId: r.id },
      autoFocus: false,
    });
  }

  async load(): Promise<void> {
    this.hint.set(null);
    const from = new Date(this.fromLocal);
    const to = new Date(this.toLocal);
    if (Number.isNaN(+from) || Number.isNaN(+to) || to <= from) {
      this.hint.set(this.i18n.t('trips.badRange'));
      return;
    }
    let params = new HttpParams().set('fromUtc', from.toISOString()).set('toUtc', to.toISOString());
    if (this.selectedVehicleIds.length > 0) {
      params = params.set('vehicleIds', this.selectedVehicleIds.join(','));
    }
    try {
      const data = await firstValueFrom(this.http.get<TripRow[]>('/api/tenant/trips', { params }));
      this.rows.set(data);
    } catch {
      this.rows.set([]);
      this.hint.set(this.i18n.t('trips.loadFailed'));
    }
  }

  async rebuild(): Promise<void> {
    this.hint.set(null);
    const from = new Date(this.fromLocal);
    const to = new Date(this.toLocal);
    if (Number.isNaN(+from) || Number.isNaN(+to) || to <= from) {
      this.hint.set(this.i18n.t('trips.badRange'));
      return;
    }
    let params = new HttpParams().set('fromUtc', from.toISOString()).set('toUtc', to.toISOString());
    if (this.selectedVehicleIds.length === 1) {
      params = params.set('vehicleId', this.selectedVehicleIds[0]);
    }
    try {
      await firstValueFrom(this.http.post('/api/tenant/trips/rebuild', null, { params }));
      this.hint.set(this.i18n.t('trips.rebuildDone'));
      await this.load();
    } catch {
      this.hint.set(this.i18n.t('trips.rebuildFailed'));
    }
  }

  private toLocalInput(d: Date): string {
    return new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
  }
}
