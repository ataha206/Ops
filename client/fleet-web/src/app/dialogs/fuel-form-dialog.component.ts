import { Component, inject } from '@angular/core';

import { HttpClient } from '@angular/common/http';

import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';

import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';

import { MatButtonModule } from '@angular/material/button';

import { MatFormFieldModule } from '@angular/material/form-field';

import { MatInputModule } from '@angular/material/input';

import { MatSelectModule } from '@angular/material/select';

import { FuelInvoiceRow, FuelLog, FuelStationRow, Vehicle } from '../models';

import { TranslatePipe } from '../core/translate.pipe';



export interface FuelFormDialogData {

  log: FuelLog | null;

  vehicles: Vehicle[];

  stations: FuelStationRow[];

  invoices: FuelInvoiceRow[];

}



@Component({

  selector: 'app-fuel-form-dialog',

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

      {{ data.log ? ('fuel.edit' | t) : ('fuel.add' | t) }}

    </h2>

    <mat-dialog-content class="scrollable">

      <form [formGroup]="form" id="fuel-form" (ngSubmit)="save()" class="dialog-form">

        <mat-form-field appearance="outline" class="full-row">

          <mat-label>{{ 'common.vehicle' | t }}</mat-label>

          <mat-select formControlName="vehicleId">

            @for (v of data.vehicles; track v.id) {

              <mat-option [value]="v.id">{{ v.plateNumber }}</mat-option>

            }

          </mat-select>

        </mat-form-field>

        <mat-form-field appearance="outline">

          <mat-label>{{ 'fuel.liters' | t }}</mat-label>

          <input matInput type="number" step="0.01" formControlName="liters" />

        </mat-form-field>

        <mat-form-field appearance="outline">

          <mat-label>{{ 'fuel.cost' | t }}</mat-label>

          <input matInput type="number" step="0.01" formControlName="cost" />

        </mat-form-field>

        <mat-form-field appearance="outline">

          <mat-label>{{ 'maint.odometer' | t }}</mat-label>

          <input matInput type="number" formControlName="odometerKm" />

        </mat-form-field>

        <mat-form-field appearance="outline">

          <mat-label>{{ 'fuel.filledAt' | t }}</mat-label>

          <input matInput type="datetime-local" formControlName="filledAt" />

        </mat-form-field>

        <mat-form-field appearance="outline" class="full-row">

          <mat-label>{{ 'fuel.stationDirectory' | t }}</mat-label>

          <mat-select formControlName="fuelStationId" (selectionChange)="onStationPick($event.value)">

            <mat-option [value]="null">{{ 'common.none' | t }}</mat-option>

            @for (s of data.stations; track s.id) {

              <mat-option [value]="s.id">{{ s.name }}</mat-option>

            }

          </mat-select>

        </mat-form-field>

        <mat-form-field appearance="outline" class="full-row">

          <mat-label>{{ 'fuel.station' | t }}</mat-label>

          <input matInput formControlName="stationName" />

        </mat-form-field>

        <mat-form-field appearance="outline" class="full-row">

          <mat-label>{{ 'fuel.invoiceLink' | t }}</mat-label>

          <mat-select formControlName="fuelInvoiceId">

            <mat-option [value]="null">{{ 'common.none' | t }}</mat-option>

            @for (i of data.invoices; track i.id) {

              <mat-option [value]="i.id">{{ i.invoiceNumber }} · {{ i.totalAmount }}</mat-option>

            }

          </mat-select>

        </mat-form-field>

        <mat-form-field appearance="outline" class="full-row">

          <mat-label>{{ 'maint.notes' | t }}</mat-label>

          <input matInput formControlName="notes" />

        </mat-form-field>

      </form>

    </mat-dialog-content>

    <mat-dialog-actions align="end" class="dialog-actions">

      <button mat-button type="button" mat-dialog-close>{{ 'common.cancel' | t }}</button>

      <button mat-raised-button color="primary" type="submit" form="fuel-form" [disabled]="form.invalid">

        {{ 'common.save' | t }}

      </button>

    </mat-dialog-actions>

  `,

  styleUrl: './form-dialog.shared.scss',

})

export class FuelFormDialogComponent {

  private readonly http = inject(HttpClient);

  private readonly fb = inject(FormBuilder);

  readonly dialogRef = inject(MatDialogRef<FuelFormDialogComponent, boolean>);

  readonly data = inject<FuelFormDialogData>(MAT_DIALOG_DATA);



  readonly form = this.fb.nonNullable.group({

    vehicleId: ['', Validators.required],

    liters: [0, [Validators.required, Validators.min(0.01)]],

    cost: [0, [Validators.required, Validators.min(0)]],

    odometerKm: [null as number | null],

    filledAt: ['', Validators.required],

    stationName: [''],

    fuelStationId: [null as string | null],

    fuelInvoiceId: [null as string | null],

    notes: [''],

  });



  constructor() {

    const x = this.data.log;

    if (x) {

      this.form.patchValue({

        vehicleId: x.vehicleId,

        liters: x.liters,

        cost: x.cost,

        odometerKm: x.odometerKm,

        filledAt: x.filledAtUtc.slice(0, 16),

        stationName: x.stationName ?? '',

        fuelStationId: x.fuelStationId,

        fuelInvoiceId: x.fuelInvoiceId,

        notes: x.notes ?? '',

      });

    } else {

      const now = new Date();

      const local = new Date(now.getTime() - now.getTimezoneOffset() * 60000).toISOString().slice(0, 16);

      this.form.reset({

        vehicleId: '',

        liters: 0,

        cost: 0,

        odometerKm: null,

        filledAt: local,

        stationName: '',

        fuelStationId: null,

        fuelInvoiceId: null,

        notes: '',

      });

    }

  }



  onStationPick(id: string | null): void {

    if (!id) return;

    const s = this.data.stations.find((x) => x.id === id);

    if (s) this.form.patchValue({ stationName: s.name });

  }



  save(): void {

    if (this.form.invalid) return;

    const v = this.form.getRawValue();

    const body = {

      vehicleId: v.vehicleId,

      liters: v.liters,

      cost: v.cost,

      odometerKm: v.odometerKm,

      filledAtUtc: new Date(v.filledAt).toISOString(),

      stationName: v.stationName || null,

      fuelStationId: v.fuelStationId,

      fuelInvoiceId: v.fuelInvoiceId,

      notes: v.notes || null,

    };

    const id = this.data.log?.id;

    if (id) {

      this.http.put(`/api/tenant/fuel/${id}`, body).subscribe(() => this.dialogRef.close(true));

    } else {

      this.http.post('/api/tenant/fuel', body).subscribe(() => this.dialogRef.close(true));

    }

  }

}

