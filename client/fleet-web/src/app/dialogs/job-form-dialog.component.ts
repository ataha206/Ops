import { Component, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { Driver, FleetJob, Person, Vehicle, fleetJobStatuses } from '../models';
import { TranslatePipe } from '../core/translate.pipe';

export interface JobFormDialogData {
  job: FleetJob | null;
  vehicles: Vehicle[];
  drivers: Driver[];
  persons: Person[];
}

@Component({
  selector: 'app-job-form-dialog',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    MatDialogModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    TranslatePipe,
  ],
  template: `
    <h2 mat-dialog-title>
      {{ data.job ? ('jobs.edit' | t) : ('jobs.add' | t) }}
    </h2>
    <mat-dialog-content class="scrollable">
      <form [formGroup]="form" id="job-form" (ngSubmit)="save()" class="dialog-form">
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'common.title' | t }}</mat-label>
          <input matInput formControlName="title" />
        </mat-form-field>
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'common.description' | t }}</mat-label>
          <textarea matInput rows="2" formControlName="description"></textarea>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'common.vehicle' | t }}</mat-label>
          <mat-select formControlName="vehicleId">
            <mat-option [value]="null">{{ 'common.none' | t }}</mat-option>
            @for (v of data.vehicles; track v.id) {
              <mat-option [value]="v.id">{{ v.plateNumber }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'common.driver' | t }}</mat-label>
          <mat-select formControlName="driverId">
            <mat-option [value]="null">{{ 'common.none' | t }}</mat-option>
            @for (d of data.drivers; track d.id) {
              <mat-option [value]="d.id">{{ d.firstName }} {{ d.lastName }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'jobs.assignPerson' | t }}</mat-label>
          <mat-select formControlName="personId">
            <mat-option [value]="null">{{ 'common.none' | t }}</mat-option>
            @for (p of data.persons; track p.id) {
              <mat-option [value]="p.id">{{ p.firstName }} {{ p.lastName }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'common.status' | t }}</mat-label>
          <mat-select formControlName="status">
            @for (s of statuses; track s.value) {
              <mat-option [value]="s.value">{{ ('fleetJobStatus.' + s.value) | t }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'jobs.scheduledLocal' | t }}</mat-label>
          <input matInput type="datetime-local" formControlName="scheduledAt" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'jobs.deadlineLocal' | t }}</mat-label>
          <input matInput type="datetime-local" formControlName="deadlineAt" />
        </mat-form-field>
      </form>
    </mat-dialog-content>
    <mat-dialog-actions align="end" class="dialog-actions">
      <button mat-button type="button" mat-dialog-close>{{ 'common.cancel' | t }}</button>
      <button mat-raised-button color="primary" type="submit" form="job-form" [disabled]="form.invalid">
        {{ 'common.save' | t }}
      </button>
    </mat-dialog-actions>
  `,
  styleUrl: './form-dialog.shared.scss',
})
export class JobFormDialogComponent {
  private readonly http = inject(HttpClient);
  private readonly fb = inject(FormBuilder);
  readonly dialogRef = inject(MatDialogRef<JobFormDialogComponent, boolean>);
  readonly data = inject<JobFormDialogData>(MAT_DIALOG_DATA);

  readonly statuses = fleetJobStatuses;

  readonly form = this.fb.nonNullable.group({
    title: ['', Validators.required],
    description: [''],
    vehicleId: [null as string | null],
    driverId: [null as string | null],
    personId: [null as string | null],
    status: [0, Validators.required],
    scheduledAt: [''],
    deadlineAt: [''],
  });

  constructor() {
    const j = this.data.job;
    if (j) {
      this.form.patchValue({
        title: j.title,
        description: j.description ?? '',
        vehicleId: j.vehicleId,
        driverId: j.driverId,
        personId: j.personId,
        status: j.status,
        scheduledAt: j.scheduledAtUtc ? j.scheduledAtUtc.slice(0, 16) : '',
        deadlineAt: j.deadlineAtUtc ? j.deadlineAtUtc.slice(0, 16) : '',
      });
    } else {
      this.form.reset({ status: 0, vehicleId: null, driverId: null, personId: null });
    }
  }

  save(): void {
    if (this.form.invalid) return;
    const v = this.form.getRawValue();
    const body = {
      title: v.title,
      description: v.description || null,
      vehicleId: v.vehicleId,
      driverId: v.driverId,
      personId: v.personId,
      status: v.status,
      scheduledAtUtc: v.scheduledAt ? new Date(v.scheduledAt).toISOString() : null,
      deadlineAtUtc: v.deadlineAt ? new Date(v.deadlineAt).toISOString() : null,
    };
    const id = this.data.job?.id;
    if (id) {
      this.http.put(`/api/tenant/jobs/${id}`, body).subscribe(() => this.dialogRef.close(true));
    } else {
      this.http.post('/api/tenant/jobs', body).subscribe(() => this.dialogRef.close(true));
    }
  }
}
