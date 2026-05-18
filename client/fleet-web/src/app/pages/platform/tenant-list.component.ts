import { Component, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { MatCardModule } from '@angular/material/card';
import { MatTableModule } from '@angular/material/table';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { TenantListItem } from '../../models';
import { TenantCreateDialogComponent } from '../../dialogs/tenant-create-dialog.component';
import { I18nService } from '../../core/i18n.service';
import { TranslatePipe } from '../../core/translate.pipe';

@Component({
  selector: 'app-tenant-list',
  standalone: true,
  imports: [MatCardModule, MatTableModule, MatButtonModule, TranslatePipe],
  template: `
    <mat-card>
      <mat-card-title class="page-toolbar">
        <span>{{ 'platform.subscribersTitle' | t }}</span>
        <button mat-raised-button color="primary" type="button" (click)="openCreate()">
          {{ 'common.add' | t }}
        </button>
      </mat-card-title>
      <mat-card-content>
        <table mat-table [dataSource]="rows()" class="table">
          <ng-container matColumnDef="name">
            <th mat-header-cell *matHeaderCellDef>{{ 'common.name' | t }}</th>
            <td mat-cell *matCellDef="let row">{{ row.name }}</td>
          </ng-container>
          <ng-container matColumnDef="slug">
            <th mat-header-cell *matHeaderCellDef>{{ 'platform.slug' | t }}</th>
            <td mat-cell *matCellDef="let row">{{ row.slug }}</td>
          </ng-container>
          <ng-container matColumnDef="plan">
            <th mat-header-cell *matHeaderCellDef>{{ 'platform.plan' | t }}</th>
            <td mat-cell *matCellDef="let row">{{ planLabel(row.subscriptionPlan) }}</td>
          </ng-container>
          <ng-container matColumnDef="active">
            <th mat-header-cell *matHeaderCellDef>{{ 'common.active' | t }}</th>
            <td mat-cell *matCellDef="let row">
              {{ row.isActive ? ('common.yes' | t) : ('common.no' | t) }}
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
export class TenantListComponent {
  private readonly http = inject(HttpClient);
  private readonly dialog = inject(MatDialog);
  private readonly i18n = inject(I18nService);

  readonly cols = ['name', 'slug', 'plan', 'active'];
  readonly rows = signal<TenantListItem[]>([]);

  constructor() {
    this.refresh();
  }

  planLabel(v: number): string {
    this.i18n.lang();
    return this.i18n.t('plan.' + v);
  }

  refresh(): void {
    this.http.get<TenantListItem[]>('/api/platform/tenants').subscribe((d) => this.rows.set(d));
  }

  openCreate(): void {
    this.dialog
      .open(TenantCreateDialogComponent, {
        width: 'min(520px, 94vw)',
        maxHeight: '90vh',
      })
      .afterClosed()
      .subscribe((created) => {
        if (created) this.refresh();
      });
  }
}
