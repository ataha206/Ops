import { Component, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { HttpClient } from '@angular/common/http';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { FuelInvoiceRow } from '../models';
import { TranslatePipe } from '../core/translate.pipe';

export interface FuelInvoiceFormDialogData {
  invoice: FuelInvoiceRow | null;
}

@Component({
  selector: 'app-fuel-invoice-form-dialog',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    MatDialogModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    TranslatePipe,
  ],
  template: `
    <h2 mat-dialog-title>{{ data.invoice ? ('fuel.invoiceEdit' | t) : ('fuel.invoiceAdd' | t) }}</h2>
    <mat-dialog-content class="scrollable">
      <form [formGroup]="form" id="inv-form" (ngSubmit)="save()" class="dialog-form">
        <mat-form-field appearance="outline">
          <mat-label>{{ 'fuel.invoiceNumber' | t }}</mat-label>
          <input matInput formControlName="invoiceNumber" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'fuel.invoiceSupplier' | t }}</mat-label>
          <input matInput formControlName="supplierName" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'fuel.invoiceIssued' | t }}</mat-label>
          <input matInput type="datetime-local" formControlName="issuedAt" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'fuel.invoiceTotal' | t }}</mat-label>
          <input matInput type="number" step="0.01" formControlName="totalAmount" />
        </mat-form-field>
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'maint.notes' | t }}</mat-label>
          <textarea matInput rows="2" formControlName="notes"></textarea>
        </mat-form-field>
      </form>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" mat-dialog-close>{{ 'common.cancel' | t }}</button>
      <button mat-raised-button color="primary" type="submit" form="inv-form" [disabled]="form.invalid">
        {{ 'common.save' | t }}
      </button>
    </mat-dialog-actions>
  `,
  styleUrl: './form-dialog.shared.scss',
})
export class FuelInvoiceFormDialogComponent {
  private readonly http = inject(HttpClient);
  private readonly fb = inject(FormBuilder);
  readonly dialogRef = inject(MatDialogRef<FuelInvoiceFormDialogComponent, boolean>);
  readonly data = inject<FuelInvoiceFormDialogData>(MAT_DIALOG_DATA);

  readonly form = this.fb.nonNullable.group({
    invoiceNumber: ['', Validators.required],
    supplierName: [''],
    issuedAt: ['', Validators.required],
    totalAmount: [0, [Validators.required, Validators.min(0)]],
    notes: [''],
  });

  constructor() {
    const x = this.data.invoice;
    if (x) {
      this.form.patchValue({
        invoiceNumber: x.invoiceNumber,
        supplierName: x.supplierName ?? '',
        issuedAt: x.issuedAtUtc.slice(0, 16),
        totalAmount: x.totalAmount,
        notes: x.notes ?? '',
      });
    } else {
      const now = new Date();
      const local = new Date(now.getTime() - now.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
      this.form.patchValue({ issuedAt: local });
    }
  }

  save(): void {
    if (this.form.invalid) return;
    const v = this.form.getRawValue();
    const body = {
      invoiceNumber: v.invoiceNumber,
      supplierName: v.supplierName || null,
      issuedAtUtc: new Date(v.issuedAt).toISOString(),
      totalAmount: v.totalAmount,
      notes: v.notes || null,
    };
    const id = this.data.invoice?.id;
    if (id) {
      this.http.put(`/api/tenant/fuel-invoices/${id}`, body).subscribe(() => this.dialogRef.close(true));
    } else {
      this.http.post('/api/tenant/fuel-invoices', body).subscribe(() => this.dialogRef.close(true));
    }
  }
}
