import { ChangeDetectorRef, OnDestroy, Pipe, PipeTransform, inject } from '@angular/core';
import { Subscription } from 'rxjs';
import { I18nService } from './i18n.service';

/** Re-evaluates when the active language or dictionary changes. */
@Pipe({
  name: 't',
  standalone: true,
  pure: false,
})
export class TranslatePipe implements PipeTransform, OnDestroy {
  private readonly i18n = inject(I18nService);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly sub: Subscription;

  constructor() {
    this.sub = this.i18n.onLangChange.subscribe(() => this.cdr.markForCheck());
  }

  transform(key: string, params?: Record<string, string>): string {
    return this.i18n.t(key, params);
  }

  ngOnDestroy(): void {
    this.sub.unsubscribe();
  }
}
