import { Component, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { forkJoin } from 'rxjs';
import { MatTableModule } from '@angular/material/table';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { Driver, Vehicle } from '../../models';
import { VehicleFormDialogComponent } from '../../dialogs/vehicle-form-dialog.component';
import { AuthService } from '../../core/auth.service';
import { I18nService } from '../../core/i18n.service';
import { TranslatePipe } from '../../core/translate.pipe';

@Component({
  selector: 'app-vehicles',
  standalone: true,
  imports: [MatCardModule, MatTableModule, MatButtonModule, TranslatePipe],
  template: `
    <mat-card>
      <mat-card-title class="page-toolbar">
        <span>{{ 'vehicles.title' | t }}</span>
        @if (auth.isTenantAdmin()) {
          <button mat-raised-button color="primary" type="button" (click)="openForm()">
            {{ 'common.add' | t }}
          </button>
        }
      </mat-card-title>
      <mat-card-content>
        <table mat-table [dataSource]="vehicles()" class="table">
          <ng-container matColumnDef="plate">
            <th mat-header-cell *matHeaderCellDef>{{ 'vehicles.plate' | t }}</th>
            <td mat-cell *matCellDef="let v">{{ v.plateNumber }}</td>
          </ng-container>
          <ng-container matColumnDef="telematicsImei">
            <th mat-header-cell *matHeaderCellDef>{{ 'vehicles.telematicsImei' | t }}</th>
            <td mat-cell *matCellDef="let v">{{ v.telematicsImei || '—' }}</td>
          </ng-container>
          <ng-container matColumnDef="model">
            <th mat-header-cell *matHeaderCellDef>{{ 'vehicles.model' | t }}</th>
            <td mat-cell *matCellDef="let v">{{ v.make }} {{ v.model }}</td>
          </ng-container>
          <ng-container matColumnDef="fuel">
            <th mat-header-cell *matHeaderCellDef>{{ 'vehicles.fuel' | t }}</th>
            <td mat-cell *matCellDef="let v">{{ fuelLabel(v.fuelType ?? 0) }}</td>
          </ng-container>
          <ng-container matColumnDef="status">
            <th mat-header-cell *matHeaderCellDef>{{ 'common.status' | t }}</th>
            <td mat-cell *matCellDef="let v">{{ statusLabel(v.status) }}</td>
          </ng-container>
          <ng-container matColumnDef="live">
            <th mat-header-cell *matHeaderCellDef>{{ 'fleetMap.liveState' | t }}</th>
            <td mat-cell *matCellDef="let v">{{ liveLabel(v.liveState) }}</td>
          </ng-container>
          <ng-container matColumnDef="odometer">
            <th mat-header-cell *matHeaderCellDef>{{ 'vehicles.km' | t }}</th>
            <td mat-cell *matCellDef="let v">{{ v.odometerKm }}</td>
          </ng-container>
          <ng-container matColumnDef="actions">
            <th mat-header-cell *matHeaderCellDef></th>
            <td mat-cell *matCellDef="let v">
              @if (auth.isTenantAdmin()) {
                <button mat-button type="button" (click)="openForm(v)">{{ 'common.edit' | t }}</button>
                <button mat-button color="warn" type="button" (click)="remove(v.id)">
                  {{ 'common.delete' | t }}
                </button>
              }
            </td>
          </ng-container>
          <tr mat-header-row *matHeaderRowDef="cols"></tr>
          <tr mat-row *matRowDef="let row; columns: cols"></tr>
        </table>
      </mat-card-content>
    </mat-card>
  `,
  styles: `
    .page-toolbar {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: 0.75rem;
    }
    .table {
      width: 100%;
    }
  `,
})
export class VehiclesComponent {
  private readonly http = inject(HttpClient);
  private readonly dialog = inject(MatDialog);
  private readonly i18n = inject(I18nService);
  readonly auth = inject(AuthService);

  readonly cols = ['plate', 'telematicsImei', 'model', 'fuel', 'status', 'live', 'odometer', 'actions'];
  readonly vehicles = signal<Vehicle[]>([]);
  readonly drivers = signal<Driver[]>([]);

  constructor() {
    this.reload();
  }

  statusLabel(v: number): string {
    this.i18n.lang();
    return this.i18n.t('vehicleStatus.' + v);
  }

  fuelLabel(v: number): string {
    this.i18n.lang();
    return this.i18n.t('fuelType.' + v);
  }

  liveLabel(v: number): string {
    this.i18n.lang();
    return this.i18n.t('vehicleLiveState.' + v);
  }

  reload(): void {
    forkJoin({
      v: this.http.get<Vehicle[]>('/api/tenant/vehicles'),
      d: this.http.get<Driver[]>('/api/tenant/drivers'),
    }).subscribe(({ v, d }) => {
      this.vehicles.set(v);
      this.drivers.set(d);
    });
  }

  openForm(vehicle?: Vehicle): void {
    this.dialog
      .open(VehicleFormDialogComponent, {
        width: 'min(960px, 96vw)',
        maxHeight: '92vh',
        autoFocus: 'first-tabbable',
        data: { vehicle: vehicle ?? null, drivers: this.drivers() },
      })
      .afterClosed()
      .subscribe((saved) => {
        if (saved) this.reload();
      });
  }

  remove(id: string): void {
    if (!confirm(this.i18n.t('confirm.deleteVehicle'))) return;
    this.http.delete(`/api/tenant/vehicles/${id}`).subscribe(() => this.reload());
  }
}
