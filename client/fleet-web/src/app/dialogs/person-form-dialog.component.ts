import { Component, inject, OnInit } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { Observable, of, switchMap } from 'rxjs';
import { Person, personKindOptions, TenantUser } from '../models';
import { TranslatePipe } from '../core/translate.pipe';
import { AuthService } from '../core/auth.service';

export interface PersonFormDialogData {
  person: Person | null;
}

@Component({
  selector: 'app-person-form-dialog',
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
      {{ data.person ? ('persons.edit' | t) : ('persons.add' | t) }}
    </h2>
    <mat-dialog-content class="scrollable">
      <form [formGroup]="form" id="person-form" (ngSubmit)="save()" class="dialog-form">
        <mat-form-field appearance="outline">
          <mat-label>{{ 'persons.firstName' | t }}</mat-label>
          <input matInput formControlName="firstName" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'persons.lastName' | t }}</mat-label>
          <input matInput formControlName="lastName" />
        </mat-form-field>
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'persons.kind' | t }}</mat-label>
          <mat-select formControlName="kind">
            @for (k of kinds; track k.value) {
              <mat-option [value]="k.value">{{ ('personKind.' + k.value) | t }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'persons.phone' | t }}</mat-label>
          <input matInput formControlName="phone" />
        </mat-form-field>
        <mat-form-field appearance="outline">
          <mat-label>{{ 'common.email' | t }}</mat-label>
          <input matInput type="email" formControlName="email" />
        </mat-form-field>
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'persons.notes' | t }}</mat-label>
          <textarea matInput rows="2" formControlName="notes"></textarea>
        </mat-form-field>
        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'common.active' | t }}</mat-label>
          <mat-select formControlName="isActive">
            <mat-option [value]="true">{{ 'common.yes' | t }}</mat-option>
            <mat-option [value]="false">{{ 'common.no' | t }}</mat-option>
          </mat-select>
        </mat-form-field>
        @if (auth.isTenantAdmin()) {
          <p class="field-hint">{{ 'persons.linkedAppUserHint' | t }}</p>
          <mat-form-field appearance="outline" class="full-row">
            <mat-label>{{ 'persons.linkedAppUser' | t }}</mat-label>
            <mat-select formControlName="linkedTenantUserId">
              <mat-option [value]="null">{{ 'common.none' | t }}</mat-option>
              @for (u of selectableUsers(); track u.id) {
                <mat-option [value]="u.id">{{ u.email }} — {{ u.fullName || '—' }}</mat-option>
              }
            </mat-select>
          </mat-form-field>
        }
      </form>
    </mat-dialog-content>
    <mat-dialog-actions align="end" class="dialog-actions">
      <button mat-button type="button" mat-dialog-close>{{ 'common.cancel' | t }}</button>
      <button mat-raised-button color="primary" type="submit" form="person-form" [disabled]="form.invalid">
        {{ 'common.save' | t }}
      </button>
    </mat-dialog-actions>
  `,
  styleUrl: './form-dialog.shared.scss',
  styles: `
    .field-hint {
      margin: 0 0 0.5rem;
      font-size: 0.875rem;
      opacity: 0.85;
      grid-column: 1 / -1;
    }
  `,
})
export class PersonFormDialogComponent implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly fb = inject(FormBuilder);
  readonly auth = inject(AuthService);
  readonly dialogRef = inject(MatDialogRef<PersonFormDialogComponent, boolean>);
  readonly data = inject<PersonFormDialogData>(MAT_DIALOG_DATA);

  readonly kinds = personKindOptions;
  tenantUsers: TenantUser[] = [];
  /** User id that had this person linked when the dialog opened. */
  private initialLinkedUserId: string | null = null;

  readonly form = this.fb.nonNullable.group({
    firstName: ['', Validators.required],
    lastName: ['', Validators.required],
    kind: [0, Validators.required],
    phone: [''],
    email: [''],
    notes: [''],
    isActive: [true],
    linkedTenantUserId: [null as string | null],
  });

  constructor() {
    const p = this.data.person;
    if (p) {
      this.form.patchValue({
        firstName: p.firstName,
        lastName: p.lastName,
        kind: p.kind,
        phone: p.phone ?? '',
        email: p.email ?? '',
        notes: p.notes ?? '',
        isActive: p.isActive,
      });
    }
  }

  ngOnInit(): void {
    if (!this.auth.isTenantAdmin()) {
      return;
    }
    this.http.get<TenantUser[]>('/api/tenant/users').subscribe((users) => {
      this.tenantUsers = users;
      const pid = this.data.person?.id;
      this.initialLinkedUserId = pid ? (users.find((u) => u.personId === pid)?.id ?? null) : null;
      this.form.patchValue({ linkedTenantUserId: this.initialLinkedUserId });
    });
  }

  selectableUsers(): TenantUser[] {
    const pid = this.data.person?.id ?? null;
    return this.tenantUsers.filter((u) => !u.personId || (pid !== null && u.personId === pid));
  }

  private applyPersonUserLinks(personId: string): Observable<unknown> {
    if (!this.auth.isTenantAdmin()) {
      return of(undefined);
    }
    const nextId = this.form.get('linkedTenantUserId')?.value as string | null;
    const prevId = this.initialLinkedUserId;

    if (prevId === nextId) {
      return of(undefined);
    }

    let chain$: Observable<unknown> = of(undefined);
    if (prevId && prevId !== nextId) {
      chain$ = chain$.pipe(
        switchMap(() => this.http.put(`/api/tenant/users/${prevId}/person-link`, { personId: null })),
      );
    }
    if (nextId) {
      chain$ = chain$.pipe(
        switchMap(() => this.http.put(`/api/tenant/users/${nextId}/person-link`, { personId: personId })),
      );
    }
    return chain$;
  }

  save(): void {
    if (this.form.invalid) return;
    const v = this.form.getRawValue();
    const body = {
      firstName: v.firstName,
      lastName: v.lastName,
      kind: v.kind,
      phone: v.phone || null,
      email: v.email || null,
      notes: v.notes || null,
      isActive: v.isActive,
    };
    const existingId = this.data.person?.id;
    const person$ = existingId
      ? this.http.put<Person>(`/api/tenant/persons/${existingId}`, body)
      : this.http.post<Person>('/api/tenant/persons', body);

    person$.pipe(switchMap((p) => this.applyPersonUserLinks(p.id))).subscribe(() => this.dialogRef.close(true));
  }
}
