import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';

/** Empty ok; otherwise 14–20 digits (non-digits ignored for the count). */
export function telematicsImeiValidator(): ValidatorFn {
  return (ctrl: AbstractControl): ValidationErrors | null => {
    const raw = ctrl.value?.toString() ?? '';
    if (!raw.trim()) return null;
    const digits = raw.replace(/\D/g, '');
    if (digits.length >= 14 && digits.length <= 20) return null;
    return { telematicsImeiRange: true };
  };
}

export function toDateInput(iso: string | null | undefined): string {
  if (!iso) return '';
  const d = iso.slice(0, 10);
  return /^\d{4}-\d{2}-\d{2}$/.test(d) ? d : '';
}

export function fromDateInput(s: string | null | undefined): string | null {
  const t = s?.trim();
  if (!t) return null;
  return `${t}T00:00:00.000Z`;
}

export function optionalInt(v: unknown): number | null {
  if (v === null || v === undefined || v === '') return null;
  const n = Number(v);
  return Number.isFinite(n) ? Math.trunc(n) : null;
}

/** Maps seeded system-list `code` to API `FuelType` enum (numeric). */
export function fuelTypeFromListCode(code: string | null | undefined): number {
  switch (code) {
    case 'FUEL-DIESEL':
      return 2;
    case 'FUEL-PETROL':
      return 1;
    case 'FUEL-ELECTRIC':
      return 3;
    default:
      return 0;
  }
}

/** Maps seeded system-list `code` to API `BodyStyle` enum (numeric). */
export function bodyStyleFromListCode(code: string | null | undefined): number {
  switch (code) {
    case 'BODY-VAN':
      return 7;
    case 'BODY-TRUCK':
      return 10;
    case 'BODY-SEDAN':
      return 1;
    default:
      return 0;
  }
}
