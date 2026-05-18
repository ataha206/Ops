import { Component, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MaintenanceJob, Vehicle, maintenanceStatuses, maintenanceTypes } from '../models';
import { TranslatePipe } from '../core/translate.pipe';

export interface MaintenanceFormDialogData {
  job: MaintenanceJob | null;
  vehicles: Vehicle[];
}

@Component({
  selector: 'app-maintenance-form-dialog',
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
      {{ data.job ? ('maint.edit' | t) : ('maint.add' | t) }}
    </h2>
    <mat-dialog-content class="scrollable">
      <form [formGroup]="form" id="maint-form" (ngSubmit)="save()" class="dialog-form">
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'common.vehicle' | t }}</mat-label>
          <mat-select formControlName="vehicleId">
            @for (v of data.vehicles; track v.id) {
              <mat-option [value]="v.id">{{ v.plateNumber }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'common.title' | t }}</mat-label>
          <input matInput formControlName="title" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'maint.type' | t }}</mat-label>
          <mat-select formControlName="type">
            @for (ty of types; track ty.value) {
              <mat-option [value]="ty.value">{{ ('maintenanceType.' + ty.value) | t }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'maint.odometer' | t }}</mat-label>
          <input matInput type="number" formControlName="odometerKm" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'common.status' | t }}</mat-label>
          <mat-select formControlName="status">
            @for (s of statuses; track s.value) {
              <mat-option [value]="s.value">{{ ('maintenanceStatus.' + s.value) | t }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'maint.scheduledLocal' | t }}</mat-label>
          <input matInput type="datetime-local" formControlName="scheduledAt" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'maint.completedLocal' | t }}</mat-label>
          <input matInput type="datetime-local" formControlName="completedAt" />
        </mat-form-field>
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'maint.notes' | t }}</mat-label>
          <textarea matInput rows="2" formControlName="notes"></textarea>
        </mat-form-field>
      </form>
    </mat-dialog-content>
    <mat-dialog-actions align="end" class="dialog-actions">
      <button mat-button type="button" mat-dialog-close>{{ 'common.cancel' | t }}</button>
      <button mat-raised-button color="primary" type="submit" form="maint-form" [disabled]="form.invalid">
        {{ 'common.save' | t }}
      </button>
    </mat-dialog-actions>
  `,
  styleUrl: './form-dialog.shared.scss',
})
export class MaintenanceFormDialogComponent {
  private readonly http = inject(HttpClient);
  private readonly fb = inject(FormBuilder);
  readonly dialogRef = inject(MatDialogRef<MaintenanceFormDialogComponent, boolean>);
  readonly data = inject<MaintenanceFormDialogData>(MAT_DIALOG_DATA);

  readonly types = maintenanceTypes;
  readonly statuses = maintenanceStatuses;

  readonly form = this.fb.nonNullable.group({
    vehicleId: ['', Validators.required],
    title: ['', Validators.required],
    type: [0, Validators.required],
    odometerKm: [null as number | null],
    status: [0, Validators.required],
    scheduledAt: [''],
    completedAt: [''],
    notes: [''],
  });

  constructor() {
    const x = this.data.job;
    if (x) {
      this.form.patchValue({
        vehicleId: x.vehicleId,
        title: x.title,
        type: x.type,
        odometerKm: x.odometerKm,
        status: x.status,
        scheduledAt: x.scheduledAtUtc ? x.scheduledAtUtc.slice(0, 16) : '',
        completedAt: x.completedAtUtc ? x.completedAtUtc.slice(0, 16) : '',
        notes: x.notes ?? '',
      });
    } else {
      this.form.reset({ type: 0, status: 0, vehicleId: '' });
    }
  }

  save(): void {
    if (this.form.invalid) return;
    const v = this.form.getRawValue();
    const body = {
      vehicleId: v.vehicleId,
      title: v.title,
      type: v.type,
      odometerKm: v.odometerKm,
      status: v.status,
      scheduledAtUtc: v.scheduledAt ? new Date(v.scheduledAt).toISOString() : null,
      completedAtUtc: v.completedAt ? new Date(v.completedAt).toISOString() : null,
      notes: v.notes || null,
    };
    const id = this.data.job?.id;
    if (id) {
      this.http.put(`/api/tenant/maintenance/${id}`, body).subscribe(() => this.dialogRef.close(true));
    } else {
      this.http.post('/api/tenant/maintenance', body).subscribe(() => this.dialogRef.close(true));
    }
  }
}
