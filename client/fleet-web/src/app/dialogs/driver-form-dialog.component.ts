import { Component, inject, OnInit } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { Driver, Person, SystemListCategory, SystemListItemOption } from '../models';
import { TranslatePipe } from '../core/translate.pipe';
import { I18nService } from '../core/i18n.service';

export interface DriverFormDialogData {
  driver: Driver | null;
}

@Component({
  selector: 'app-driver-form-dialog',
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
      {{ data.driver ? ('drivers.edit' | t) : ('drivers.add' | t) }}
    </h2>
    <mat-dialog-content class="scrollable">
      <form [formGroup]="form" id="driver-form" (ngSubmit)="save()" class="dialog-form">
        @if (!data.driver) {
          <p class="field-hint">{{ 'drivers.personHint' | t }}</p>
          <mat-form-field appearance="outline" class="full-row">
            <mat-label>{{ 'drivers.person' | t }}</mat-label>
            <mat-select formControlName="personId">
              @for (p of personOptions; track p.id) {
                <mat-option [value]="p.id">{{ p.firstName }} {{ p.lastName }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
        } @else if (data.driver.personId) {
          <p class="field-hint">{{ 'drivers.linkedPersonNote' | t }}</p>
        }
        <mat-form-field appearance="outline">
          <mat-label>{{ 'drivers.nationalId' | t }}</mat-label>
          <input matInput formControlName="nationalId" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'drivers.license' | t }}</mat-label>
          <input matInput formControlName="licenseNumber" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'drivers.licenseClass' | t }}</mat-label>
          <mat-select formControlName="licenseClassListItemId">
            <mat-option [value]="null">{{ 'common.none' | t }}</mat-option>
            @for (o of licenseClasses; track o.id) {
              <mat-option [value]="o.id">{{ listLabel(o) }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'drivers.permittedClass' | t }}</mat-label>
          <mat-select formControlName="permittedVehicleClassListItemId">
            <mat-option [value]="null">{{ 'common.none' | t }}</mat-option>
            @for (o of licenseClasses; track o.id) {
              <mat-option [value]="o.id">{{ listLabel(o) }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'drivers.licenseExpiry' | t }}</mat-label>
          <input matInput type="datetime-local" formControlName="licenseExpiry" />
        </mat-form-field>
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'common.active' | t }}</mat-label>
          <mat-select formControlName="isActive">
            <mat-option [value]="true">{{ 'common.yes' | t }}</mat-option>
            <mat-option [value]="false">{{ 'common.no' | t }}</mat-option>
          </mat-select>
        </mat-form-field>
        <h4 class="section-title">{{ 'drivers.metricsSection' | t }}</h4>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'drivers.safetyScore' | t }}</mat-label>
          <input matInput type="number" step="0.1" min="0" max="100" formControlName="safetyScore" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'drivers.starRating' | t }}</mat-label>
          <input matInput type="number" step="0.1" min="0" max="5" formControlName="starRating" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'drivers.violationCount' | t }}</mat-label>
          <input matInput type="number" min="0" formControlName="violationCount" />
        </mat-form-field>
      </form>
    </mat-dialog-content>
    <mat-dialog-actions align="end" class="dialog-actions">
      <button mat-button type="button" mat-dialog-close>{{ 'common.cancel' | t }}</button>
      <button mat-raised-button color="primary" type="submit" form="driver-form" [disabled]="form.invalid">
        {{ 'common.save' | t }}
      </button>
    </mat-dialog-actions>
  `,
  styleUrl: './form-dialog.shared.scss',
  styles: `
    .field-hint {
      margin: 0 0 0.75rem;
      font-size: 0.875rem;
      opacity: 0.85;
      grid-column: 1 / -1;
    }
  `,
})
export class DriverFormDialogComponent implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly fb = inject(FormBuilder);
  private readonly i18n = inject(I18nService);
  readonly dialogRef = inject(MatDialogRef<DriverFormDialogComponent, boolean>);
  readonly data = inject<DriverFormDialogData>(MAT_DIALOG_DATA);

  licenseClasses: SystemListItemOption[] = [];
  personOptions: Person[] = [];

  readonly form = this.fb.nonNullable.group({
    personId: [null as string | null],
    nationalId: [''],
    licenseNumber: [''],
    licenseClassListItemId: [null as string | null],
    permittedVehicleClassListItemId: [null as string | null],
    licenseExpiry: [''],
    isActive: [true],
    safetyScore: [null as number | null],
    starRating: [null as number | null],
    violationCount: [0],
  });

  ngOnInit(): void {
    const pCtrl = this.form.controls.personId;
    if (this.data.driver) {
      pCtrl.clearValidators();
    } else {
      pCtrl.setValidators([Validators.required]);
    }
    pCtrl.updateValueAndValidity();

    if (!this.data.driver) {
      let params = new HttpParams().set('excludeLinkedDrivers', 'true');
      this.http.get<Person[]>('/api/tenant/persons', { params }).subscribe((rows) => {
        this.personOptions = rows;
      });
    }

    this.http
      .get<SystemListItemOption[]>(
        `/api/tenant/reference-data/system-lists?category=${SystemListCategory.DriverLicenseClass}`,
      )
      .subscribe((rows) => {
        this.licenseClasses = rows;
        this.patchDriver();
      });
  }

  private patchDriver(): void {
    const d = this.data.driver;
    if (d) {
      this.form.patchValue({
        personId: d.personId,
        nationalId: d.nationalId ?? '',
        licenseNumber: d.licenseNumber ?? '',
        licenseClassListItemId: d.licenseClassListItemId,
        permittedVehicleClassListItemId: d.permittedVehicleClassListItemId,
        licenseExpiry: d.licenseExpiryUtc ? d.licenseExpiryUtc.slice(0, 16) : '',
        isActive: d.isActive,
        safetyScore: d.safetyScore,
        starRating: d.starRating,
        violationCount: d.violationCount ?? 0,
      });
    } else {
      this.form.reset({ isActive: true, violationCount: 0 });
    }
  }

  listLabel(item: SystemListItemOption): string {
    this.i18n.lang();
    return this.i18n.lang() === 'ar' ? item.name : item.nameEn || item.name;
  }

  save(): void {
    if (this.form.invalid) return;
    const v = this.form.getRawValue();
    const base = {
      nationalId: v.nationalId?.trim() || null,
      licenseNumber: v.licenseNumber || null,
      licenseClassListItemId: v.licenseClassListItemId,
      permittedVehicleClassListItemId: v.permittedVehicleClassListItemId,
      licenseExpiryUtc: v.licenseExpiry ? new Date(v.licenseExpiry).toISOString() : null,
      isActive: v.isActive,
      safetyScore: v.safetyScore == null ? null : Number(v.safetyScore),
      starRating: v.starRating == null ? null : Number(v.starRating),
      violationCount: Math.max(0, Math.trunc(Number(v.violationCount) || 0)),
    };
    const id = this.data.driver?.id;
    if (id) {
      this.http.put(`/api/tenant/drivers/${id}`, base).subscribe(() => this.dialogRef.close(true));
    } else {
      this.http.post('/api/tenant/drivers', { personId: v.personId, ...base }).subscribe(() => this.dialogRef.close(true));
    }
  }
}
