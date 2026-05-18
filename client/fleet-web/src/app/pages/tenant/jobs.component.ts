import { Component, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { forkJoin } from 'rxjs';
import { MatTableModule } from '@angular/material/table';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { Driver, FleetJob, Person, Vehicle } from '../../models';
import { JobFormDialogComponent } from '../../dialogs/job-form-dialog.component';
import { JobTimelineDialogComponent } from '../../dialogs/job-timeline-dialog.component';
import { AuthService } from '../../core/auth.service';
import { I18nService } from '../../core/i18n.service';
import { TranslatePipe } from '../../core/translate.pipe';

@Component({
  selector: 'app-jobs',
  standalone: true,
  imports: [MatCardModule, MatTableModule, MatButtonModule, TranslatePipe, DatePipe],
  template: `
    <mat-card>
      <mat-card-title class="page-toolbar">
        <span>{{ 'jobs.title' | t }}</span>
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
            <td mat-cell *matCellDef="let j">{{ j.title }}</td>
          </ng-container>
          <ng-container matColumnDef="status">
            <th mat-header-cell *matHeaderCellDef>{{ 'common.status' | t }}</th>
            <td mat-cell *matCellDef="let j">{{ statusLabel(j.status) }}</td>
          </ng-container>
          <ng-container matColumnDef="deadline">
            <th mat-header-cell *matHeaderCellDef>{{ 'jobs.deadlineLocal' | t }}</th>
            <td mat-cell *matCellDef="let j">
              {{ j.deadlineAtUtc ? (j.deadlineAtUtc | date : 'short') : '—' }}
            </td>
          </ng-container>
          <ng-container matColumnDef="timeline">
            <th mat-header-cell *matHeaderCellDef>{{ 'jobs.timeline' | t }}</th>
            <td mat-cell *matCellDef="let j">
              <button mat-button type="button" (click)="openTimeline(j)">
                {{ 'jobs.timelineButton' | t }}
              </button>
            </td>
          </ng-container>
          <ng-container matColumnDef="actions">
            <th mat-header-cell *matHeaderCellDef></th>
            <td mat-cell *matCellDef="let j">
              @if (auth.isTenantAdmin()) {
                <button mat-button type="button" (click)="openForm(j)">{{ 'common.edit' | t }}</button>
                <button mat-button color="warn" type="button" (click)="remove(j.id)">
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
export class JobsComponent {
  private readonly http = inject(HttpClient);
  private readonly dialog = inject(MatDialog);
  private readonly i18n = inject(I18nService);
  readonly auth = inject(AuthService);

  readonly cols = ['title', 'status', 'deadline', 'timeline', 'actions'];
  readonly rows = signal<FleetJob[]>([]);
  readonly vehicles = signal<Vehicle[]>([]);
  readonly drivers = signal<Driver[]>([]);
  readonly persons = signal<Person[]>([]);

  constructor() {
    this.reload();
  }

  statusLabel(v: number): string {
    this.i18n.lang();
    return this.i18n.t('fleetJobStatus.' + v);
  }

  reload(): void {
    forkJoin({
      j: this.http.get<FleetJob[]>('/api/tenant/jobs'),
      v: this.http.get<Vehicle[]>('/api/tenant/vehicles'),
      d: this.http.get<Driver[]>('/api/tenant/drivers'),
      p: this.http.get<Person[]>('/api/tenant/persons'),
    }).subscribe(({ j, v, d, p }) => {
      this.rows.set(j);
      this.vehicles.set(v);
      this.drivers.set(d);
      this.persons.set(p);
    });
  }

  openTimeline(job: FleetJob): void {
    this.dialog.open(JobTimelineDialogComponent, {
      width: 'min(560px, 94vw)',
      maxHeight: '90vh',
      data: { job },
    });
  }

  openForm(job?: FleetJob): void {
    this.dialog
      .open(JobFormDialogComponent, {
        width: 'min(640px, 94vw)',
        maxHeight: '90vh',
        data: { job: job ?? null, vehicles: this.vehicles(), drivers: this.drivers(), persons: this.persons() },
      })
      .afterClosed()
      .subscribe((saved) => {
        if (saved) this.reload();
      });
  }

  remove(id: string): void {
    if (!confirm(this.i18n.t('confirm.deleteJob'))) return;
    this.http.delete(`/api/tenant/jobs/${id}`).subscribe(() => this.reload());
  }
}
