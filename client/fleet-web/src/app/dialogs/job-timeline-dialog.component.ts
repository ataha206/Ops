import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { MAT_DIALOG_DATA, MatDialogModule } from '@angular/material/dialog';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { FleetJob, FleetJobActivity } from '../models';
import { I18nService } from '../core/i18n.service';
import { TranslatePipe } from '../core/translate.pipe';

@Component({
  selector: 'app-job-timeline-dialog',
  standalone: true,
  imports: [
    MatDialogModule,
    MatButtonModule,
    MatProgressSpinnerModule,
    TranslatePipe,
    DatePipe,
    DecimalPipe,
  ],
  template: `
    <h2 mat-dialog-title>{{ 'jobs.timelineTitle' | t }} — {{ data.job.title }}</h2>
    <mat-dialog-content class="dialog-body">
      @if (loading()) {
        <div class="center"><mat-spinner diameter="36" /></div>
      } @else if (error()) {
        <p class="err">{{ error() }}</p>
      } @else if (items().length === 0) {
        <p class="muted">{{ 'jobs.timelineEmpty' | t }}</p>
      } @else {
        <ul class="timeline">
          @for (a of items(); track a.id) {
            <li class="row">
              <div class="time">{{ a.occurredAtUtc | date : 'short' }}</div>
              <div class="body">
                <div class="kind">{{ activityTitle(a) }}</div>
                @if (a.noteText) {
                  <div class="note">{{ a.noteText }}</div>
                }
                @if (a.mediaUrl && isImage(a)) {
                  <img class="thumb" [src]="a.mediaUrl" [alt]="a.originalFileName ?? ''" />
                }
                @if (a.mediaUrl && !isImage(a)) {
                  <a [href]="a.mediaUrl" target="_blank" rel="noopener">{{ a.originalFileName ?? a.mediaUrl }}</a>
                }
                @if (showCoords(a)) {
                  <div class="coords muted">
                    {{ 'jobs.coords' | t }}: {{ a.latitude | number : '1.5-5' }},
                    {{ a.longitude | number : '1.5-5' }}
                  </div>
                }
              </div>
            </li>
          }
        </ul>
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" mat-dialog-close>{{ 'common.cancel' | t }}</button>
    </mat-dialog-actions>
  `,
  styles: `
    .dialog-body {
      min-width: min(420px, 92vw);
      max-width: 520px;
      max-height: 70vh;
    }
    .center {
      display: flex;
      justify-content: center;
      padding: 1rem;
    }
    .muted {
      opacity: 0.75;
      font-size: 0.875rem;
    }
    .err {
      color: var(--mat-sys-error, #b00020);
    }
    .timeline {
      list-style: none;
      margin: 0;
      padding: 0;
    }
    .row {
      display: grid;
      grid-template-columns: 7.5rem 1fr;
      gap: 0.5rem 1rem;
      padding: 0.65rem 0;
      border-bottom: 1px solid color-mix(in srgb, var(--mat-sys-outline) 35%, transparent);
    }
    .time {
      font-size: 0.8rem;
      opacity: 0.85;
    }
    .kind {
      font-weight: 600;
    }
    .note {
      margin-top: 0.35rem;
      white-space: pre-wrap;
    }
    .thumb {
      margin-top: 0.5rem;
      max-width: 100%;
      max-height: 200px;
      border-radius: 6px;
    }
    .coords {
      margin-top: 0.35rem;
    }
  `,
})
export class JobTimelineDialogComponent implements OnInit {
  readonly data = inject<{ job: FleetJob }>(MAT_DIALOG_DATA);
  private readonly http = inject(HttpClient);
  private readonly i18n = inject(I18nService);

  readonly loading = signal(true);
  readonly error = signal<string | null>(null);
  readonly items = signal<FleetJobActivity[]>([]);

  ngOnInit(): void {
    this.http.get<FleetJobActivity[]>(`/api/tenant/jobs/${this.data.job.id}/activities`).subscribe({
      next: (rows) => {
        this.items.set(rows);
        this.loading.set(false);
      },
      error: () => {
        this.error.set(this.i18n.t('jobs.timelineLoadError'));
        this.loading.set(false);
      },
    });
  }

  activityTitle(a: FleetJobActivity): string {
    this.i18n.lang();
    switch (a.type) {
      case 0: {
        const prev = a.previousStatus;
        const next = a.newStatus;
        const prevL = prev != null ? this.i18n.t('fleetJobStatus.' + prev) : '';
        const nextL = next != null ? this.i18n.t('fleetJobStatus.' + next) : '';
        return this.i18n.t('jobs.activity.statusChanged', { from: prevL, to: nextL });
      }
      case 1:
        return this.i18n.t('jobs.activity.note');
      case 2:
        return this.i18n.t('jobs.activity.media');
      default:
        return this.i18n.t('jobs.activity.unknown');
    }
  }

  isImage(a: FleetJobActivity): boolean {
    const m = (a.mediaMimeType ?? '').toLowerCase();
    return m.startsWith('image/');
  }

  showCoords(a: FleetJobActivity): boolean {
    return a.latitude != null && a.longitude != null;
  }
}
