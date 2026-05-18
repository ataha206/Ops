import { Component, inject, OnInit } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { forkJoin } from 'rxjs';
import {
  Driver,
  InsuranceCompanyRow,
  SystemListCategory,
  SystemListItemOption,
  Vehicle,
  transmissionTypes,
  vehicleStatuses,
} from '../models';
import { TranslatePipe } from '../core/translate.pipe';
import { I18nService } from '../core/i18n.service';
import {
  bodyStyleFromListCode,
  fromDateInput,
  fuelTypeFromListCode,
  optionalInt,
  telematicsImeiValidator,
  toDateInput,
} from '../utils/vehicle-form-helpers';

export interface VehicleFormDialogData {
  vehicle: Vehicle | null;
  drivers: Driver[];
}

@Component({
  selector: 'app-vehicle-form-dialog',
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
      {{ data.vehicle ? ('vehicles.edit' | t) : ('vehicles.add' | t) }}
    </h2>
    <mat-dialog-content class="scrollable">
      <form [formGroup]="form" id="vehicle-form" (ngSubmit)="save()" class="dialog-form wide">
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.plate' | t }}</mat-label>
          <input matInput formControlName="plateNumber" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.make' | t }}</mat-label>
          <input matInput formControlName="make" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.model' | t }}</mat-label>
          <input matInput formControlName="model" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.year' | t }}</mat-label>
          <input matInput type="number" formControlName="year" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.vin' | t }}</mat-label>
          <input matInput formControlName="vin" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'common.status' | t }}</mat-label>
          <mat-select formControlName="status">
            @for (s of statuses; track s.value) {
              <mat-option [value]="s.value">{{ ('vehicleStatus.' + s.value) | t }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.odometer' | t }}</mat-label>
          <input matInput type="number" formControlName="odometerKm" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.assignedDriver' | t }}</mat-label>
          <mat-select formControlName="assignedDriverId">
            <mat-option [value]="null">{{ 'common.none' | t }}</mat-option>
            @for (d of data.drivers; track d.id) {
              <mat-option [value]="d.id">{{ d.firstName }} {{ d.lastName }}</mat-option>
            }
          </mat-select>
        </mat-form-field>

        <h4 class="section-title">{{ 'vehicles.referenceLists' | t }}</h4>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.listColor' | t }}</mat-label>
          <mat-select formControlName="colorListItemId">
            <mat-option [value]="null">{{ 'common.none' | t }}</mat-option>
            @for (o of colors; track o.id) {
              <mat-option [value]="o.id">{{ listLabel(o) }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.listManufacturer' | t }}</mat-label>
          <mat-select formControlName="manufacturerListItemId" (selectionChange)="onManufacturerChange($event.value)">
            <mat-option [value]="null">{{ 'common.none' | t }}</mat-option>
            @for (o of manufacturers; track o.id) {
              <mat-option [value]="o.id">{{ listLabel(o) }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.listVehicleModel' | t }}</mat-label>
          <mat-select formControlName="vehicleModelListItemId">
            <mat-option [value]="null">{{ 'common.none' | t }}</mat-option>
            @for (o of models; track o.id) {
              <mat-option [value]="o.id">{{ listLabel(o) }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.listModelYear' | t }}</mat-label>
          <mat-select formControlName="modelYearListItemId">
            <mat-option [value]="null">{{ 'common.none' | t }}</mat-option>
            @for (o of modelYears; track o.id) {
              <mat-option [value]="o.id">{{ o.yearValue ?? listLabel(o) }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.listFuel' | t }}</mat-label>
          <mat-select formControlName="fuelTypeListItemId">
            <mat-option [value]="null">{{ 'common.none' | t }}</mat-option>
            @for (o of fuels; track o.id) {
              <mat-option [value]="o.id">{{ listLabel(o) }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.listBody' | t }}</mat-label>
          <mat-select formControlName="bodyStyleListItemId">
            <mat-option [value]="null">{{ 'common.none' | t }}</mat-option>
            @for (o of bodies; track o.id) {
              <mat-option [value]="o.id">{{ listLabel(o) }}</mat-option>
            }
          </mat-select>
        </mat-form-field>

        <h4 class="section-title">{{ 'vehicles.specSection' | t }}</h4>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.transmission' | t }}</mat-label>
          <mat-select formControlName="transmission">
            @for (tr of transmissionOptions; track tr.value) {
              <mat-option [value]="tr.value">{{ ('transmissionType.' + tr.value) | t }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.engineCc' | t }}</mat-label>
          <input matInput type="number" formControlName="engineDisplacementCc" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.engineHp' | t }}</mat-label>
          <input matInput type="number" formControlName="enginePowerHp" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.seating' | t }}</mat-label>
          <input matInput type="number" formControlName="seatingCapacity" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.curbWeight' | t }}</mat-label>
          <input matInput type="number" formControlName="curbWeightKg" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.gvw' | t }}</mat-label>
          <input matInput type="number" formControlName="grossVehicleWeightKg" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.payload' | t }}</mat-label>
          <input matInput type="number" formControlName="payloadCapacityKg" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.axles' | t }}</mat-label>
          <input matInput type="number" formControlName="axleCount" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.tireSize' | t }}</mat-label>
          <input matInput formControlName="tireSize" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.registrationExpiry' | t }}</mat-label>
          <input matInput type="date" formControlName="registrationExpiryUtc" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.insuranceDirectory' | t }}</mat-label>
          <mat-select formControlName="tenantInsuranceCompanyId">
            <mat-option [value]="null">{{ 'common.none' | t }}</mat-option>
            @for (c of insuranceCompanies; track c.id) {
              <mat-option [value]="c.id">{{ c.name }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.insuranceCompany' | t }}</mat-label>
          <input matInput formControlName="insuranceCompany" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.insurancePolicy' | t }}</mat-label>
          <input matInput formControlName="insurancePolicyNumber" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.insuranceExpiry' | t }}</mat-label>
          <input matInput type="date" formControlName="insuranceExpiryUtc" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.purchaseDate' | t }}</mat-label>
          <input matInput type="date" formControlName="purchaseDateUtc" />
        </mat-form-field>

        <h4 class="section-title">{{ 'vehicles.trackingSection' | t }}</h4>
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'vehicles.telematicsImei' | t }}</mat-label>
          <input
            matInput
            formControlName="telematicsImei"
            maxlength="32"
            autocomplete="off"
            inputmode="numeric"
          />
          <mat-hint>{{ 'vehicles.telematicsImeiHint' | t }}</mat-hint>
          @if (form.controls.telematicsImei.hasError('telematicsImeiRange')) {
            <mat-error>{{ 'vehicles.telematicsImeiError' | t }}</mat-error>
          }
        </mat-form-field>
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'vehicles.photoUrl' | t }}</mat-label>
          <input matInput type="url" formControlName="photoUrl" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.nextMaintenanceKm' | t }}</mat-label>
          <input matInput type="number" formControlName="nextMaintenanceDueOdometerKm" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.techInspectionExpiry' | t }}</mat-label>
          <input matInput type="date" formControlName="technicalInspectionExpiryUtc" />
        </mat-form-field>

        <h4 class="section-title">{{ 'vehicles.healthSection' | t }}</h4>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.oilChangeDueKm' | t }}</mat-label>
          <input matInput type="number" formControlName="nextOilChangeDueOdometerKm" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'vehicles.oilChangeIntervalKm' | t }}</mat-label>
          <input matInput type="number" formControlName="oilChangeIntervalKm" />
          <mat-hint>{{ 'vehicles.oilChangeIntervalHint' | t }}</mat-hint>
        </mat-form-field>

        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'vehicles.additionalSpecs' | t }}</mat-label>
          <textarea matInput rows="3" formControlName="additionalSpecifications"></textarea>
        </mat-form-field>
      </form>
    </mat-dialog-content>
    <mat-dialog-actions align="end" class="dialog-actions">
      <button mat-button type="button" mat-dialog-close>{{ 'common.cancel' | t }}</button>
      <button mat-raised-button color="primary" type="submit" form="vehicle-form" [disabled]="form.invalid">
        {{ 'common.save' | t }}
      </button>
    </mat-dialog-actions>
  `,
  styleUrl: './form-dialog.shared.scss',
})
export class VehicleFormDialogComponent implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly fb = inject(FormBuilder);
  private readonly i18n = inject(I18nService);
  readonly dialogRef = inject(MatDialogRef<VehicleFormDialogComponent, boolean>);
  readonly data = inject<VehicleFormDialogData>(MAT_DIALOG_DATA);

  readonly statuses = vehicleStatuses;
  readonly transmissionOptions = transmissionTypes;

  colors: SystemListItemOption[] = [];
  manufacturers: SystemListItemOption[] = [];
  models: SystemListItemOption[] = [];
  modelYears: SystemListItemOption[] = [];
  fuels: SystemListItemOption[] = [];
  bodies: SystemListItemOption[] = [];
  insuranceCompanies: InsuranceCompanyRow[] = [];

  private readonly defaults = {
    plateNumber: '',
    make: '',
    model: '',
    year: null as number | null,
    vin: '',
    status: 0,
    odometerKm: 0,
    assignedDriverId: null as string | null,
    colorListItemId: null as string | null,
    manufacturerListItemId: null as string | null,
    vehicleModelListItemId: null as string | null,
    modelYearListItemId: null as string | null,
    fuelTypeListItemId: null as string | null,
    bodyStyleListItemId: null as string | null,
    transmission: 0,
    engineDisplacementCc: null as number | null,
    enginePowerHp: null as number | null,
    seatingCapacity: null as number | null,
    curbWeightKg: null as number | null,
    grossVehicleWeightKg: null as number | null,
    payloadCapacityKg: null as number | null,
    axleCount: null as number | null,
    tireSize: '',
    registrationExpiryUtc: '',
    tenantInsuranceCompanyId: null as string | null,
    insuranceCompany: '',
    insurancePolicyNumber: '',
    insuranceExpiryUtc: '',
    purchaseDateUtc: '',
    photoUrl: '',
    nextMaintenanceDueOdometerKm: null as number | null,
    nextOilChangeDueOdometerKm: null as number | null,
    oilChangeIntervalKm: null as number | null,
    technicalInspectionExpiryUtc: '',
    additionalSpecifications: '',
    telematicsImei: '',
  };

  readonly form = this.fb.nonNullable.group({
    plateNumber: ['', Validators.required],
    make: [''],
    model: [''],
    year: [null as number | null],
    vin: [''],
    status: [0, Validators.required],
    odometerKm: [0, Validators.required],
    assignedDriverId: [null as string | null],
    colorListItemId: [null as string | null],
    manufacturerListItemId: [null as string | null],
    vehicleModelListItemId: [null as string | null],
    modelYearListItemId: [null as string | null],
    fuelTypeListItemId: [null as string | null],
    bodyStyleListItemId: [null as string | null],
    transmission: [0],
    engineDisplacementCc: [null as number | null],
    enginePowerHp: [null as number | null],
    seatingCapacity: [null as number | null],
    curbWeightKg: [null as number | null],
    grossVehicleWeightKg: [null as number | null],
    payloadCapacityKg: [null as number | null],
    axleCount: [null as number | null],
    tireSize: [''],
    registrationExpiryUtc: [''],
    tenantInsuranceCompanyId: [null as string | null],
    insuranceCompany: [''],
    insurancePolicyNumber: [''],
    insuranceExpiryUtc: [''],
    purchaseDateUtc: [''],
    photoUrl: [''],
    nextMaintenanceDueOdometerKm: [null as number | null],
    nextOilChangeDueOdometerKm: [null as number | null],
    oilChangeIntervalKm: [null as number | null],
    technicalInspectionExpiryUtc: [''],
    additionalSpecifications: [''],
    telematicsImei: ['', telematicsImeiValidator()],
  });

  ngOnInit(): void {
    forkJoin({
      colors: this.http.get<SystemListItemOption[]>(
        `/api/tenant/reference-data/system-lists?category=${SystemListCategory.VehicleColor}`,
      ),
      manufacturers: this.http.get<SystemListItemOption[]>(
        `/api/tenant/reference-data/system-lists?category=${SystemListCategory.Manufacturer}`,
      ),
      modelYears: this.http.get<SystemListItemOption[]>(
        `/api/tenant/reference-data/system-lists?category=${SystemListCategory.ModelYear}`,
      ),
      fuels: this.http.get<SystemListItemOption[]>(
        `/api/tenant/reference-data/system-lists?category=${SystemListCategory.FuelType}`,
      ),
      bodies: this.http.get<SystemListItemOption[]>(
        `/api/tenant/reference-data/system-lists?category=${SystemListCategory.BodyStyle}`,
      ),
      insurance: this.http.get<InsuranceCompanyRow[]>('/api/tenant/insurance-companies'),
    }).subscribe(({ colors, manufacturers, modelYears, fuels, bodies, insurance }) => {
      this.colors = colors;
      this.manufacturers = manufacturers;
      this.modelYears = modelYears;
      this.fuels = fuels;
      this.bodies = bodies;
      this.insuranceCompanies = insurance;
      const mId = this.data.vehicle?.manufacturerListItemId;
      if (mId) {
        this.http
          .get<SystemListItemOption[]>(
            `/api/tenant/reference-data/system-lists?category=${SystemListCategory.VehicleModel}&parentId=${mId}`,
          )
          .subscribe((m) => {
            this.models = m;
            this.applyVehicle();
          });
      } else {
        this.applyVehicle();
      }
    });
  }

  onManufacturerChange(parentId: string | null): void {
    this.form.patchValue({ vehicleModelListItemId: null });
    this.models = [];
    if (!parentId) return;
    this.http
      .get<SystemListItemOption[]>(
        `/api/tenant/reference-data/system-lists?category=${SystemListCategory.VehicleModel}&parentId=${parentId}`,
      )
      .subscribe((m) => (this.models = m));
  }

  private applyVehicle(): void {
    const x = this.data.vehicle;
    if (x) {
      this.form.patchValue({
        plateNumber: x.plateNumber,
        make: x.make ?? '',
        model: x.model ?? '',
        year: x.year,
        vin: x.vin ?? '',
        status: x.status,
        odometerKm: x.odometerKm,
        assignedDriverId: x.assignedDriverId,
        colorListItemId: x.colorListItemId,
        manufacturerListItemId: x.manufacturerListItemId,
        vehicleModelListItemId: x.vehicleModelListItemId,
        modelYearListItemId: this.resolveYearListId(x),
        fuelTypeListItemId: x.fuelTypeListItemId,
        bodyStyleListItemId: x.bodyStyleListItemId,
        transmission: x.transmission ?? 0,
        engineDisplacementCc: x.engineDisplacementCc,
        enginePowerHp: x.enginePowerHp,
        seatingCapacity: x.seatingCapacity,
        curbWeightKg: x.curbWeightKg,
        grossVehicleWeightKg: x.grossVehicleWeightKg,
        payloadCapacityKg: x.payloadCapacityKg,
        axleCount: x.axleCount,
        tireSize: x.tireSize ?? '',
        registrationExpiryUtc: toDateInput(x.registrationExpiryUtc),
        tenantInsuranceCompanyId: x.tenantInsuranceCompanyId,
        insuranceCompany: x.insuranceCompany ?? '',
        insurancePolicyNumber: x.insurancePolicyNumber ?? '',
        insuranceExpiryUtc: toDateInput(x.insuranceExpiryUtc),
        purchaseDateUtc: toDateInput(x.purchaseDateUtc),
        photoUrl: x.photoUrl ?? '',
        nextMaintenanceDueOdometerKm: x.nextMaintenanceDueOdometerKm,
        nextOilChangeDueOdometerKm: x.nextOilChangeDueOdometerKm ?? null,
        oilChangeIntervalKm: x.oilChangeIntervalKm ?? null,
        technicalInspectionExpiryUtc: toDateInput(x.technicalInspectionExpiryUtc),
        additionalSpecifications: x.additionalSpecifications ?? '',
        telematicsImei: x.telematicsImei ?? '',
      });
    } else {
      this.form.reset(this.defaults);
    }
  }

  /** Prefer explicit list id; otherwise match year row when `year` is set. */
  private resolveYearListId(x: Vehicle): string | null {
    if (!x.year) return null;
    const row = this.modelYears.find((y) => y.yearValue === x.year);
    return row?.id ?? null;
  }

  listLabel(item: SystemListItemOption): string {
    this.i18n.lang();
    return this.i18n.lang() === 'ar' ? item.name : item.nameEn || item.name;
  }

  save(): void {
    if (this.form.invalid) return;
    const v = this.form.getRawValue();
    const colorItem = this.colors.find((c) => c.id === v.colorListItemId);
    const manItem = this.manufacturers.find((c) => c.id === v.manufacturerListItemId);
    const modelItem = this.models.find((c) => c.id === v.vehicleModelListItemId);
    const yearItem = this.modelYears.find((c) => c.id === v.modelYearListItemId);
    const fuelItem = this.fuels.find((c) => c.id === v.fuelTypeListItemId);
    const bodyItem = this.bodies.find((c) => c.id === v.bodyStyleListItemId);
    const insRow = this.insuranceCompanies.find((c) => c.id === v.tenantInsuranceCompanyId);

    const make = (v.make?.trim() || manItem?.nameEn || manItem?.name || null) ?? null;
    const model = (v.model?.trim() || modelItem?.nameEn || modelItem?.name || null) ?? null;
    const year = v.year ?? yearItem?.yearValue ?? null;

    const fuelType =
      fuelItem?.code != null
        ? fuelTypeFromListCode(fuelItem.code)
        : (this.data.vehicle?.fuelType ?? 0);
    const bodyStyle =
      bodyItem?.code != null
        ? bodyStyleFromListCode(bodyItem.code)
        : (this.data.vehicle?.bodyStyle ?? 0);

    const payload = {
      plateNumber: v.plateNumber,
      make,
      model,
      year,
      vin: v.vin || null,
      status: v.status,
      odometerKm: v.odometerKm,
      assignedDriverId: v.assignedDriverId,
      color: colorItem ? colorItem.nameEn || colorItem.name : null,
      bodyStyle,
      fuelType,
      transmission: v.transmission,
      engineDisplacementCc: optionalInt(v.engineDisplacementCc),
      enginePowerHp: optionalInt(v.enginePowerHp),
      seatingCapacity: optionalInt(v.seatingCapacity),
      curbWeightKg: optionalInt(v.curbWeightKg),
      grossVehicleWeightKg: optionalInt(v.grossVehicleWeightKg),
      payloadCapacityKg: optionalInt(v.payloadCapacityKg),
      axleCount: optionalInt(v.axleCount),
      tireSize: v.tireSize || null,
      registrationExpiryUtc: fromDateInput(v.registrationExpiryUtc),
      insuranceCompany: insRow?.name ?? (v.insuranceCompany?.trim() || null),
      insurancePolicyNumber: v.insurancePolicyNumber?.trim() || null,
      insuranceExpiryUtc: fromDateInput(v.insuranceExpiryUtc),
      purchaseDateUtc: fromDateInput(v.purchaseDateUtc),
      photoUrl: v.photoUrl?.trim() || null,
      nextMaintenanceDueOdometerKm: optionalInt(v.nextMaintenanceDueOdometerKm),
      nextOilChangeDueOdometerKm: optionalInt(v.nextOilChangeDueOdometerKm),
      oilChangeIntervalKm: optionalInt(v.oilChangeIntervalKm),
      technicalInspectionExpiryUtc: fromDateInput(v.technicalInspectionExpiryUtc),
      additionalSpecifications: v.additionalSpecifications?.trim() || null,
      colorListItemId: v.colorListItemId,
      manufacturerListItemId: v.manufacturerListItemId,
      vehicleModelListItemId: v.vehicleModelListItemId,
      fuelTypeListItemId: v.fuelTypeListItemId,
      bodyStyleListItemId: v.bodyStyleListItemId,
      tenantInsuranceCompanyId: v.tenantInsuranceCompanyId,
      telematicsImei:
        (() => {
          const digits = (v.telematicsImei ?? '').replace(/\D/g, '');
          return digits.length >= 14 && digits.length <= 20 ? digits : null;
        })(),
    };
    const id = this.data.vehicle?.id;
    if (id) {
      this.http.put(`/api/tenant/vehicles/${id}`, payload).subscribe(() => this.dialogRef.close(true));
    } else {
      this.http.post('/api/tenant/vehicles', payload).subscribe(() => this.dialogRef.close(true));
    }
  }
}
