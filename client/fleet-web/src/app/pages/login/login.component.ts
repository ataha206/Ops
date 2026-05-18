import { Component, inject } from '@angular/core';

import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';

import { Router } from '@angular/router';

import { MatCardModule } from '@angular/material/card';

import { MatFormFieldModule } from '@angular/material/form-field';

import { MatInputModule } from '@angular/material/input';

import { MatButtonModule } from '@angular/material/button';

import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';

import { AuthService } from '../../core/auth.service';

import { I18nService } from '../../core/i18n.service';

import { LangSwitchComponent } from '../../core/lang-switch.component';

import { TranslatePipe } from '../../core/translate.pipe';



@Component({

  selector: 'app-login',

  standalone: true,

  imports: [

    ReactiveFormsModule,

    MatCardModule,

    MatFormFieldModule,

    MatInputModule,

    MatButtonModule,

    MatProgressSpinnerModule,

    TranslatePipe,

    LangSwitchComponent,

  ],

  template: `

    <div class="wrap">

      <div class="toolbar">

        <app-lang-switch />

      </div>

      <mat-card>

        <mat-card-title>{{ 'app.brandShort' | t }}</mat-card-title>

        <mat-card-subtitle>{{ 'login.subtitle' | t }}</mat-card-subtitle>

        <mat-card-content>

          <form [formGroup]="form" (ngSubmit)="submit()">

            <mat-form-field appearance="outline" class="full">

              <mat-label>{{ 'common.email' | t }}</mat-label>

              <input matInput type="email" formControlName="email" autocomplete="username" />

            </mat-form-field>

            <mat-form-field appearance="outline" class="full">

              <mat-label>{{ 'common.password' | t }}</mat-label>

              <input

                matInput

                type="password"

                formControlName="password"

                autocomplete="current-password"

              />

            </mat-form-field>

            @if (error) {

              <p class="error">{{ error }}</p>

            }

            <button mat-raised-button color="primary" type="submit" [disabled]="busy || form.invalid">

              @if (busy) {

                <mat-spinner diameter="20" />

              } @else {

                {{ 'login.login' | t }}

              }

            </button>

          </form>

        </mat-card-content>

      </mat-card>

    </div>

  `,

  styles: `

    .wrap {

      min-height: 100vh;

      display: grid;

      place-items: center;

      padding: 1rem;

      background: linear-gradient(160deg, #e8eefc, #f6f7fb);

      position: relative;

    }

    .toolbar {

      position: absolute;

      top: 0.75rem;

      inset-inline-end: 0.75rem;

    }

    mat-card {

      width: min(400px, 100%);

      padding: 0.5rem;

    }

    .full {

      width: 100%;

      display: block;

      margin-bottom: 0.5rem;

    }

    .error {

      color: var(--mat-sys-error);

      margin: 0 0 0.75rem;

    }

  `,

})

export class LoginComponent {

  private readonly fb = inject(FormBuilder);

  private readonly auth = inject(AuthService);

  private readonly router = inject(Router);

  private readonly i18n = inject(I18nService);



  busy = false;

  error: string | null = null;



  readonly form = this.fb.nonNullable.group({

    email: ['', [Validators.required, Validators.email]],

    password: ['', [Validators.required, Validators.minLength(8)]],

  });



  submit(): void {

    if (this.form.invalid || this.busy) return;

    this.busy = true;

    this.error = null;

    const { email, password } = this.form.getRawValue();

    this.auth.login(email, password).subscribe({

      next: () => {

        this.busy = false;

        if (this.auth.isPlatformAdmin()) void this.router.navigateByUrl('/platform');

        else void this.router.navigateByUrl('/app/dashboard');

      },

      error: () => {

        this.busy = false;

        this.error = this.i18n.t('login.error');

      },

    });

  }

}


