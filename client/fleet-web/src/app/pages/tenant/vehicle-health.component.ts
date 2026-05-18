import { DatePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { MatCardModule } from '@angular/material/card';
import { MatTableModule } from '@angular/material/table';
import { RouterLink } from '@angular/router';
import { VehicleHealthOverview, VehicleHealthRow, VehicleScheduledMaintenanceReminder } from '../../models';
import { I18nService } from '../../core/i18n.service';
import { TranslatePipe } from '../../core/translate.pipe';
import { firstValueFrom } from 'rxjs';

@Component({
  selector: 'app-vehicle-health',
  standalone: true,
  imports: [MatCardModule, MatTableModule, TranslatePipe, DatePipe, RouterLink],
  template: `
    <mat-card>
      <mat-card-title>{{ 'vehicleHealth.title' | t }}</mat-card-title>
      <mat-card-subtitle>{{ 'vehicleHealth.subtitle' | t }}</mat-card-subtitle>
      <mat-card-content class="stack">
        @if (error()) {
          <p class="err">{{ error() }}</p>
        }
        <h3 class="section-title">{{ 'vehicleHealth.vehicleTableTitle' | t }}</h3>
        <table mat-table [dataSource]="vehicles()" class="table">
          <ng-container matColumnDef="band">
            <th mat-header-cell *matHeaderCellDef>{{ 'vehicleHealth.band' | t }}</th>
            <td mat-cell *matCellDef="let r">
              <span class="band" [class]="'band-' + r.healthBand">{{ bandLabel(r.healthBand) }}</span>
            </td>
          </ng-container>
          <ng-container matColumnDef="plate">
            <th mat-header-cell *matHeaderCellDef>{{ 'vehicles.plate' | t }}</th>
            <td mat-cell *matCellDef="let r">{{ r.plateNumber }}</td>
          </ng-container>
          <ng-container matColumnDef="odometer">
            <th mat-header-cell *matHeaderCellDef>{{ 'vehicles.km' | t }}</th>
            <td mat-cell *matCellDef="let r">{{ r.odometerKm }}</td>
          </ng-container>
          <ng-container matColumnDef="registration">
            <th mat-header-cell *matHeaderCellDef>{{ 'vehicleHealth.registration' | t }}</th>
            <td mat-cell *matCellDef="let r">{{ dateCell(r.registrationExpiryUtc, r.registrationDaysRemaining) }}</td>
          </ng-container>
          <ng-container matColumnDef="insurance">
            <th mat-header-cell *matHeaderCellDef>{{ 'vehicleHealth.insurance' | t }}</th>
            <td mat-cell *matCellDef="let r">{{ dateCell(r.insuranceExpiryUtc, r.insuranceDaysRemaining) }}</td>
          </ng-container>
          <ng-container matColumnDef="inspection">
            <th mat-header-cell *matHeaderCellDef>{{ 'vehicleHealth.inspection' | t }}</th>
            <td mat-cell *matCellDef="let r">{{ dateCell(r.technicalInspectionExpiryUtc, r.inspectionDaysRemaining) }}</td>
          </ng-container>
          <ng-container matColumnDef="serviceKm">
            <th mat-header-cell *matHeaderCellDef>{{ 'vehicleHealth.serviceOdometer' | t }}</th>
            <td mat-cell *matCellDef="let r">{{ kmCell(r.nextMaintenanceDueOdometerKm, r.maintenanceKmRemaining) }}</td>
          </ng-container>
          <ng-container matColumnDef="oilKm">
            <th mat-header-cell *matHeaderCellDef>{{ 'vehicleHealth.oilOdometer' | t }}</th>
            <td mat-cell *matCellDef="let r">{{ oilCell(r) }}</td>
          </ng-container>
          <tr mat-header-row *matHeaderRowDef="vehicleCols"></tr>
          <tr mat-row *matRowDef="let row; columns: vehicleCols"></tr>
        </table>

        <h3 class="section-title">{{ 'vehicleHealth.scheduledJobsTitle' | t }}</h3>
        <p class="hint">{{ 'vehicleHealth.scheduledJobsHint' | t }}</p>
        <table mat-table [dataSource]="jobs()" class="table">
          <ng-container matColumnDef="when">
            <th mat-header-cell *matHeaderCellDef>{{ 'vehicleHealth.scheduledDate' | t }}</th>
            <td mat-cell *matCellDef="let j">{{ j.scheduledAtUtc | date: 'mediumDate' }}</td>
          </ng-container>
          <ng-container matColumnDef="plate">
            <th mat-header-cell *matHeaderCellDef>{{ 'vehicles.plate' | t }}</th>
            <td mat-cell *matCellDef="let j">{{ j.plateNumber }}</td>
          </ng-container>
          <ng-container matColumnDef="title">
            <th mat-header-cell *matHeaderCellDef>{{ 'maint.title' | t }}</th>
            <td mat-cell *matCellDef="let j">{{ j.title }}</td>
          </ng-container>
          <ng-container matColumnDef="type">
            <th mat-header-cell *matHeaderCellDef>{{ 'maint.type' | t }}</th>
            <td mat-cell *matCellDef="let j">{{ maintenanceTypeLabel(j.type) }}</td>
          </ng-container>
          <ng-container matColumnDef="odometer">
            <th mat-header-cell *matHeaderCellDef>{{ 'maint.odometer' | t }}</th>
            <td mat-cell *matCellDef="let j">{{ j.odometerKm ?? '—' }}</td>
          </ng-container>
          <tr mat-header-row *matHeaderRowDef="jobCols"></tr>
          <tr mat-row *matRowDef="let row; columns: jobCols"></tr>
        </table>

        <p class="footer-link">
          <a routerLink="/app/vehicles">{{ 'vehicleHealth.editVehiclesLink' | t }}</a>
          ·
          <a routerLink="/app/maintenance">{{ 'vehicleHealth.maintenanceLink' | t }}</a>
          ·
          <a routerLink="/app/documents-expiring">{{ 'vehicleHealth.expiringDocsLink' | t }}</a>
        </p>
      </mat-card-content>
    </mat-card>
  `,
  styles: `
    .stack {
      display: flex;
      flex-direction: column;
      gap: 1rem;
    }
    .section-title {
      margin: 0.5rem 0 0;
      font-size: 1.05rem;
      font-weight: 600;
    }
    .hint {
      margin: 0;
      font-size: 0.875rem;
      opacity: 0.85;
    }
    .table {
      width: 100%;
    }
    .err {
      color: var(--mat-sys-error);
      margin: 0;
    }
    .band {
      display: inline-block;
      padding: 0.12rem 0.45rem;
      border-radius: 6px;
      font-size: 0.78rem;
      font-weight: 600;
      letter-spacing: 0.02em;
    }
    .band-0 {
      background: color-mix(in srgb, var(--mat-sys-tertiary) 22%, transparent);
      color: var(--mat-sys-on-tertiary-container);
    }
    .band-1 {
      background: color-mix(in srgb, #f57c00 28%, transparent);
      color: var(--mat-sys-on-error-container);
    }
    .band-2 {
      background: color-mix(in srgb, var(--mat-sys-error) 24%, transparent);
      color: var(--mat-sys-error);
    }
    .footer-link {
      margin: 0.5rem 0 0;
      font-size: 0.9rem;
    }
    .footer-link a {
      color: var(--mat-sys-primary);
    }
  `,
})
export class VehicleHealthComponent {
  private readonly http = inject(HttpClient);
  private readonly i18n = inject(I18nService);

  readonly vehicleCols = [
    'band',
    'plate',
    'odometer',
    'registration',
    'insurance',
    'inspection',
    'serviceKm',
    'oilKm',
  ];
  readonly jobCols = ['when', 'plate', 'title', 'type', 'odometer'];

  readonly vehicles = signal<VehicleHealthRow[]>([]);
  readonly jobs = signal<VehicleScheduledMaintenanceReminder[]>([]);
  readonly error = signal<string | null>(null);

  constructor() {
    void this.load();
  }

  bandLabel(band: number): string {
    this.i18n.lang();
    return this.i18n.t('vehicleHealth.band.' + band);
  }

  maintenanceTypeLabel(type: number): string {
    this.i18n.lang();
    return this.i18n.t('maintenanceType.' + type);
  }

  dateCell(dateIso: string | null, days: number | null): string {
    if (!dateIso) return '—';
    const d = new Date(dateIso);
    const ds = d.toLocaleDateString();
    if (days == null) return ds;
    if (days < 0) return `${ds} (${this.i18n.t('vehicleHealth.daysOverdue', { days: String(Math.abs(days)) })})`;
    return `${ds} (${this.i18n.t('vehicleHealth.daysLeft', { days: String(days) })})`;
  }

  kmCell(due: number | null, remaining: number | null): string {
    if (due == null) return '—';
    if (remaining == null) return String(due);
    if (remaining < 0) {
      return `${due} (${this.i18n.t('vehicleHealth.kmOverdue', { km: String(Math.abs(remaining)) })})`;
    }
    return `${due} (−${remaining} ${this.i18n.t('vehicleHealth.km')})`;
  }

  oilCell(r: VehicleHealthRow): string {
    const kmPart = this.kmCell(r.nextOilChangeDueOdometerKm, r.oilKmRemaining);
    if (r.oilChangeIntervalKm != null) {
      return `${kmPart} · ${this.i18n.t('vehicleHealth.everyKm', { km: String(r.oilChangeIntervalKm) })}`;
    }
    return kmPart;
  }

  private async load(): Promise<void> {
    this.error.set(null);
    try {
      const o = await firstValueFrom(
        this.http.get<VehicleHealthOverview>('/api/tenant/vehicle-health/overview'),
      );
      this.vehicles.set(o.vehicles);
      this.jobs.set(o.scheduledJobs);
    } catch {
      this.error.set(this.i18n.t('vehicleHealth.loadFailed'));
    }
  }
}
