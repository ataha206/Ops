import { Component, inject } from '@angular/core';

import { RouterLink, RouterOutlet } from '@angular/router';

import { MatToolbarModule } from '@angular/material/toolbar';

import { MatButtonModule } from '@angular/material/button';

import { MatIconModule } from '@angular/material/icon';

import { AuthService } from '../core/auth.service';

import { LangSwitchComponent } from '../core/lang-switch.component';

import { TranslatePipe } from '../core/translate.pipe';



@Component({

  selector: 'app-platform-shell',

  standalone: true,

  imports: [

    RouterOutlet,

    RouterLink,

    MatToolbarModule,

    MatButtonModule,

    MatIconModule,

    TranslatePipe,

    LangSwitchComponent,

  ],

  template: `

    <mat-toolbar color="primary">

      <span>{{ 'app.platformToolbar' | t }}</span>

      <span class="spacer"></span>

      <a mat-button routerLink="/platform/tenants">{{ 'nav.tenants' | t }}</a>

      <app-lang-switch />

      <button mat-button type="button" (click)="auth.logout()">

        <mat-icon>logout</mat-icon>

        {{ 'common.logout' | t }}

      </button>

    </mat-toolbar>

    <div class="content">

      <router-outlet />

    </div>

  `,

  styles: `

    .spacer {

      flex: 1;

    }

    .content {

      padding: 1rem;

      max-width: 1200px;

      margin: 0 auto;

    }

  `,

})

export class PlatformShellComponent {

  readonly auth = inject(AuthService);

}


