import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { MatTableModule } from '@angular/material/table';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatTabsModule } from '@angular/material/tabs';
import { MatDialog } from '@angular/material/dialog';
import { FleetAlertEventRow, FleetAlertRule, FleetAlertChannels } from '../../models';
import {
  FleetAlertRuleDialogComponent,
  FleetAlertRuleDialogData,
} from '../../dialogs/fleet-alert-rule-dialog.component';
import { I18nService } from '../../core/i18n.service';
import { TranslatePipe } from '../../core/translate.pipe';
import { AuthService } from '../../core/auth.service';

@Component({
  selector: 'app-fleet-alerts',
  standalone: true,
  imports: [MatCardModule, MatTableModule, MatButtonModule, MatTabsModule, TranslatePipe, DatePipe],
  template: `
    <mat-card>
      <mat-card-title>{{ 'fleetAlerts.title' | t }}</mat-card-title>
      <mat-card-subtitle>{{ 'fleetAlerts.subtitle' | t }}</mat-card-subtitle>
      <mat-card-content>
        <mat-tab-group>
          <mat-tab [label]="'fleetAlerts.tab.events' | t">
            <div class="tab-pad">
              <div class="toolbar">
                <button mat-stroked-button type="button" (click)="loadEvents()">
                  {{ 'fleetAlerts.refresh' | t }}
                </button>
              </div>
              <div class="table-wrap">
                <table mat-table [dataSource]="events()" class="table">
                  <ng-container matColumnDef="firedAt">
                    <th mat-header-cell *matHeaderCellDef>{{ 'fleetAlerts.col.when' | t }}</th>
                    <td mat-cell *matCellDef="let e">{{ e.firedAtUtc | date : 'short' }}</td>
                  </ng-container>
                  <ng-container matColumnDef="title">
                    <th mat-header-cell *matHeaderCellDef>{{ 'common.title' | t }}</th>
                    <td mat-cell *matCellDef="let e">{{ e.title }}</td>
                  </ng-container>
                  <ng-container matColumnDef="rule">
                    <th mat-header-cell *matHeaderCellDef>{{ 'fleetAlerts.col.rule' | t }}</th>
                    <td mat-cell *matCellDef="let e">{{ e.ruleName }}</td>
                  </ng-container>
                  <ng-container matColumnDef="vehicle">
                    <th mat-header-cell *matHeaderCellDef>{{ 'common.vehicle' | t }}</th>
                    <td mat-cell *matCellDef="let e">{{ e.vehiclePlate }}</td>
                  </ng-container>
                  <ng-container matColumnDef="type">
                    <th mat-header-cell *matHeaderCellDef>{{ 'fleetAlerts.col.type' | t }}</th>
                    <td mat-cell *matCellDef="let e">{{ ('fleetAlerts.ruleType.' + e.ruleType) | t }}</td>
                  </ng-container>
                  <ng-container matColumnDef="detail">
                    <th mat-header-cell *matHeaderCellDef>{{ 'common.description' | t }}</th>
                    <td mat-cell *matCellDef="let e" class="wrap-cell">{{ e.detail || '—' }}</td>
                  </ng-container>
                  <ng-container matColumnDef="channels">
                    <th mat-header-cell *matHeaderCellDef>{{ 'fleetAlerts.col.channels' | t }}</th>
                    <td mat-cell *matCellDef="let e" class="channels-cell">{{ formatChannels(e.channelsDispatched) }}</td>
                  </ng-container>
                  <tr mat-header-row *matHeaderRowDef="eventCols"></tr>
                  <tr mat-row *matRowDef="let row; columns: eventCols"></tr>
                </table>
              </div>
            </div>
          </mat-tab>

          <mat-tab [label]="'fleetAlerts.tab.rules' | t">
            <div class="tab-pad">
              @if (auth.isTenantAdmin()) {
                <div class="toolbar">
                  <button mat-raised-button color="primary" type="button" (click)="openRuleDialog()">
                    {{ 'fleetAlerts.addRule' | t }}
                  </button>
                  <button mat-stroked-button type="button" (click)="loadRules()">
                    {{ 'fleetAlerts.refresh' | t }}
                  </button>
                </div>
              } @else {
                <p class="hint">{{ 'fleetAlerts.readOnlyRulesHint' | t }}</p>
                <div class="toolbar">
                  <button mat-stroked-button type="button" (click)="loadRules()">
                    {{ 'fleetAlerts.refresh' | t }}
                  </button>
                </div>
              }

              <div class="table-wrap">
                <table mat-table [dataSource]="rules()" class="table">
                  <ng-container matColumnDef="name">
                    <th mat-header-cell *matHeaderCellDef>{{ 'fleetAlerts.field.name' | t }}</th>
                    <td mat-cell *matCellDef="let r">{{ r.name }}</td>
                  </ng-container>
                  <ng-container matColumnDef="type">
                    <th mat-header-cell *matHeaderCellDef>{{ 'fleetAlerts.col.type' | t }}</th>
                    <td mat-cell *matCellDef="let r">{{ ('fleetAlerts.ruleType.' + r.ruleType) | t }}</td>
                  </ng-container>
                  <ng-container matColumnDef="enabled">
                    <th mat-header-cell *matHeaderCellDef>{{ 'fleetAlerts.field.enabled' | t }}</th>
                    <td mat-cell *matCellDef="let r">{{ r.isEnabled ? ('common.yes' | t) : ('common.no' | t) }}</td>
                  </ng-container>
                  <ng-container matColumnDef="cooldown">
                    <th mat-header-cell *matHeaderCellDef>{{ 'fleetAlerts.col.cooldown' | t }}</th>
                    <td mat-cell *matCellDef="let r">{{ r.cooldownMinutes }}</td>
                  </ng-container>
                  <ng-container matColumnDef="actions">
                    <th mat-header-cell *matHeaderCellDef></th>
                    <td mat-cell *matCellDef="let r">
                      @if (auth.isTenantAdmin()) {
                        <button mat-button type="button" (click)="openRuleDialog(r)">{{ 'common.edit' | t }}</button>
                        <button mat-button color="warn" type="button" (click)="removeRule(r)">
                          {{ 'common.delete' | t }}
                        </button>
                      }
                    </td>
                  </ng-container>
                  <tr mat-header-row *matHeaderRowDef="ruleCols()"></tr>
                  <tr mat-row *matRowDef="let row; columns: ruleCols()"></tr>
                </table>
              </div>
            </div>
          </mat-tab>
        </mat-tab-group>
      </mat-card-content>
    </mat-card>
  `,
  styles: `
    .tab-pad {
      padding: 1rem 0;
    }
    .toolbar {
      display: flex;
      flex-wrap: wrap;
      gap: 0.75rem;
      margin-bottom: 1rem;
    }
    .table-wrap {
      overflow-x: auto;
    }
    .table {
      width: 100%;
      min-width: 720px;
    }
    .wrap-cell {
      max-width: 220px;
      white-space: normal;
      word-break: break-word;
      font-size: 0.875rem;
    }
    .channels-cell {
      font-size: 0.8rem;
      white-space: normal;
      max-width: 160px;
    }
    .hint {
      color: var(--mat-sys-on-surface-variant);
      margin: 0 0 0.75rem;
    }
  `,
})
export class FleetAlertsComponent {
  private readonly http = inject(HttpClient);
  private readonly dialog = inject(MatDialog);
  private readonly i18n = inject(I18nService);
  readonly auth = inject(AuthService);

  readonly eventCols = ['firedAt', 'title', 'rule', 'vehicle', 'type', 'detail', 'channels'] as const;
  readonly ruleCols = computed(() =>
    this.auth.isTenantAdmin()
      ? (['name', 'type', 'enabled', 'cooldown', 'actions'] as const)
      : (['name', 'type', 'enabled', 'cooldown'] as const),
  );

  readonly events = signal<FleetAlertEventRow[]>([]);
  readonly rules = signal<FleetAlertRule[]>([]);

  constructor() {
    this.loadEvents();
    this.loadRules();
  }

  loadEvents(): void {
    this.http
      .get<FleetAlertEventRow[]>('/api/tenant/fleet-alert-events', { params: { take: '300' } })
      .subscribe((rows) => this.events.set(rows));
  }

  loadRules(): void {
    this.http
      .get<FleetAlertRule[]>('/api/tenant/fleet-alert-rules')
      .subscribe((rows) => this.rules.set(rows));
  }

  openRuleDialog(rule?: FleetAlertRule): void {
    const data: FleetAlertRuleDialogData = { rule: rule ?? null };
    this.dialog
      .open(FleetAlertRuleDialogComponent, {
        width: 'min(520px, 96vw)',
        maxHeight: '92vh',
        autoFocus: 'first-tabbable',
        data,
      })
      .afterClosed()
      .subscribe((saved) => {
        if (saved) this.loadRules();
      });
  }

  removeRule(r: FleetAlertRule): void {
    if (!confirm(this.i18n.t('confirm.deleteAlertRule'))) return;
    this.http.delete(`/api/tenant/fleet-alert-rules/${r.id}`).subscribe(() => this.loadRules());
  }

  formatChannels(bits: number): string {
    if (!bits) return '—';
    const labels: string[] = [];
    if (bits & FleetAlertChannels.Log) labels.push(this.i18n.t('fleetAlerts.channel.log'));
    if (bits & FleetAlertChannels.Email) labels.push(this.i18n.t('fleetAlerts.channel.email'));
    if (bits & FleetAlertChannels.Sms) labels.push(this.i18n.t('fleetAlerts.channel.sms'));
    if (bits & FleetAlertChannels.Push) labels.push(this.i18n.t('fleetAlerts.channel.push'));
    if (bits & FleetAlertChannels.WhatsApp) labels.push(this.i18n.t('fleetAlerts.channel.whatsapp'));
    return labels.length ? labels.join(', ') : String(bits);
  }
}
