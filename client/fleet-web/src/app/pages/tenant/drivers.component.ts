import { Component, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { DecimalPipe } from '@angular/common';
import { MatTableModule } from '@angular/material/table';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { Driver } from '../../models';
import { DriverFormDialogComponent } from '../../dialogs/driver-form-dialog.component';
import { AuthService } from '../../core/auth.service';
import { I18nService } from '../../core/i18n.service';
import { TranslatePipe } from '../../core/translate.pipe';

@Component({
  selector: 'app-drivers',
  standalone: true,
  imports: [MatCardModule, MatTableModule, MatButtonModule, TranslatePipe, DecimalPipe],
  template: `
    <mat-card>
      <mat-card-title class="page-toolbar">
        <span>{{ 'drivers.title' | t }}</span>
        @if (auth.isTenantAdmin()) {
          <button mat-raised-button color="primary" type="button" (click)="openForm()">
            {{ 'common.add' | t }}
          </button>
        }
      </mat-card-title>
      <mat-card-content>
        <table mat-table [dataSource]="rows()" class="table">
          <ng-container matColumnDef="name">
            <th mat-header-cell *matHeaderCellDef>{{ 'common.name' | t }}</th>
            <td mat-cell *matCellDef="let d">{{ d.firstName }} {{ d.lastName }}</td>
          </ng-container>
          <ng-container matColumnDef="license">
            <th mat-header-cell *matHeaderCellDef>{{ 'drivers.license' | t }}</th>
            <td mat-cell *matCellDef="let d">{{ d.licenseNumber }}</td>
          </ng-container>
          <ng-container matColumnDef="metrics">
            <th mat-header-cell *matHeaderCellDef>{{ 'drivers.metricsColumn' | t }}</th>
            <td mat-cell *matCellDef="let d">
              {{ d.safetyScore != null ? (d.safetyScore | number : '1.0-1') : '—' }} · ★{{
                d.starRating != null ? (d.starRating | number : '1.1-1') : '—'
              }}
              · {{ d.violationCount }}
            </td>
          </ng-container>
          <ng-container matColumnDef="active">
            <th mat-header-cell *matHeaderCellDef>{{ 'common.active' | t }}</th>
            <td mat-cell *matCellDef="let d">
              {{ d.isActive ? ('common.yes' | t) : ('common.no' | t) }}
            </td>
          </ng-container>
          <ng-container matColumnDef="actions">
            <th mat-header-cell *matHeaderCellDef></th>
            <td mat-cell *matCellDef="let d">
              @if (auth.isTenantAdmin()) {
                <button mat-button type="button" (click)="openForm(d)">{{ 'common.edit' | t }}</button>
                <button mat-button type="button" color="warn" (click)="remove(d.id)">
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
export class DriversComponent {
  private readonly http = inject(HttpClient);
  private readonly dialog = inject(MatDialog);
  private readonly i18n = inject(I18nService);
  readonly auth = inject(AuthService);

  readonly cols = ['name', 'license', 'metrics', 'active', 'actions'];
  readonly rows = signal<Driver[]>([]);

  constructor() {
    this.refresh();
  }

  refresh(): void {
    this.http.get<Driver[]>('/api/tenant/drivers').subscribe((d) => this.rows.set(d));
  }

  openForm(driver?: Driver): void {
    this.dialog
      .open(DriverFormDialogComponent, {
        width: 'min(560px, 94vw)',
        maxHeight: '90vh',
        data: { driver: driver ?? null },
      })
      .afterClosed()
      .subscribe((saved) => {
        if (saved) this.refresh();
      });
  }

  remove(id: string): void {
    if (!confirm(this.i18n.t('confirm.deleteDriver'))) return;
    this.http.delete(`/api/tenant/drivers/${id}`).subscribe(() => this.refresh());
  }
}
