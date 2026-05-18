import { Component, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { TranslatePipe } from '../core/translate.pipe';

@Component({
  selector: 'app-user-invite-dialog',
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
    <h2 mat-dialog-title>{{ 'users.invite' | t }}</h2>
    <mat-dialog-content class="scrollable">
      <form [formGroup]="form" id="invite-form" (ngSubmit)="save()" class="dialog-form">
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'common.email' | t }}</mat-label>
          <input matInput type="email" formControlName="email" />
        </mat-form-field>
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'users.fullName' | t }}</mat-label>
          <input matInput formControlName="fullName" />
        </mat-form-field>
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'common.password' | t }}</mat-label>
          <input matInput type="password" formControlName="password" />
        </mat-form-field>
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'users.role' | t }}</mat-label>
          <mat-select formControlName="role">
            <mat-option value="TenantAdmin">{{ 'users.roleTenantAdmin' | t }}</mat-option>
            <mat-option value="TenantMember">{{ 'users.roleTenantMember' | t }}</mat-option>
          </mat-select>
        </mat-form-field>
      </form>
    </mat-dialog-content>
    <mat-dialog-actions align="end" class="dialog-actions">
      <button mat-button type="button" mat-dialog-close>{{ 'common.cancel' | t }}</button>
      <button mat-raised-button color="primary" type="submit" form="invite-form" [disabled]="form.invalid">
        {{ 'users.create' | t }}
      </button>
    </mat-dialog-actions>
  `,
  styleUrl: './form-dialog.shared.scss',
})
export class UserInviteDialogComponent {
  private readonly http = inject(HttpClient);
  private readonly fb = inject(FormBuilder);
  readonly dialogRef = inject(MatDialogRef<UserInviteDialogComponent, boolean>);

  readonly form = this.fb.nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
    fullName: [''],
    password: ['', [Validators.required, Validators.minLength(8)]],
    role: ['TenantMember', Validators.required],
  });

  save(): void {
    if (this.form.invalid) return;
    const v = this.form.getRawValue();
    this.http
      .post('/api/tenant/users', {
        email: v.email,
        fullName: v.fullName || null,
        password: v.password,
        role: v.role,
      })
      .subscribe(() => this.dialogRef.close(true));
  }
}
