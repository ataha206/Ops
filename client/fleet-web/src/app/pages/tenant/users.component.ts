import { Component, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { MatTableModule } from '@angular/material/table';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { TenantUser } from '../../models';
import { UserInviteDialogComponent } from '../../dialogs/user-invite-dialog.component';
import { I18nService } from '../../core/i18n.service';
import { TranslatePipe } from '../../core/translate.pipe';

@Component({
  selector: 'app-users',
  standalone: true,
  imports: [MatCardModule, MatTableModule, MatButtonModule, TranslatePipe],
  template: `
    <mat-card>
      <mat-card-title class="page-toolbar">
        <span>{{ 'users.title' | t }}</span>
        <button mat-raised-button color="primary" type="button" (click)="openInvite()">
          {{ 'common.add' | t }}
        </button>
      </mat-card-title>
      <mat-card-content>
        <table mat-table [dataSource]="rows()" class="table">
          <ng-container matColumnDef="email">
            <th mat-header-cell *matHeaderCellDef>{{ 'common.email' | t }}</th>
            <td mat-cell *matCellDef="let u">{{ u.email }}</td>
          </ng-container>
          <ng-container matColumnDef="name">
            <th mat-header-cell *matHeaderCellDef>{{ 'common.name' | t }}</th>
            <td mat-cell *matCellDef="let u">{{ u.fullName }}</td>
          </ng-container>
          <ng-container matColumnDef="roles">
            <th mat-header-cell *matHeaderCellDef>{{ 'users.roles' | t }}</th>
            <td mat-cell *matCellDef="let u">{{ u.roles.join(', ') }}</td>
          </ng-container>
          <ng-container matColumnDef="actions">
            <th mat-header-cell *matHeaderCellDef></th>
            <td mat-cell *matCellDef="let u">
              <button mat-button color="warn" type="button" (click)="remove(u.id)">
                {{ 'common.remove' | t }}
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
export class UsersComponent {
  private readonly http = inject(HttpClient);
  private readonly dialog = inject(MatDialog);
  private readonly i18n = inject(I18nService);

  readonly cols = ['email', 'name', 'roles', 'actions'];
  readonly rows = signal<TenantUser[]>([]);

  constructor() {
    this.refresh();
  }

  refresh(): void {
    this.http.get<TenantUser[]>('/api/tenant/users').subscribe((d) => this.rows.set(d));
  }

  openInvite(): void {
    this.dialog
      .open(UserInviteDialogComponent, {
        width: 'min(480px, 94vw)',
        maxHeight: '90vh',
      })
      .afterClosed()
      .subscribe((saved) => {
        if (saved) this.refresh();
      });
  }

  remove(id: string): void {
    if (!confirm(this.i18n.t('confirm.removeUser'))) return;
    this.http.delete(`/api/tenant/users/${id}`).subscribe(() => this.refresh());
  }
}
