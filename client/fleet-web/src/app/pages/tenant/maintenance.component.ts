import { Component, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { forkJoin } from 'rxjs';
import { MatTableModule } from '@angular/material/table';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { MaintenanceJob, Vehicle } from '../../models';
import { MaintenanceFormDialogComponent } from '../../dialogs/maintenance-form-dialog.component';
import { AuthService } from '../../core/auth.service';
import { I18nService } from '../../core/i18n.service';
import { TranslatePipe } from '../../core/translate.pipe';

@Component({
  selector: 'app-maintenance',
  standalone: true,
  imports: [MatCardModule, MatTableModule, MatButtonModule, TranslatePipe],
  template: `
    <mat-card>
      <mat-card-title class="page-toolbar">
        <span>{{ 'maint.title' | t }}</span>
        @if (auth.isTenantAdmin()) {
          <button mat-raised-button color="primary" type="button" (click)="openForm()">
            {{ 'common.add' | t }}
          </button>
        }
      </mat-card-title>
      <mat-card-content>
        <table mat-table [dataSource]="rows()" class="table">
          <ng-container matColumnDef="title">
            <th mat-header-cell *matHeaderCellDef>{{ 'common.title' | t }}</th>
            <td mat-cell *matCellDef="let m">{{ m.title }}</td>
          </ng-container>
          <ng-container matColumnDef="type">
            <th mat-header-cell *matHeaderCellDef>{{ 'maint.type' | t }}</th>
            <td mat-cell *matCellDef="let m">{{ typeLabel(m.type) }}</td>
          </ng-container>
          <ng-container matColumnDef="status">
            <th mat-header-cell *matHeaderCellDef>{{ 'common.status' | t }}</th>
            <td mat-cell *matCellDef="let m">{{ statusLabel(m.status) }}</td>
          </ng-container>
          <ng-container matColumnDef="actions">
            <th mat-header-cell *matHeaderCellDef></th>
            <td mat-cell *matCellDef="let m">
              @if (auth.isTenantAdmin()) {
                <button mat-button type="button" (click)="openForm(m)">{{ 'common.edit' | t }}</button>
                <button mat-button color="warn" type="button" (click)="remove(m.id)">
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
export class MaintenanceComponent {
  private readonly http = inject(HttpClient);
  private readonly dialog = inject(MatDialog);
  private readonly i18n = inject(I18nService);
  readonly auth = inject(AuthService);

  readonly cols = ['title', 'type', 'status', 'actions'];
  readonly rows = signal<MaintenanceJob[]>([]);
  readonly vehicles = signal<Vehicle[]>([]);

  constructor() {
    this.reload();
  }

  typeLabel(v: number): string {
    this.i18n.lang();
    return this.i18n.t('maintenanceType.' + v);
  }

  statusLabel(v: number): string {
    this.i18n.lang();
    return this.i18n.t('maintenanceStatus.' + v);
  }

  reload(): void {
    forkJoin({
      m: this.http.get<MaintenanceJob[]>('/api/tenant/maintenance'),
      v: this.http.get<Vehicle[]>('/api/tenant/vehicles'),
    }).subscribe(({ m, v }) => {
      this.rows.set(m);
      this.vehicles.set(v);
    });
  }

  openForm(job?: MaintenanceJob): void {
    this.dialog
      .open(MaintenanceFormDialogComponent, {
        width: 'min(640px, 94vw)',
        maxHeight: '90vh',
        data: { job: job ?? null, vehicles: this.vehicles() },
      })
      .afterClosed()
      .subscribe((saved) => {
        if (saved) this.reload();
      });
  }

  remove(id: string): void {
    if (!confirm(this.i18n.t('confirm.deleteMaintenance'))) return;
    this.http.delete(`/api/tenant/maintenance/${id}`).subscribe(() => this.reload());
  }
}
