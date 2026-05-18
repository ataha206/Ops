import { Component, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { MatTableModule } from '@angular/material/table';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { Geofence } from '../../models';
import { GeofenceFormDialogComponent } from '../../dialogs/geofence-form-dialog.component';
import { I18nService } from '../../core/i18n.service';
import { TranslatePipe } from '../../core/translate.pipe';

@Component({
  selector: 'app-geofences',
  standalone: true,
  imports: [MatCardModule, MatTableModule, MatButtonModule, TranslatePipe],
  template: `
    <mat-card>
      <mat-card-title class="page-toolbar">
        <span>{{ 'geofences.title' | t }}</span>
        <button mat-raised-button color="primary" type="button" (click)="openForm()">
          {{ 'geofences.add' | t }}
        </button>
      </mat-card-title>
      <mat-card-subtitle>{{ 'geofences.subtitle' | t }}</mat-card-subtitle>
      <mat-card-content>
        <table mat-table [dataSource]="items()" class="table">
          <ng-container matColumnDef="name">
            <th mat-header-cell *matHeaderCellDef>{{ 'geofences.name' | t }}</th>
            <td mat-cell *matCellDef="let g">{{ g.name }}</td>
          </ng-container>
          <ng-container matColumnDef="vertices">
            <th mat-header-cell *matHeaderCellDef>{{ 'geofences.vertices' | t }}</th>
            <td mat-cell *matCellDef="let g">{{ g.ring?.length ?? 0 }}</td>
          </ng-container>
          <ng-container matColumnDef="active">
            <th mat-header-cell *matHeaderCellDef>{{ 'common.status' | t }}</th>
            <td mat-cell *matCellDef="let g">{{ g.isActive ? ('geofences.active' | t) : ('geofences.inactive' | t) }}</td>
          </ng-container>
          <ng-container matColumnDef="actions">
            <th mat-header-cell *matHeaderCellDef></th>
            <td mat-cell *matCellDef="let g">
              <button mat-button type="button" (click)="openForm(g)">{{ 'common.edit' | t }}</button>
              <button mat-button color="warn" type="button" (click)="remove(g)">{{ 'common.delete' | t }}</button>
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
export class GeofencesComponent {
  private readonly http = inject(HttpClient);
  private readonly dialog = inject(MatDialog);
  private readonly i18n = inject(I18nService);

  readonly cols = ['name', 'vertices', 'active', 'actions'];
  readonly items = signal<Geofence[]>([]);

  constructor() {
    this.reload();
  }

  reload(): void {
    this.http.get<Geofence[]>('/api/tenant/geofences').subscribe((g) => this.items.set(g));
  }

  openForm(geofence?: Geofence): void {
    this.dialog
      .open(GeofenceFormDialogComponent, {
        width: 'min(840px, 96vw)',
        maxHeight: '92vh',
        autoFocus: 'first-tabbable',
        data: { geofence: geofence ?? null },
      })
      .afterClosed()
      .subscribe((saved) => {
        if (saved) this.reload();
      });
  }

  remove(g: Geofence): void {
    if (!confirm(this.i18n.t('confirm.deleteGeofence'))) return;
    this.http.delete(`/api/tenant/geofences/${g.id}`).subscribe(() => this.reload());
  }
}
