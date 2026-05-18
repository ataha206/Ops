import { Component, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { MatCardModule } from '@angular/material/card';
import { MatTableModule } from '@angular/material/table';
import { ExpiringDocumentItem } from '../../models';
import { I18nService } from '../../core/i18n.service';
import { TranslatePipe } from '../../core/translate.pipe';

@Component({
  selector: 'app-documents-expiring',
  standalone: true,
  imports: [MatCardModule, MatTableModule, TranslatePipe],
  template: `
    <mat-card>
      <mat-card-title>{{ 'expiringDocs.title' | t }}</mat-card-title>
      <mat-card-subtitle>{{ 'expiringDocs.subtitle' | t }}</mat-card-subtitle>
      <mat-card-content>
        <table mat-table [dataSource]="rows()" class="table">
          <ng-container matColumnDef="status">
            <th mat-header-cell *matHeaderCellDef>{{ 'common.status' | t }}</th>
            <td mat-cell *matCellDef="let r">
              <span class="pill" [class.expired]="r.isExpired">
                {{ r.isExpired ? ('expiringDocs.expired' | t) : ('expiringDocs.upcoming' | t) }}
              </span>
            </td>
          </ng-container>
          <ng-container matColumnDef="category">
            <th mat-header-cell *matHeaderCellDef>{{ 'expiringDocs.category' | t }}</th>
            <td mat-cell *matCellDef="let r">{{ categoryLabel(r.category) }}</td>
          </ng-container>
          <ng-container matColumnDef="entity">
            <th mat-header-cell *matHeaderCellDef>{{ 'expiringDocs.entity' | t }}</th>
            <td mat-cell *matCellDef="let r">{{ r.entityType }} · {{ r.label }}</td>
          </ng-container>
          <ng-container matColumnDef="expires">
            <th mat-header-cell *matHeaderCellDef>{{ 'expiringDocs.expires' | t }}</th>
            <td mat-cell *matCellDef="let r">{{ formatDt(r.expiresAtUtc) }}</td>
          </ng-container>
          <tr mat-header-row *matHeaderRowDef="cols"></tr>
          <tr mat-row *matRowDef="let row; columns: cols"></tr>
        </table>
      </mat-card-content>
    </mat-card>
  `,
  styles: `
    .table {
      width: 100%;
    }
    .pill {
      display: inline-block;
      padding: 0.15rem 0.5rem;
      border-radius: 999px;
      font-size: 0.85rem;
      background: color-mix(in srgb, var(--mat-sys-primary) 14%, transparent);
    }
    .pill.expired {
      background: color-mix(in srgb, var(--mat-sys-error) 22%, transparent);
    }
  `,
})
export class DocumentsExpiringComponent {
  private readonly http = inject(HttpClient);
  private readonly i18n = inject(I18nService);

  readonly cols = ['status', 'category', 'entity', 'expires'];
  readonly rows = signal<ExpiringDocumentItem[]>([]);

  constructor() {
    this.http
      .get<ExpiringDocumentItem[]>('/api/tenant/documents/expiring?withinDays=365')
      .subscribe((r) => this.rows.set(r));
  }

  categoryLabel(cat: string): string {
    this.i18n.lang();
    const key = 'docCategory.' + cat;
    const t = this.i18n.t(key);
    return t === key ? cat : t;
  }

  formatDt(iso: string): string {
    try {
      return new Date(iso).toLocaleString(this.i18n.localeId());
    } catch {
      return iso;
    }
  }
}
