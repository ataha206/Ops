import { DecimalPipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { forkJoin } from 'rxjs';
import { MatTableModule } from '@angular/material/table';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatTabsModule } from '@angular/material/tabs';
import {
  FuelInsights,
  FuelInvoiceRow,
  FuelLog,
  FuelStationRow,
  Vehicle,
} from '../../models';
import { FuelFormDialogComponent } from '../../dialogs/fuel-form-dialog.component';
import { FuelInvoiceFormDialogComponent } from '../../dialogs/fuel-invoice-form-dialog.component';
import { FuelStationFormDialogComponent } from '../../dialogs/fuel-station-form-dialog.component';
import { AuthService } from '../../core/auth.service';
import { I18nService } from '../../core/i18n.service';
import { TenantUiConfigService } from '../../core/tenant-ui-config.service';
import { TranslatePipe } from '../../core/translate.pipe';
import { LocalDatePipe } from '../../core/local-date.pipe';

@Component({
  selector: 'app-fuel',
  standalone: true,
  imports: [
    DecimalPipe,
    FormsModule,
    LocalDatePipe,
    MatCardModule,
    MatTableModule,
    MatButtonModule,
    MatTabsModule,
    MatFormFieldModule,
    MatInputModule,
    TranslatePipe,
  ],
  template: `
    <mat-card>
      <mat-card-title class="page-toolbar">
        <span>{{ 'fuel.title' | t }}</span>
      </mat-card-title>
      <mat-card-content class="tabs-wrap">
        <mat-tab-group animationDuration="0ms">
          <mat-tab [label]="'fuel.tabs.logs' | t">
            <div class="tab-toolbar">
              @if (auth.isTenantAdmin()) {
                <button mat-raised-button color="primary" type="button" (click)="openLogForm()">
                  {{ 'fuel.add' | t }}
                </button>
              }
            </div>
            <table mat-table [dataSource]="rows()" class="table">
              <ng-container matColumnDef="when">
                <th mat-header-cell *matHeaderCellDef>{{ 'common.when' | t }}</th>
                <td mat-cell *matCellDef="let f">{{ f.filledAtUtc | localDate: 'short' }}</td>
              </ng-container>
              <ng-container matColumnDef="vehicle">
                <th mat-header-cell *matHeaderCellDef>{{ 'vehicles.plate' | t }}</th>
                <td mat-cell *matCellDef="let f">{{ f.plateNumber }}</td>
              </ng-container>
              <ng-container matColumnDef="liters">
                <th mat-header-cell *matHeaderCellDef>{{ 'fuel.liters' | t }}</th>
                <td mat-cell *matCellDef="let f">{{ f.liters | number: '1.2-2' }}</td>
              </ng-container>
              <ng-container matColumnDef="ppl">
                <th mat-header-cell *matHeaderCellDef>{{ 'fuel.pricePerLiter' | t }}</th>
                <td mat-cell *matCellDef="let f">
                  @if (f.pricePerLiter != null) {
                    {{ f.pricePerLiter | number: '1.3-3' }}
                  } @else {
                    {{ 'common.none' | t }}
                  }
                </td>
              </ng-container>
              <ng-container matColumnDef="cost">
                <th mat-header-cell *matHeaderCellDef>{{ 'fuel.cost' | t }}</th>
                <td mat-cell *matCellDef="let f">{{ formatCost(f.cost) }}</td>
              </ng-container>
              <ng-container matColumnDef="station">
                <th mat-header-cell *matHeaderCellDef>{{ 'fuel.station' | t }}</th>
                <td mat-cell *matCellDef="let f">{{ stationLabel(f) }}</td>
              </ng-container>
              <ng-container matColumnDef="invoice">
                <th mat-header-cell *matHeaderCellDef>{{ 'fuel.invoice' | t }}</th>
                <td mat-cell *matCellDef="let f">{{ f.fuelInvoiceNumber ?? ('common.none' | t) }}</td>
              </ng-container>
              <ng-container matColumnDef="odometer">
                <th mat-header-cell *matHeaderCellDef>{{ 'maint.odometer' | t }}</th>
                <td mat-cell *matCellDef="let f">{{ f.odometerKm ?? ('common.none' | t) }}</td>
              </ng-container>
              <ng-container matColumnDef="actions">
                <th mat-header-cell *matHeaderCellDef></th>
                <td mat-cell *matCellDef="let f">
                  @if (auth.isTenantAdmin()) {
                    <button mat-button type="button" (click)="openLogForm(f)">{{ 'common.edit' | t }}</button>
                    <button mat-button color="warn" type="button" (click)="removeLog(f.id)">
                      {{ 'common.delete' | t }}
                    </button>
                  }
                </td>
              </ng-container>
              <tr mat-header-row *matHeaderRowDef="colsLogs"></tr>
              <tr mat-row *matRowDef="let row; columns: colsLogs"></tr>
            </table>
          </mat-tab>

          <mat-tab [label]="'fuel.tabs.stations' | t">
            <div class="tab-toolbar">
              @if (auth.isTenantAdmin()) {
                <button mat-raised-button color="primary" type="button" (click)="openStationForm()">
                  {{ 'fuel.stationAdd' | t }}
                </button>
              }
            </div>
            <table mat-table [dataSource]="stations()" class="table">
              <ng-container matColumnDef="name">
                <th mat-header-cell *matHeaderCellDef>{{ 'fuel.stationName' | t }}</th>
                <td mat-cell *matCellDef="let s">{{ s.name }}</td>
              </ng-container>
              <ng-container matColumnDef="address">
                <th mat-header-cell *matHeaderCellDef>{{ 'fuel.stationAddress' | t }}</th>
                <td mat-cell *matCellDef="let s">{{ s.address ?? ('common.none' | t) }}</td>
              </ng-container>
              <ng-container matColumnDef="active">
                <th mat-header-cell *matHeaderCellDef>{{ 'common.active' | t }}</th>
                <td mat-cell *matCellDef="let s">{{ s.isActive ? ('common.yes' | t) : ('common.no' | t) }}</td>
              </ng-container>
              <ng-container matColumnDef="actions">
                <th mat-header-cell *matHeaderCellDef></th>
                <td mat-cell *matCellDef="let s">
                  @if (auth.isTenantAdmin()) {
                    <button mat-button type="button" (click)="openStationForm(s)">{{ 'common.edit' | t }}</button>
                    <button mat-button color="warn" type="button" (click)="removeStation(s.id)">
                      {{ 'common.delete' | t }}
                    </button>
                  }
                </td>
              </ng-container>
              <tr mat-header-row *matHeaderRowDef="colsStations"></tr>
              <tr mat-row *matRowDef="let row; columns: colsStations"></tr>
            </table>
          </mat-tab>

          <mat-tab [label]="'fuel.tabs.invoices' | t">
            <div class="tab-toolbar">
              @if (auth.isTenantAdmin()) {
                <button mat-raised-button color="primary" type="button" (click)="openInvoiceForm()">
                  {{ 'fuel.invoiceAdd' | t }}
                </button>
              }
            </div>
            <table mat-table [dataSource]="invoices()" class="table">
              <ng-container matColumnDef="invoiceNumber">
                <th mat-header-cell *matHeaderCellDef>{{ 'fuel.invoiceNumber' | t }}</th>
                <td mat-cell *matCellDef="let i">{{ i.invoiceNumber }}</td>
              </ng-container>
              <ng-container matColumnDef="supplier">
                <th mat-header-cell *matHeaderCellDef>{{ 'fuel.invoiceSupplier' | t }}</th>
                <td mat-cell *matCellDef="let i">{{ i.supplierName ?? ('common.none' | t) }}</td>
              </ng-container>
              <ng-container matColumnDef="issued">
                <th mat-header-cell *matHeaderCellDef>{{ 'fuel.invoiceIssued' | t }}</th>
                <td mat-cell *matCellDef="let i">{{ i.issuedAtUtc | localDate: 'short' }}</td>
              </ng-container>
              <ng-container matColumnDef="total">
                <th mat-header-cell *matHeaderCellDef>{{ 'fuel.invoiceTotal' | t }}</th>
                <td mat-cell *matCellDef="let i">{{ formatCost(i.totalAmount) }}</td>
              </ng-container>
              <ng-container matColumnDef="actions">
                <th mat-header-cell *matHeaderCellDef></th>
                <td mat-cell *matCellDef="let i">
                  @if (auth.isTenantAdmin()) {
                    <button mat-button type="button" (click)="openInvoiceForm(i)">{{ 'common.edit' | t }}</button>
                    <button mat-button color="warn" type="button" (click)="removeInvoice(i.id)">
                      {{ 'common.delete' | t }}
                    </button>
                  }
                </td>
              </ng-container>
              <tr mat-header-row *matHeaderRowDef="colsInvoices"></tr>
              <tr mat-row *matRowDef="let row; columns: colsInvoices"></tr>
            </table>
          </mat-tab>

          <mat-tab [label]="'fuel.tabs.insights' | t">
            <div class="insights-toolbar">
              <mat-form-field appearance="outline" class="range-field">
                <mat-label>{{ 'fuel.insightsFrom' | t }}</mat-label>
                <input matInput type="datetime-local" [(ngModel)]="insightsFrom" />
              </mat-form-field>
              <mat-form-field appearance="outline" class="range-field">
                <mat-label>{{ 'fuel.insightsTo' | t }}</mat-label>
                <input matInput type="datetime-local" [(ngModel)]="insightsTo" />
              </mat-form-field>
              <button mat-raised-button color="primary" type="button" (click)="loadInsights()">
                {{ 'fuel.insightsLoad' | t }}
              </button>
            </div>

            @if (insights(); as ins) {
              <h3 class="section-title">{{ 'fuel.efficiencyTitle' | t }}</h3>
              <table mat-table [dataSource]="ins.efficiencySegments" class="table">
                <ng-container matColumnDef="plate">
                  <th mat-header-cell *matHeaderCellDef>{{ 'vehicles.plate' | t }}</th>
                  <td mat-cell *matCellDef="let s">{{ s.plateNumber }}</td>
                </ng-container>
                <ng-container matColumnDef="period">
                  <th mat-header-cell *matHeaderCellDef>{{ 'fuel.segmentPeriod' | t }}</th>
                  <td mat-cell *matCellDef="let s">
                    {{ s.previousFillUtc | localDate: 'short' }} → {{ s.currentFillUtc | localDate: 'short' }}
                  </td>
                </ng-container>
                <ng-container matColumnDef="deltaKm">
                  <th mat-header-cell *matHeaderCellDef>{{ 'fuel.deltaKm' | t }}</th>
                  <td mat-cell *matCellDef="let s">{{ s.deltaKm }}</td>
                </ng-container>
                <ng-container matColumnDef="litersSeg">
                  <th mat-header-cell *matHeaderCellDef>{{ 'fuel.segmentLiters' | t }}</th>
                  <td mat-cell *matCellDef="let s">{{ s.litersForSegment | number: '1.2-2' }}</td>
                </ng-container>
                <ng-container matColumnDef="l100">
                  <th mat-header-cell *matHeaderCellDef>{{ 'fuel.litersPer100' | t }}</th>
                  <td mat-cell *matCellDef="let s">
                    @if (s.litersPer100Km != null) {
                      {{ s.litersPer100Km | number: '1.2-2' }}
                    } @else {
                      {{ 'common.none' | t }}
                    }
                  </td>
                </ng-container>
                <tr mat-header-row *matHeaderRowDef="colsEfficiency"></tr>
                <tr mat-row *matRowDef="let row; columns: colsEfficiency"></tr>
              </table>

              <h3 class="section-title">{{ 'fuel.anomaliesTitle' | t }}</h3>
              <table mat-table [dataSource]="ins.anomalies" class="table">
                <ng-container matColumnDef="kind">
                  <th mat-header-cell *matHeaderCellDef>{{ 'fuel.anomalyKind' | t }}</th>
                  <td mat-cell *matCellDef="let a">{{ anomalyTitle(a.kind) }}</td>
                </ng-container>
                <ng-container matColumnDef="plate">
                  <th mat-header-cell *matHeaderCellDef>{{ 'vehicles.plate' | t }}</th>
                  <td mat-cell *matCellDef="let a">{{ a.plateNumber }}</td>
                </ng-container>
                <ng-container matColumnDef="when">
                  <th mat-header-cell *matHeaderCellDef>{{ 'common.when' | t }}</th>
                  <td mat-cell *matCellDef="let a">{{ a.filledAtUtc | localDate: 'short' }}</td>
                </ng-container>
                <ng-container matColumnDef="detail">
                  <th mat-header-cell *matHeaderCellDef>{{ 'fuel.anomalyDetail' | t }}</th>
                  <td mat-cell *matCellDef="let a">{{ a.detail }}</td>
                </ng-container>
                <tr mat-header-row *matHeaderRowDef="colsAnomalies"></tr>
                <tr mat-row *matRowDef="let row; columns: colsAnomalies"></tr>
              </table>

              <h3 class="section-title">{{ 'fuel.spendTitle' | t }}</h3>
              <table mat-table [dataSource]="ins.spendByVehicle" class="table">
                <ng-container matColumnDef="plate">
                  <th mat-header-cell *matHeaderCellDef>{{ 'vehicles.plate' | t }}</th>
                  <td mat-cell *matCellDef="let s">{{ s.plateNumber }}</td>
                </ng-container>
                <ng-container matColumnDef="fills">
                  <th mat-header-cell *matHeaderCellDef>{{ 'fuel.fillCount' | t }}</th>
                  <td mat-cell *matCellDef="let s">{{ s.fillCount }}</td>
                </ng-container>
                <ng-container matColumnDef="liters">
                  <th mat-header-cell *matHeaderCellDef>{{ 'fuel.liters' | t }}</th>
                  <td mat-cell *matCellDef="let s">{{ s.totalLiters | number: '1.2-2' }}</td>
                </ng-container>
                <ng-container matColumnDef="cost">
                  <th mat-header-cell *matHeaderCellDef>{{ 'fuel.cost' | t }}</th>
                  <td mat-cell *matCellDef="let s">{{ formatCost(s.totalCost) }}</td>
                </ng-container>
                <tr mat-header-row *matHeaderRowDef="colsSpend"></tr>
                <tr mat-row *matRowDef="let row; columns: colsSpend"></tr>
              </table>
            } @else {
              <p class="muted">{{ 'fuel.insightsHint' | t }}</p>
            }
          </mat-tab>
        </mat-tab-group>
      </mat-card-content>
    </mat-card>
  `,
  styles: `
    .page-toolbar {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: 0.75rem;
    }
    .tabs-wrap {
      padding-top: 0.25rem;
    }
    .tab-toolbar {
      display: flex;
      justify-content: flex-end;
      margin: 0.75rem 0;
    }
    .insights-toolbar {
      display: flex;
      flex-wrap: wrap;
      gap: 0.75rem;
      align-items: flex-start;
      margin: 0.75rem 0 1rem;
    }
    .range-field {
      width: min(220px, 100%);
    }
    .section-title {
      margin: 1.25rem 0 0.5rem;
      font-size: 1rem;
      font-weight: 600;
    }
    .muted {
      opacity: 0.75;
      margin-top: 0.75rem;
    }
    .table {
      width: 100%;
    }
  `,
})
export class FuelComponent {
  private readonly http = inject(HttpClient);
  private readonly dialog = inject(MatDialog);
  private readonly i18n = inject(I18nService);
  private readonly ui = inject(TenantUiConfigService);
  readonly auth = inject(AuthService);

  readonly colsLogs = [
    'when',
    'vehicle',
    'liters',
    'ppl',
    'cost',
    'station',
    'invoice',
    'odometer',
    'actions',
  ];
  readonly colsStations = ['name', 'address', 'active', 'actions'];
  readonly colsInvoices = ['invoiceNumber', 'supplier', 'issued', 'total', 'actions'];
  readonly colsEfficiency = ['plate', 'period', 'deltaKm', 'litersSeg', 'l100'];
  readonly colsAnomalies = ['kind', 'plate', 'when', 'detail'];
  readonly colsSpend = ['plate', 'fills', 'liters', 'cost'];

  readonly rows = signal<FuelLog[]>([]);
  readonly vehicles = signal<Vehicle[]>([]);
  readonly stations = signal<FuelStationRow[]>([]);
  readonly invoices = signal<FuelInvoiceRow[]>([]);
  readonly insights = signal<FuelInsights | null>(null);

  insightsFrom = '';
  insightsTo = '';

  constructor() {
    this.ui.ensureLoaded();
    this.initInsightsRange();
    this.reload();
  }

  initInsightsRange(): void {
    const to = new Date();
    const from = new Date(to.getTime() - 90 * 24 * 60 * 60 * 1000);
    const localInput = (d: Date) =>
      new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
    this.insightsTo = localInput(to);
    this.insightsFrom = localInput(from);
  }

  formatCost(amount: number): string {
    return this.ui.formatMoney(amount);
  }

  stationLabel(f: FuelLog): string {
    return f.fuelStationName ?? f.stationName ?? this.i18n.t('common.none');
  }

  anomalyTitle(kind: string): string {
    const key = `fuel.anomaly.${kind}`;
    const label = this.i18n.t(key);
    return label === key ? kind : label;
  }

  reload(): void {
    forkJoin({
      f: this.http.get<FuelLog[]>('/api/tenant/fuel'),
      v: this.http.get<Vehicle[]>('/api/tenant/vehicles'),
      s: this.http.get<FuelStationRow[]>('/api/tenant/fuel-stations'),
      i: this.http.get<FuelInvoiceRow[]>('/api/tenant/fuel-invoices'),
    }).subscribe(({ f, v, s, i }) => {
      this.rows.set(f);
      this.vehicles.set(v);
      this.stations.set(s);
      this.invoices.set(i);
    });
  }

  loadInsights(): void {
    const fromUtc = new Date(this.insightsFrom).toISOString();
    const toUtc = new Date(this.insightsTo).toISOString();
    const q = `fromUtc=${encodeURIComponent(fromUtc)}&toUtc=${encodeURIComponent(toUtc)}`;
    this.http.get<FuelInsights>(`/api/tenant/fuel/insights?${q}`).subscribe((data) => this.insights.set(data));
  }

  openLogForm(log?: FuelLog): void {
    this.dialog
      .open(FuelFormDialogComponent, {
        width: 'min(560px, 94vw)',
        maxHeight: '90vh',
        data: {
          log: log ?? null,
          vehicles: this.vehicles(),
          stations: this.stations(),
          invoices: this.invoices(),
        },
      })
      .afterClosed()
      .subscribe((saved) => {
        if (saved) this.reload();
      });
  }

  openStationForm(station?: FuelStationRow): void {
    this.dialog
      .open(FuelStationFormDialogComponent, {
        width: 'min(480px, 94vw)',
        maxHeight: '90vh',
        data: { station: station ?? null },
      })
      .afterClosed()
      .subscribe((saved) => {
        if (saved) this.reload();
      });
  }

  openInvoiceForm(invoice?: FuelInvoiceRow): void {
    this.dialog
      .open(FuelInvoiceFormDialogComponent, {
        width: 'min(480px, 94vw)',
        maxHeight: '90vh',
        data: { invoice: invoice ?? null },
      })
      .afterClosed()
      .subscribe((saved) => {
        if (saved) this.reload();
      });
  }

  removeLog(id: string): void {
    if (!confirm(this.i18n.t('confirm.deleteFuel'))) return;
    this.http.delete(`/api/tenant/fuel/${id}`).subscribe(() => this.reload());
  }

  removeStation(id: string): void {
    if (!confirm(this.i18n.t('confirm.deleteFuelStation'))) return;
    this.http.delete(`/api/tenant/fuel-stations/${id}`).subscribe({
      next: () => this.reload(),
      error: () => alert(this.i18n.t('fuel.stationDeleteBlocked')),
    });
  }

  removeInvoice(id: string): void {
    if (!confirm(this.i18n.t('confirm.deleteFuelInvoice'))) return;
    this.http.delete(`/api/tenant/fuel-invoices/${id}`).subscribe({
      next: () => this.reload(),
      error: () => alert(this.i18n.t('fuel.invoiceDeleteBlocked')),
    });
  }
}
