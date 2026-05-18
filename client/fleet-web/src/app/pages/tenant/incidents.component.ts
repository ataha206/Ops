import { Component, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { forkJoin } from 'rxjs';
import { MatTableModule } from '@angular/material/table';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { Driver, Incident, Person, Vehicle } from '../../models';
import { IncidentFormDialogComponent } from '../../dialogs/incident-form-dialog.component';
import { AuthService } from '../../core/auth.service';
import { I18nService } from '../../core/i18n.service';
import { TranslatePipe } from '../../core/translate.pipe';
import { LocalDatePipe } from '../../core/local-date.pipe';

@Component({
  selector: 'app-incidents',
  standalone: true,
  imports: [LocalDatePipe, MatCardModule, MatTableModule, MatButtonModule, TranslatePipe],
  template: `
    <mat-card>
      <mat-card-title class="page-toolbar">
        <span>{{ 'incidents.title' | t }}</span>
        @if (auth.isTenantAdmin()) {
          <button mat-raised-button color="primary" type="button" (click)="openForm()">
            {{ 'common.add' | t }}
          </button>
        }
      </mat-card-title>
      <mat-card-content>
        <table mat-table [dataSource]="rows()" class="table">
          <ng-container matColumnDef="when">
            <th mat-header-cell *matHeaderCellDef>{{ 'common.when' | t }}</th>
            <td mat-cell *matCellDef="let i">{{ i.occurredAtUtc | localDate: 'short' }}</td>
          </ng-container>
          <ng-container matColumnDef="title">
            <th mat-header-cell *matHeaderCellDef>{{ 'common.title' | t }}</th>
            <td mat-cell *matCellDef="let i">{{ i.title }}</td>
          </ng-container>
          <ng-container matColumnDef="severity">
            <th mat-header-cell *matHeaderCellDef>{{ 'incidents.severity' | t }}</th>
            <td mat-cell *matCellDef="let i">{{ severityLabel(i.severity) }}</td>
          </ng-container>
          <ng-container matColumnDef="actions">
            <th mat-header-cell *matHeaderCellDef></th>
            <td mat-cell *matCellDef="let i">
              @if (auth.isTenantAdmin()) {
                <button mat-button type="button" (click)="openForm(i)">{{ 'common.edit' | t }}</button>
                <button mat-button color="warn" type="button" (click)="remove(i.id)">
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
export class IncidentsComponent {
  private readonly http = inject(HttpClient);
  private readonly dialog = inject(MatDialog);
  private readonly i18n = inject(I18nService);
  readonly auth = inject(AuthService);

  readonly cols = ['when', 'title', 'severity', 'actions'];
  readonly rows = signal<Incident[]>([]);
  readonly vehicles = signal<Vehicle[]>([]);
  readonly drivers = signal<Driver[]>([]);
  readonly persons = signal<Person[]>([]);

  constructor() {
    this.reload();
  }

  severityLabel(v: number): string {
    this.i18n.lang();
    return this.i18n.t('incidentSeverity.' + v);
  }

  reload(): void {
    forkJoin({
      i: this.http.get<Incident[]>('/api/tenant/incidents'),
      v: this.http.get<Vehicle[]>('/api/tenant/vehicles'),
      d: this.http.get<Driver[]>('/api/tenant/drivers'),
      p: this.http.get<Person[]>('/api/tenant/persons'),
    }).subscribe(({ i, v, d, p }) => {
      this.rows.set(i);
      this.vehicles.set(v);
      this.drivers.set(d);
      this.persons.set(p);
    });
  }

  openForm(incident?: Incident): void {
    this.dialog
      .open(IncidentFormDialogComponent, {
        width: 'min(620px, 94vw)',
        maxHeight: '90vh',
        data: {
          incident: incident ?? null,
          vehicles: this.vehicles(),
          drivers: this.drivers(),
          persons: this.persons(),
        },
      })
      .afterClosed()
      .subscribe((saved) => {
        if (saved) this.reload();
      });
  }

  remove(id: string): void {
    if (!confirm(this.i18n.t('confirm.deleteIncident'))) return;
    this.http.delete(`/api/tenant/incidents/${id}`).subscribe(() => this.reload());
  }
}
