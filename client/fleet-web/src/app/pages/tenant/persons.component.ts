import { Component, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { MatTableModule } from '@angular/material/table';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { Person } from '../../models';
import { PersonFormDialogComponent } from '../../dialogs/person-form-dialog.component';
import { AuthService } from '../../core/auth.service';
import { I18nService } from '../../core/i18n.service';
import { TranslatePipe } from '../../core/translate.pipe';

@Component({
  selector: 'app-persons',
  standalone: true,
  imports: [MatCardModule, MatTableModule, MatButtonModule, TranslatePipe],
  template: `
    <mat-card>
      <mat-card-title class="page-toolbar">
        <span>{{ 'persons.title' | t }}</span>
        @if (auth.isTenantAdmin()) {
          <button mat-raised-button color="primary" type="button" (click)="openForm()">
            {{ 'common.add' | t }}
          </button>
        }
      </mat-card-title>
      <mat-card-content>
        <p class="hint">{{ 'persons.hint' | t }}</p>
        <table mat-table [dataSource]="rows()" class="table">
          <ng-container matColumnDef="name">
            <th mat-header-cell *matHeaderCellDef>{{ 'common.name' | t }}</th>
            <td mat-cell *matCellDef="let p">{{ p.firstName }} {{ p.lastName }}</td>
          </ng-container>
          <ng-container matColumnDef="kind">
            <th mat-header-cell *matHeaderCellDef>{{ 'persons.kind' | t }}</th>
            <td mat-cell *matCellDef="let p">{{ ('personKind.' + p.kind) | t }}</td>
          </ng-container>
          <ng-container matColumnDef="active">
            <th mat-header-cell *matHeaderCellDef>{{ 'common.active' | t }}</th>
            <td mat-cell *matCellDef="let p">
              {{ p.isActive ? ('common.yes' | t) : ('common.no' | t) }}
            </td>
          </ng-container>
          <ng-container matColumnDef="actions">
            <th mat-header-cell *matHeaderCellDef></th>
            <td mat-cell *matCellDef="let p">
              @if (auth.isTenantAdmin()) {
                <button mat-button type="button" (click)="openForm(p)">{{ 'common.edit' | t }}</button>
                <button mat-button type="button" color="warn" (click)="remove(p.id)">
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
    .hint {
      opacity: 0.8;
      font-size: 0.875rem;
      margin: 0 0 1rem;
    }
  `,
})
export class PersonsComponent {
  private readonly http = inject(HttpClient);
  private readonly dialog = inject(MatDialog);
  private readonly i18n = inject(I18nService);
  readonly auth = inject(AuthService);

  readonly cols = ['name', 'kind', 'active', 'actions'];
  readonly rows = signal<Person[]>([]);

  constructor() {
    this.refresh();
  }

  refresh(): void {
    this.http.get<Person[]>('/api/tenant/persons').subscribe((d) => this.rows.set(d));
  }

  openForm(person?: Person): void {
    this.dialog
      .open(PersonFormDialogComponent, {
        width: 'min(520px, 94vw)',
        maxHeight: '90vh',
        data: { person: person ?? null },
      })
      .afterClosed()
      .subscribe((saved) => {
        if (saved) this.refresh();
      });
  }

  remove(id: string): void {
    if (!confirm(this.i18n.t('confirm.deletePerson'))) return;
    this.http.delete(`/api/tenant/persons/${id}`).subscribe(() => this.refresh());
  }
}
