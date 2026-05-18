import { Component, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { FleetAlertRule, fleetAlertRuleTypeValues } from '../models';
import { TranslatePipe } from '../core/translate.pipe';
import { I18nService } from '../core/i18n.service';
import { firstValueFrom } from 'rxjs';

export interface FleetAlertRuleDialogData {
  rule: FleetAlertRule | null;
}

@Component({
  selector: 'app-fleet-alert-rule-dialog',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    MatDialogModule,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatCheckboxModule,
    TranslatePipe,
  ],
  template: `
    <h2 mat-dialog-title>
      {{ data.rule ? ('fleetAlerts.editRule' | t) : ('fleetAlerts.addRule' | t) }}
    </h2>
    <mat-dialog-content class="scrollable">
      <form [formGroup]="form" id="far-form" (ngSubmit)="save()" class="dialog-form">
        <mat-form-field appearance="outline">
          <mat-label>{{ 'fleetAlerts.field.name' | t }}</mat-label>
          <input matInput formControlName="name" />
        </mat-form-field>

        <mat-checkbox formControlName="isEnabled">{{ 'fleetAlerts.field.enabled' | t }}</mat-checkbox>

        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'fleetAlerts.field.ruleType' | t }}</mat-label>
          <mat-select formControlName="ruleType">
            @for (rt of ruleTypes; track rt) {
              <mat-option [value]="rt">{{ ('fleetAlerts.ruleType.' + rt) | t }}</mat-option>
            }
          </mat-select>
        </mat-form-field>

        <mat-form-field appearance="outline" class="full-row mono-field">
          <mat-label>{{ 'fleetAlerts.field.parametersJson' | t }}</mat-label>
          <textarea matInput rows="5" formControlName="parametersJson"></textarea>
          <mat-hint>{{ 'fleetAlerts.hint.parametersJson' | t }}</mat-hint>
        </mat-form-field>

        <div class="channel-box">
          <div class="channel-label">{{ 'fleetAlerts.field.channels' | t }}</div>
          <div class="channel-grid">
            <mat-checkbox formControlName="chLog">{{ 'fleetAlerts.channel.log' | t }}</mat-checkbox>
            <mat-checkbox formControlName="chEmail">{{ 'fleetAlerts.channel.email' | t }}</mat-checkbox>
            <mat-checkbox formControlName="chSms">{{ 'fleetAlerts.channel.sms' | t }}</mat-checkbox>
            <mat-checkbox formControlName="chPush">{{ 'fleetAlerts.channel.push' | t }}</mat-checkbox>
            <mat-checkbox formControlName="chWhatsApp">{{ 'fleetAlerts.channel.whatsapp' | t }}</mat-checkbox>
          </div>
        </div>

        <mat-form-field appearance="outline">
          <mat-label>{{ 'fleetAlerts.field.cooldownMinutes' | t }}</mat-label>
          <input matInput type="number" min="1" formControlName="cooldownMinutes" />
        </mat-form-field>

        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'fleetAlerts.field.recipientEmails' | t }}</mat-label>
          <textarea matInput rows="2" formControlName="recipientEmails"></textarea>
        </mat-form-field>

        <mat-form-field appearance="outline" class="full-row">
          <mat-label>{{ 'fleetAlerts.field.recipientPhones' | t }}</mat-label>
          <textarea matInput rows="2" formControlName="recipientPhones"></textarea>
        </mat-form-field>

        <mat-form-field appearance="outline" class="full-row mono-field">
          <mat-label>{{ 'fleetAlerts.field.vehicleIdsJson' | t }}</mat-label>
          <textarea matInput rows="2" formControlName="vehicleIdsJson"></textarea>
          <mat-hint>{{ 'fleetAlerts.hint.vehicleIdsJson' | t }}</mat-hint>
        </mat-form-field>
      </form>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" mat-dialog-close>{{ 'common.cancel' | t }}</button>
      <button mat-flat-button color="primary" type="submit" form="far-form" [disabled]="form.invalid || pending">
        {{ 'common.save' | t }}
      </button>
    </mat-dialog-actions>
  `,
  styles: `
    .scrollable {
      max-height: min(72vh, 640px);
    }
    .dialog-form {
      display: flex;
      flex-direction: column;
      gap: 0.75rem;
      padding-top: 0.5rem;
    }
    .full-row {
      width: 100%;
    }
    .mono-field textarea {
      font-family: ui-monospace, monospace;
      font-size: 0.85rem;
    }
    .channel-box {
      border: 1px solid color-mix(in srgb, var(--mat-sys-outline) 40%, transparent);
      border-radius: 8px;
      padding: 0.75rem 1rem;
    }
    .channel-label {
      font-size: 0.75rem;
      color: var(--mat-sys-on-surface-variant);
      margin-bottom: 0.35rem;
    }
    .channel-grid {
      display: flex;
      flex-wrap: wrap;
      gap: 0.35rem 1.25rem;
    }
  `,
})
export class FleetAlertRuleDialogComponent {
  readonly data = inject<FleetAlertRuleDialogData>(MAT_DIALOG_DATA);
  private readonly fb = inject(FormBuilder);
  private readonly http = inject(HttpClient);
  private readonly ref = inject(MatDialogRef<FleetAlertRuleDialogComponent, boolean>);
  private readonly i18n = inject(I18nService);

  readonly ruleTypes = [...fleetAlertRuleTypeValues];

  private readonly defaultParamsByType: Record<number, string> = {
    0: '{}',
    1: '{}',
    2: '{"maxKph":120}',
    3: '{"idleMinutes":45}',
    4: '{"minutesWithoutFix":30}',
    5: '{"minutesWithoutFix":20}',
    6: '{"minPercent":20}',
    7: '{"workStart":"06:00","workEnd":"22:00","workDays":[1,2,3,4,5]}',
  };

  pending = false;

  readonly form = this.fb.nonNullable.group({
    name: ['', Validators.required],
    isEnabled: [true],
    ruleType: [0],
    parametersJson: ['{}', Validators.required],
    cooldownMinutes: [15, [Validators.required, Validators.min(1)]],
    recipientEmails: [''],
    recipientPhones: [''],
    vehicleIdsJson: [''],
    chLog: [true],
    chEmail: [false],
    chSms: [false],
    chPush: [false],
    chWhatsApp: [false],
  });

  constructor() {
    const r = this.data.rule;
    if (r) {
      this.form.patchValue({
        name: r.name,
        isEnabled: r.isEnabled,
        ruleType: r.ruleType,
        parametersJson: r.parametersJson || '{}',
        cooldownMinutes: r.cooldownMinutes,
        recipientEmails: r.recipientEmails ?? '',
        recipientPhones: r.recipientPhones ?? '',
        vehicleIdsJson: r.vehicleIdsJson ?? '',
      });
      this.patchChannelCheckboxes(r.channels);
    } else {
      const rt = this.form.get('ruleType')!.value;
      this.form.patchValue({
        parametersJson: this.defaultParamsByType[rt] ?? '{}',
      });
    }

    const isNew = !r;
    this.form.get('ruleType')!.valueChanges.subscribe((rt) => {
      if (!isNew) return;
      const d = this.defaultParamsByType[rt];
      if (d !== undefined) {
        this.form.patchValue({ parametersJson: d }, { emitEvent: false });
      }
    });
  }

  private patchChannelCheckboxes(bits: number): void {
    this.form.patchValue({
      chLog: (bits & 1) !== 0,
      chEmail: (bits & 2) !== 0,
      chSms: (bits & 4) !== 0,
      chPush: (bits & 8) !== 0,
      chWhatsApp: (bits & 16) !== 0,
    });
  }

  private combineChannels(): number {
    const v = this.form.getRawValue();
    let c = 0;
    if (v.chLog) c |= 1;
    if (v.chEmail) c |= 2;
    if (v.chSms) c |= 4;
    if (v.chPush) c |= 8;
    if (v.chWhatsApp) c |= 16;
    return c;
  }

  async save(): Promise<void> {
    if (this.form.invalid) return;
    const v = this.form.getRawValue();
    const channels = this.combineChannels();
    if (channels === 0) {
      alert(this.i18n.t('fleetAlerts.error.noChannel'));
      return;
    }
    let parametersJson = v.parametersJson.trim() || '{}';
    try {
      JSON.parse(parametersJson);
    } catch {
      alert(this.i18n.t('fleetAlerts.error.badParametersJson'));
      return;
    }
    let vehicleIdsJson: string | null = v.vehicleIdsJson.trim() || null;
    if (vehicleIdsJson) {
      try {
        const parsed = JSON.parse(vehicleIdsJson) as unknown;
        if (!Array.isArray(parsed) || parsed.length === 0) {
          alert(this.i18n.t('fleetAlerts.error.badVehicleIdsJson'));
          return;
        }
      } catch {
        alert(this.i18n.t('fleetAlerts.error.badVehicleIdsJson'));
        return;
      }
    }
    const body = {
      name: v.name.trim(),
      isEnabled: v.isEnabled,
      ruleType: v.ruleType,
      parametersJson,
      channels,
      cooldownMinutes: v.cooldownMinutes,
      recipientEmails: v.recipientEmails.trim() || null,
      recipientPhones: v.recipientPhones.trim() || null,
      vehicleIdsJson,
    };

    this.pending = true;
    try {
      if (this.data.rule) {
        await firstValueFrom(this.http.put(`/api/tenant/fleet-alert-rules/${this.data.rule.id}`, body));
      } else {
        await firstValueFrom(this.http.post('/api/tenant/fleet-alert-rules', body));
      }
      this.ref.close(true);
    } catch {
      alert(this.i18n.t('fleetAlerts.error.saveFailed'));
    } finally {
      this.pending = false;
    }
  }
}
