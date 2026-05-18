import { Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { I18nService, AppLang } from './i18n.service';

@Component({
  selector: 'app-lang-switch',
  standalone: true,
  imports: [MatButtonModule],
  template: `
    <span class="lang">
      <button
        mat-button
        type="button"
        [color]="lang() === 'en' ? 'primary' : undefined"
        (click)="pick('en')"
      >
        English
      </button>
      <button
        mat-button
        type="button"
        [color]="lang() === 'ar' ? 'primary' : undefined"
        (click)="pick('ar')"
      >
        العربية
      </button>
    </span>
  `,
  styles: `
    .lang {
      display: inline-flex;
      align-items: center;
      gap: 0.125rem;
    }
    .lang button {
      min-width: auto;
      padding: 0 0.5rem;
      font-size: 0.8125rem;
    }
  `,
})
export class LangSwitchComponent {
  private readonly i18n = inject(I18nService);
  readonly lang = this.i18n.lang;

  pick(code: AppLang): void {
    void this.i18n.setLang(code);
  }
}
