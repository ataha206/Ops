import { Component, inject, OnInit } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatButtonModule } from '@angular/material/button';
import { Organization } from '../../models';
import { AuthService } from '../../core/auth.service';
import { TenantUiConfig, TenantUiConfigService } from '../../core/tenant-ui-config.service';
import { TranslatePipe } from '../../core/translate.pipe';

@Component({
  selector: 'app-organization',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    MatCardModule,
    MatFormFieldModule,
    MatInputModule,
    MatButtonModule,
    TranslatePipe,
  ],
  template: `
    <mat-card>
      <mat-card-title>{{ 'org.title' | t }}</mat-card-title>
      <mat-card-content>
        @if (!auth.isTenantAdmin()) {
          <p>{{ 'org.viewOnly' | t }}</p>
        }
        <form [formGroup]="form" (ngSubmit)="save()" class="grid">
          <mat-form-field appearance="outline">
            <mat-label>{{ 'common.name' | t }}</mat-label>
            <input matInput formControlName="name" />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>{{ 'platform.slug' | t }}</mat-label>
            <input matInput [value]="slug" disabled />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>{{ 'org.contactEmail' | t }}</mat-label>
            <input matInput type="email" formControlName="contactEmail" />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>{{ 'org.currencyCode' | t }}</mat-label>
            <input matInput formControlName="currencyCode" maxlength="3" />
          </mat-form-field>
          <mat-form-field appearance="outline">
            <mat-label>{{ 'org.currencySymbol' | t }}</mat-label>
            <input matInput formControlName="currencySymbol" />
          </mat-form-field>
          <mat-form-field appearance="outline" class="full-width">
            <mat-label>{{ 'org.settingsJson' | t }}</mat-label>
            <textarea matInput rows="4" formControlName="settingsJson"></textarea>
          </mat-form-field>
          @if (auth.isTenantAdmin()) {
            <button mat-raised-button color="primary" type="submit" [disabled]="form.invalid || !form.dirty">
              {{ 'common.save' | t }}
            </button>
          }
        </form>
      </mat-card-content>
    </mat-card>
  `,
  styles: `
    .grid {
      display: grid;
      gap: 0.75rem;
      max-width: 560px;
    }
    .full-width {
      grid-column: 1 / -1;
    }
  `,
})
export class OrganizationComponent implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly fb = inject(FormBuilder);
  private readonly ui = inject(TenantUiConfigService);
  readonly auth = inject(AuthService);

  slug = '';

  readonly form = this.fb.nonNullable.group({
    name: ['', Validators.required],
    contactEmail: [''],
    currencyCode: ['', [Validators.required, Validators.pattern(/^[A-Za-z]{3}$/)]],
    currencySymbol: [''],
    settingsJson: [''],
  });

  ngOnInit(): void {
    this.http.get<Organization>('/api/tenant/organization').subscribe((o) => {
      this.slug = o.slug;
      this.form.patchValue({
        name: o.name,
        contactEmail: o.contactEmail ?? '',
        currencyCode: (o.currencyCode || 'ILS').toUpperCase(),
        currencySymbol: o.currencySymbol ?? '',
        settingsJson: o.settingsJson ?? '',
      });
      if (!this.auth.isTenantAdmin()) this.form.disable();
    });
  }

  save(): void {
    if (!this.auth.isTenantAdmin() || this.form.invalid || !this.form.dirty) return;
    const v = this.form.getRawValue();
    this.http
      .patch('/api/tenant/organization', {
        name: v.name,
        contactEmail: v.contactEmail || null,
        currencyCode: v.currencyCode.trim().toUpperCase(),
        currencySymbol: v.currencySymbol?.trim() || null,
        settingsJson: v.settingsJson || null,
      })
      .subscribe(() => {
        this.form.markAsPristine();
        this.http.get<TenantUiConfig>('/api/tenant/config/ui').subscribe((c) => this.ui.config.set(c));
      });
  }
}
