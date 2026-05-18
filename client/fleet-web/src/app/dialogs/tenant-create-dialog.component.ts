import { Component, inject } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { subscriptionPlans } from '../models';
import { I18nService } from '../core/i18n.service';
import { TranslatePipe } from '../core/translate.pipe';

@Component({
  selector: 'app-tenant-create-dialog',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    MatDialogModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatProgressSpinnerModule,
    TranslatePipe,
  ],
  template: `
    <h2 mat-dialog-title>{{ 'platform.newSubscriber' | t }}</h2>
    <mat-dialog-content class="scrollable">
      <form [formGroup]="form" id="tenant-create-form" (ngSubmit)="create()" class="dialog-form">
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'common.name' | t }}</mat-label>
          <input matInput formControlName="name" />
        </mat-form-field>
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'platform.slug' | t }}</mat-label>
          <input matInput formControlName="slug" />
        </mat-form-field>
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'platform.contactEmail' | t }}</mat-label>
          <input matInput type="email" formControlName="contactEmail" />
        </mat-form-field>
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'platform.adminEmail' | t }}</mat-label>
          <input matInput type="email" formControlName="adminEmail" />
        </mat-form-field>
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'platform.adminPassword' | t }}</mat-label>
          <input matInput type="password" formControlName="adminPassword" />
        </mat-form-field>
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'platform.plan' | t }}</mat-label>
          <mat-select formControlName="subscriptionPlan">
            @for (p of plans; track p.value) {
              <mat-option [value]="p.value">{{ ('plan.' + p.value) | t }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        @if (message) {
          <p class="full-row" [class.error]="messageIsError">{{ message }}</p>
        }
      </form>
    </mat-dialog-content>
    <mat-dialog-actions align="end" class="dialog-actions">
      <button mat-button type="button" mat-dialog-close [disabled]="busy">{{ 'common.cancel' | t }}</button>
      <button mat-raised-button color="primary" type="submit" form="tenant-create-form" [disabled]="busy || form.invalid">
        @if (busy) {
          <mat-spinner diameter="20" />
        } @else {
          {{ 'common.create' | t }}
        }
      </button>
    </mat-dialog-actions>
  `,
  styleUrl: './form-dialog.shared.scss',
  styles: `
    .error {
      color: var(--mat-sys-error);
      white-space: pre-wrap;
      margin: 0;
    }
  `,
})
export class TenantCreateDialogComponent {
  private readonly http = inject(HttpClient);
  private readonly fb = inject(FormBuilder);
  private readonly i18n = inject(I18nService);
  readonly dialogRef = inject(MatDialogRef<TenantCreateDialogComponent, boolean>);

  readonly plans = subscriptionPlans;
  busy = false;
  message: string | null = null;
  messageIsError = false;

  readonly form = this.fb.nonNullable.group({
    name: ['', Validators.required],
    slug: ['', Validators.required],
    contactEmail: [''],
    adminEmail: ['', [Validators.required, Validators.email]],
    adminPassword: ['', [Validators.required, Validators.minLength(8)]],
    subscriptionPlan: [0, Validators.required],
  });

  create(): void {
    if (this.form.invalid || this.busy) return;
    this.busy = true;
    this.message = null;
    this.messageIsError = false;
    const v = this.form.getRawValue();
    this.http
      .post('/api/platform/tenants', {
        name: v.name,
        slug: v.slug,
        contactEmail: v.contactEmail || null,
        adminEmail: v.adminEmail,
        adminPassword: v.adminPassword,
        subscriptionPlan: v.subscriptionPlan,
      })
      .subscribe({
        next: () => {
          this.busy = false;
          this.dialogRef.close(true);
        },
        error: (e: HttpErrorResponse) => {
          this.busy = false;
          this.messageIsError = true;
          this.message = this.formatApiError(e);
        },
      });
  }

  private formatApiError(e: HttpErrorResponse): string {
    const body = e.error;
    if (typeof body === 'string' && body.trim()) return body.trim();
    if (body && typeof body.message === 'string' && body.message.trim()) return body.message.trim();
    if (body && Array.isArray(body.errors)) return (body.errors as string[]).filter(Boolean).join(' ');
    if (body?.errors && typeof body.errors === 'object' && !Array.isArray(body.errors)) {
      const parts = Object.values(body.errors as Record<string, unknown>).flatMap((x) =>
        Array.isArray(x) ? (x as string[]) : [String(x)]
      );
      if (parts.length) return parts.join(' ');
    }
    if (e.status === 0) return this.i18n.t('platform.apiUnreachable');
    return e.status
      ? this.i18n.t('platform.requestFailed', { status: String(e.status) })
      : this.i18n.t('platform.createFailed');
  }
}
