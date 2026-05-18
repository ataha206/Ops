import { formatDate } from '@angular/common';
import { ChangeDetectorRef, OnDestroy, Pipe, PipeTransform, inject } from '@angular/core';
import { Subscription } from 'rxjs';
import { I18nService } from './i18n.service';

@Pipe({
  name: 'localDate',
  standalone: true,
  pure: false,
})
export class LocalDatePipe implements PipeTransform, OnDestroy {
  private readonly i18n = inject(I18nService);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly sub: Subscription;

  constructor() {
    this.sub = this.i18n.onLangChange.subscribe(() => this.cdr.markForCheck());
  }

  transform(value: string | Date | null | undefined, format = 'short'): string {
    if (value == null || value === '') return '';
    const loc = this.i18n.localeId();
    try {
      return formatDate(value, format, loc);
    } catch {
      return String(value);
    }
  }

  ngOnDestroy(): void {
    this.sub.unsubscribe();
  }
}
