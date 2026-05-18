import { Component, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { Driver, Incident, Person, Vehicle, incidentSeverities } from '../models';
import { TranslatePipe } from '../core/translate.pipe';

export interface IncidentFormDialogData {
  incident: Incident | null;
  vehicles: Vehicle[];
  drivers: Driver[];
  persons: Person[];
}

@Component({
  selector: 'app-incident-form-dialog',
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
      {{ data.incident ? ('incidents.edit' | t) : ('incidents.add' | t) }}
    </h2>
    <mat-dialog-content class="scrollable">
      <form [formGroup]="form" id="incident-form" (ngSubmit)="save()" class="dialog-form">
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'common.title' | t }}</mat-label>
          <input matInput formControlName="title" />
        </mat-form-field>
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'common.description' | t }}</mat-label>
          <textarea matInput rows="2" formControlName="description"></textarea>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'incidents.severity' | t }}</mat-label>
          <mat-select formControlName="severity">
            @for (s of severities; track s.value) {
              <mat-option [value]="s.value">{{ ('incidentSeverity.' + s.value) | t }}</mat-option>
            }
          </mat-select>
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
          <mat-label>{{ 'incidents.fieldPerson' | t }}</mat-label>
          <mat-select formControlName="personId">
            <mat-option [value]="null">{{ 'common.none' | t }}</mat-option>
            @for (p of data.persons; track p.id) {
              <mat-option [value]="p.id">{{ p.firstName }} {{ p.lastName }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'incidents.occurredAt' | t }}</mat-label>
          <input matInput type="datetime-local" formControlName="occurredAt" />
        </mat-form-field>
      </form>
    </mat-dialog-content>
    <mat-dialog-actions align="end" class="dialog-actions">
      <button mat-button type="button" mat-dialog-close>{{ 'common.cancel' | t }}</button>
      <button mat-raised-button color="primary" type="submit" form="incident-form" [disabled]="form.invalid">
        {{ 'common.save' | t }}
      </button>
    </mat-dialog-actions>
  `,
  styleUrl: './form-dialog.shared.scss',
})
export class IncidentFormDialogComponent {
  private readonly http = inject(HttpClient);
  private readonly fb = inject(FormBuilder);
  readonly dialogRef = inject(MatDialogRef<IncidentFormDialogComponent, boolean>);
  readonly data = inject<IncidentFormDialogData>(MAT_DIALOG_DATA);

  readonly severities = incidentSeverities;

  readonly form = this.fb.nonNullable.group({
    title: ['', Validators.required],
    description: [''],
    severity: [1, Validators.required],
    vehicleId: [null as string | null],
    driverId: [null as string | null],
    personId: [null as string | null],
    occurredAt: ['', Validators.required],
  });

  constructor() {
    const x = this.data.incident;
    if (x) {
      this.form.patchValue({
        title: x.title,
        description: x.description ?? '',
        severity: x.severity,
        vehicleId: x.vehicleId,
        driverId: x.driverId,
        personId: x.personId,
        occurredAt: x.occurredAtUtc.slice(0, 16),
      });
    } else {
      const now = new Date();
      const local = new Date(now.getTime() - now.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
      this.form.reset({ severity: 1, vehicleId: null, driverId: null, personId: null, occurredAt: local });
    }
  }

  save(): void {
    if (this.form.invalid) return;
    const v = this.form.getRawValue();
    const body = {
      title: v.title,
      description: v.description || null,
      severity: v.severity,
      vehicleId: v.vehicleId,
      driverId: v.driverId,
      personId: v.personId,
      occurredAtUtc: new Date(v.occurredAt).toISOString(),
    };
    const id = this.data.incident?.id;
    if (id) {
      this.http.put(`/api/tenant/incidents/${id}`, body).subscribe(() => this.dialogRef.close(true));
    } else {
      this.http.post('/api/tenant/incidents', body).subscribe(() => this.dialogRef.close(true));
    }
  }
}
