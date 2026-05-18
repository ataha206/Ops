import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom, Subject } from 'rxjs';

export type AppLang = 'en' | 'ar';

const STORAGE_KEY = 'rocab_track_lang';

@Injectable({ providedIn: 'root' })
export class I18nService {
  private readonly http = inject(HttpClient);

  /** Current UI language */
  readonly lang = signal<AppLang>('en');

  /** Angular locale id for dates/numbers */
  readonly localeId = computed(() => (this.lang() === 'ar' ? 'ar' : 'en-US'));

  private readonly strings = signal<Record<string, string>>({});
  private readonly cache = new Map<AppLang, Record<string, string>>();
  private readonly langChanged = new Subject<void>();
  /** For pipes / templates that need explicit refresh after dictionary swap */
  readonly onLangChange = this.langChanged.asObservable();

  /** Bootstrap language + first dictionary load */
  async init(): Promise<void> {
    const saved = localStorage.getItem(STORAGE_KEY) as AppLang | null;
    const initial: AppLang = saved === 'ar' || saved === 'en' ? saved : 'en';
    await this.setLang(initial, false);
  }

  /**
   * @param persist - write localStorage (false when applying same as saved)
   */
  async setLang(next: AppLang, persist = true): Promise<void> {
    if (!this.cache.has(next)) {
      let data: Record<string, string>;
      try {
        data = await firstValueFrom(
          this.http.get<Record<string, string>>(`/assets/i18n/${next}.json`),
        );
      } catch {
        console.error(`i18n: failed to load /assets/i18n/${next}.json — falling back to keys only.`);
        data = {};
      }
      this.cache.set(next, data);
    }
    this.strings.set(this.cache.get(next)!);
    this.lang.set(next);
    const dir = next === 'ar' ? 'rtl' : 'ltr';
    document.documentElement.lang = next;
    document.documentElement.setAttribute('dir', dir);
    document.body?.setAttribute('dir', dir);
    if (persist) localStorage.setItem(STORAGE_KEY, next);
    const t = this.strings()['app.pageTitle'] ?? 'Rocab Track';
    document.title = t;
    this.langChanged.next();
  }

  toggleLang(): void {
    const next: AppLang = this.lang() === 'ar' ? 'en' : 'ar';
    void this.setLang(next);
  }

  t(key: string, params?: Record<string, string>): string {
    let s = this.strings()[key] ?? key;
    if (params) {
      for (const [k, v] of Object.entries(params)) {
        s = s.split(`{{${k}}}`).join(v);
      }
    }
    return s;
  }
}
