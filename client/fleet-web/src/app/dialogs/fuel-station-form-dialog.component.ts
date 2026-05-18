import { Component, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { HttpClient } from '@angular/common/http';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { FuelStationRow } from '../models';
import { TranslatePipe } from '../core/translate.pipe';

export interface FuelStationFormDialogData {
  station: FuelStationRow | null;
}

@Component({
  selector: 'app-fuel-station-form-dialog',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    MatDialogModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatCheckboxModule,
    TranslatePipe,
  ],
  template: `
    <h2 mat-dialog-title>{{ data.station ? ('fuel.stationEdit' | t) : ('fuel.stationAdd' | t) }}</h2>
    <mat-dialog-content class="scrollable">
      <form [formGroup]="form" id="fs-form" (ngSubmit)="save()" class="dialog-form">
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'fuel.stationName' | t }}</mat-label>
          <input matInput formControlName="name" />
        </mat-form-field>
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'fuel.stationAddress' | t }}</mat-label>
          <input matInput formControlName="address" />
        </mat-form-field>
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'maint.notes' | t }}</mat-label>
          <textarea matInput rows="2" formControlName="notes"></textarea>
        </mat-form-field>
        <mat-checkbox formControlName="isActive">{{ 'fuel.stationActive' | t }}</mat-checkbox>
      </form>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" mat-dialog-close>{{ 'common.cancel' | t }}</button>
      <button mat-raised-button color="primary" type="submit" form="fs-form" [disabled]="form.invalid">
        {{ 'common.save' | t }}
      </button>
    </mat-dialog-actions>
  `,
  styleUrl: './form-dialog.shared.scss',
})
export class FuelStationFormDialogComponent {
  private readonly http = inject(HttpClient);
  private readonly fb = inject(FormBuilder);
  readonly dialogRef = inject(MatDialogRef<FuelStationFormDialogComponent, boolean>);
  readonly data = inject<FuelStationFormDialogData>(MAT_DIALOG_DATA);

  readonly form = this.fb.nonNullable.group({
    name: ['', Validators.required],
    address: [''],
    notes: [''],
    isActive: [true],
  });

  constructor() {
    const s = this.data.station;
    if (s) {
      this.form.patchValue({
        name: s.name,
        address: s.address ?? '',
        notes: s.notes ?? '',
        isActive: s.isActive,
      });
    }
  }

  save(): void {
    if (this.form.invalid) return;
    const v = this.form.getRawValue();
    const body = {
      name: v.name,
      address: v.address || null,
      notes: v.notes || null,
      isActive: v.isActive,
    };
    const id = this.data.station?.id;
    if (id) {
      this.http.put(`/api/tenant/fuel-stations/${id}`, body).subscribe(() => this.dialogRef.close(true));
    } else {
      this.http.post('/api/tenant/fuel-stations', body).subscribe(() => this.dialogRef.close(true));
    }
  }
}
