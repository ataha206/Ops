import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Component, OnDestroy, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectChange, MatSelectModule } from '@angular/material/select';
import { MatTooltipModule } from '@angular/material/tooltip';
import { MatIconModule } from '@angular/material/icon';
import { firstValueFrom } from 'rxjs';
import {
  ConnectionState,
  Room,
  RoomEvent,
  Track,
  type RemoteTrack,
  type RoomConnectOptions,
  type RoomOptions,
} from 'livekit-client';
import { AuthService } from '../../core/auth.service';
import { TranslatePipe } from '../../core/translate.pipe';
import { I18nService } from '../../core/i18n.service';

type ChannelTarget = 'all' | 'dispatch';

interface LiveKitTokenResponse {
  serverUrl: string;
  accessToken: string;
  expiresInMinutes: number;
}

function wantsSecureLiveKitTransport(): boolean {
  return (
    typeof globalThis !== 'undefined' &&
    'isSecureContext' in globalThis &&
    !!globalThis.isSecureContext
  );
}

/** Must match `proxy.conf.json` → path to LiveKit (plain 7880), see rewrite below. */
const LIVEKIT_NG_SERVE_PROXY_PATH = '/lk';

/** True for loopback and RFC1918-like hosts returned by the API in local dev (e.g. 10.0.2.2, 192.168.x). */
function isPrivateOrLoopbackLiveKitHost(hostname: string): boolean {
  if (hostname === 'localhost' || hostname === '127.0.0.1' || hostname === '[::1]') return true;
  const m = /^(\d{1,3})\.(\d{1,3})\.(\d{1,3})\.(\d{1,3})$/.exec(hostname);
  if (!m) return false;
  const o = m.slice(1, 5).map((x) => parseInt(x, 10));
  if (o.some((n) => n > 255)) return false;
  const [a, b] = o;
  if (a === 10) return true;
  if (a === 172 && b >= 16 && b <= 31) return true;
  if (a === 192 && b === 168) return true;
  return false;
}

/**
 * With `ng serve` (localhost أو عنوان LAN مثل 192.168.1.8)، وجّه WebSocket لـ LiveKit عبر وكيل `/lk`
 * حتى لا يبقى العميل عالقاً بـ 127.0.0.1 من الـ API على جهاز آخر في الشبكة.
 */
function rewriteLiveKitUrlForNgServe(serverUrl: string): string {
  if (typeof window === 'undefined') return serverUrl;
  const pageHost = window.location.hostname;
  if (!pageHost) return serverUrl;
  if (!isPrivateOrLoopbackLiveKitHost(pageHost)) return serverUrl;
  try {
    const normalized = serverUrl.replace(/^wss:/i, 'https:').replace(/^ws:/i, 'http:');
    const u = new URL(normalized);
    if (!isPrivateOrLoopbackLiveKitHost(u.hostname)) return serverUrl;
    const wsScheme = window.location.protocol === 'https:' ? 'wss:' : 'ws:';
    return `${wsScheme}//${window.location.host}${LIVEKIT_NG_SERVE_PROXY_PATH}`;
  } catch {
    return serverUrl;
  }
}

/**
 * المتصفح يحظر ws:// من صفحة https:// (mixed content). إذا بقي العنوان ws:// بعد rewriteLiveKitUrlForNgServe
 * (مثلاً مضيف LiveKit ليس ضمن نطاق RFC1918 الذي نكتشفه)، نمرّر الاتصال عبر وكيل `ng serve` على `/lk` بنفس المنشأ.
 */
function coerceWssUrlForHttpsPage(serverUrl: string): string {
  if (typeof window === 'undefined') return serverUrl;
  if (!('isSecureContext' in globalThis) || !globalThis.isSecureContext) return serverUrl;
  if (!serverUrl.startsWith('ws://')) return serverUrl;
  const pageHost = window.location.hostname;
  if (!isPrivateOrLoopbackLiveKitHost(pageHost)) return serverUrl;
  return `wss://${window.location.host}${LIVEKIT_NG_SERVE_PROXY_PATH}`;
}

function resolveLiveKitWsUrl(serverUrl: string): string {
  let url = (serverUrl ?? '').trim();
  url = rewriteLiveKitUrlForNgServe(url);
  url = coerceWssUrlForHttpsPage(url);
  return url;
}

const pttRoomOptions: RoomOptions = {
  publishDefaults: { stopMicTrackOnMute: false },
};

const pttConnectOptions: RoomConnectOptions = {
  autoSubscribe: true,
};

/** ربط مسار صوت بعيد بعنصر <audio> حتى يعمل startAudio() والتشغيل في المتصفح. */
function attachRemoteAudioTrack(track: RemoteTrack): void {
  if (track.kind !== Track.Kind.Audio) return;
  if (track.attachedElements.length > 0) {
    const existing = track.attachedElements[0];
    if (existing.parentElement !== document.body) {
      document.body.appendChild(existing);
    }
    void existing.play().catch(() => {});
    return;
  }
  const el = track.attach();
  el.hidden = true;
  el.volume = 1;
  if (el.parentElement !== document.body) {
    document.body.appendChild(el);
  }
  void el.play().catch(() => {});
}

function flushExistingRemoteAudio(room: Room): void {
  room.remoteParticipants.forEach((participant) => {
    participant.audioTrackPublications.forEach((publication) => {
      const track = publication.track;
      if (track?.kind === Track.Kind.Audio) {
        attachRemoteAudioTrack(track);
      }
    });
  });
  void room.startAudio().catch(() => {});
}

/**
 * يطلب إذن الميكروفون في سياق إيماءة المستخدم (قبل await للشبكة) ثم يحرر الجهاز؛
 * LiveKit سيعيد فتح الميكروفون عند الضغط على PTT.
 */
function primeMicrophoneFromUserGesture(): Promise<void> {
  if (typeof navigator === 'undefined' || !navigator.mediaDevices?.getUserMedia) {
    return Promise.reject(
      Object.assign(new Error('getUserMedia not available'), { name: 'NotSupportedError' }),
    );
  }
  return navigator.mediaDevices.getUserMedia({ audio: true }).then((stream) => {
    stream.getTracks().forEach((t) => t.stop());
  });
}

function formatMicAccessError(e: unknown, tr: (key: string) => string): string {
  const name =
    e && typeof e === 'object' && 'name' in e && typeof (e as { name: unknown }).name === 'string'
      ? (e as { name: string }).name
      : '';
  switch (name) {
    case 'NotAllowedError':
      return tr('ptt.micErrNotAllowed');
    case 'NotFoundError':
      return tr('ptt.micErrNotFound');
    case 'NotReadableError':
      return tr('ptt.micErrNotReadable');
    case 'NotSupportedError':
    case 'SecurityError':
      return tr('ptt.micErrInsecure');
    default:
      if (e instanceof Error && e.message) return e.message;
      return tr('ptt.micDeniedShort');
  }
}

@Component({
  selector: 'app-push-to-talk',
  standalone: true,
  imports: [
    MatCardModule,
    MatButtonModule,
    MatFormFieldModule,
    MatSelectModule,
    MatTooltipModule,
    MatIconModule,
    TranslatePipe,
  ],
  template: `
    <mat-card>
      <mat-card-title>{{ 'ptt.title' | t }}</mat-card-title>
      <mat-card-subtitle>{{ 'ptt.subtitle' | t }}</mat-card-subtitle>
      <mat-card-content class="content">
        @if (hint()) {
          <p class="hint">{{ hint() }}</p>
        }
        @if (errorDetail()) {
          <p class="error-detail" dir="ltr">{{ errorDetail() }}</p>
        }
        <p class="muted">{{ 'ptt.micConnectHint' | t }}</p>
        <p class="muted">{{ 'ptt.targetHint' | t }}</p>
        <mat-form-field appearance="outline" class="full">
          <mat-label>{{ 'ptt.channel' | t }}</mat-label>
          <mat-select
            [value]="target()"
            (selectionChange)="onTargetChange($event)"
            matTooltip="{{ 'ptt.channelSwitchHint' | t }}"
          >
            <mat-option value="all">{{ 'ptt.all' | t }}</mat-option>
            <mat-option value="dispatch">{{ 'ptt.dispatch' | t }}</mat-option>
          </mat-select>
        </mat-form-field>

        <div class="row">
          <button
            mat-raised-button
            color="primary"
            type="button"
            (click)="toggleConnect()"
            [disabled]="busy()"
          >
            {{ connected() ? ('ptt.disconnect' | t) : ('ptt.connect' | t) }}
          </button>
          <span class="status">{{ status() }}</span>
        </div>

        <div class="ptt-wrap">
          <button
            mat-fab
            color="accent"
            type="button"
            class="ptt-btn"
            [disabled]="!connected() || busy()"
            (mousedown)="setTalk(true)"
            (mouseup)="setTalk(false)"
            (mouseleave)="setTalk(false)"
            (touchstart)="onTouchStart($event)"
            (touchend)="onTouchEnd($event)"
            [attr.aria-label]="'ptt.pttAria' | t"
          >
            <mat-icon>mic</mat-icon>
          </button>
          <p class="help">{{ 'ptt.hold' | t }}</p>
        </div>
      </mat-card-content>
    </mat-card>
  `,
  styles: `
    .content {
      display: flex;
      flex-direction: column;
      gap: 1rem;
      max-width: 520px;
    }
    .full {
      width: 100%;
    }
    .muted {
      margin: 0;
      font-size: 0.875rem;
      opacity: 0.85;
    }
    .hint {
      margin: 0;
      color: var(--mat-sys-error);
    }
    .error-detail {
      margin: 0;
      font-size: 0.8rem;
      font-family: ui-monospace, monospace;
      color: var(--mat-sys-error);
      white-space: pre-wrap;
      word-break: break-word;
    }
    .row {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 0.75rem;
    }
    .status {
      font-size: 0.9rem;
      opacity: 0.9;
    }
    .ptt-wrap {
      display: flex;
      flex-direction: column;
      align-items: center;
      gap: 0.5rem;
      margin-top: 1rem;
    }
    .ptt-btn {
      width: 120px !important;
      height: 120px !important;
    }
    .help {
      margin: 0;
      font-size: 0.875rem;
    }
  `,
})
export class PushToTalkComponent implements OnDestroy {
  private readonly http = inject(HttpClient);
  readonly auth = inject(AuthService);
  private readonly i18n = inject(I18nService);

  readonly target = signal<ChannelTarget>('dispatch');
  readonly connected = signal(false);
  readonly busy = signal(false);
  readonly status = signal('');
  readonly hint = signal<string | null>(null);
  readonly errorDetail = signal<string | null>(null);

  private room: Room | null = null;
  private talking = false;
  /** Browsers block remote audio until a user gesture runs `Room.startAudio()`. */
  private remoteAudioUnlocked = false;

  constructor() {}

  ngOnDestroy(): void {
    void this.disconnect();
  }

  onTargetChange(ev: MatSelectChange<ChannelTarget>): void {
    this.target.set(ev.value);
    this.hint.set(null);
    this.errorDetail.set(null);
    if (this.connected()) {
      void this.reconnectForChannelChange();
    }
  }

  roomName(): string | null {
    const tid = this.auth.tenantId();
    if (!tid) return null;
    const t = tid.toLowerCase();
    switch (this.target()) {
      case 'all':
      case 'dispatch':
        return `ptt:${t}:dispatch`;
      default:
        return null;
    }
  }

  async toggleConnect(): Promise<void> {
    if (this.connected()) {
      await this.disconnect();
      return;
    }
    const name = this.roomName();
    if (!name) {
      this.hint.set(this.i18n.t('ptt.noTenant'));
      return;
    }
    this.hint.set(null);
    this.errorDetail.set(null);
    try {
      await primeMicrophoneFromUserGesture();
    } catch (e) {
      console.warn('microphone permission', e);
      this.hint.set(this.i18n.t('ptt.micDeniedShort'));
      this.errorDetail.set(formatMicAccessError(e, (k) => this.i18n.t(k)));
      return;
    }
    this.busy.set(true);
    this.status.set(this.i18n.t('ptt.connecting'));
    try {
      await this.teardownRoom();
      await this.joinLiveKitRoom(name);
      this.connected.set(true);
      this.status.set(this.i18n.t('ptt.connected'));
    } catch (e) {
      this.status.set('');
      this.hint.set(this.i18n.t('ptt.connectFailed'));
      this.errorDetail.set(formatPttConnectError(e));
      console.error(e);
    } finally {
      this.busy.set(false);
    }
  }

  private async reconnectForChannelChange(): Promise<void> {
    const name = this.roomName();
    if (!name) {
      this.hint.set(this.i18n.t('ptt.noTenant'));
      await this.disconnect();
      return;
    }
    this.busy.set(true);
    this.hint.set(null);
    this.errorDetail.set(null);
    this.status.set(this.i18n.t('ptt.switchingChannel'));
    this.talking = false;
    try {
      await this.teardownRoom();
      this.connected.set(false);
      await this.joinLiveKitRoom(name);
      this.connected.set(true);
      this.status.set(this.i18n.t('ptt.connected'));
    } catch (e) {
      this.status.set('');
      this.hint.set(this.i18n.t('ptt.connectFailed'));
      this.errorDetail.set(formatPttConnectError(e));
      console.error(e);
    } finally {
      this.busy.set(false);
    }
  }

  private async teardownRoom(): Promise<void> {
    this.talking = false;
    this.remoteAudioUnlocked = false;
    const r = this.room;
    this.room = null;
    if (r) {
      try {
        await r.localParticipant?.setMicrophoneEnabled(false);
      } catch {
        /* ignore */
      }
      try {
        await r.disconnect();
      } catch {
        /* ignore */
      }
    }
  }

  private registerRoomHandlers(room: Room): void {
    room.on(RoomEvent.TrackSubscribed, (track) => {
      if (track.kind !== Track.Kind.Audio) return;
      attachRemoteAudioTrack(track);
      void room.startAudio().catch(() => {});
    });
    room.on(RoomEvent.TrackUnsubscribed, (track) => {
      if (track.kind === Track.Kind.Audio) {
        track.detach();
      }
    });
    room.on(RoomEvent.ConnectionStateChanged, (s: ConnectionState) => {
      if (s === ConnectionState.Disconnected) {
        this.connected.set(false);
        this.status.set(this.i18n.t('ptt.disconnected'));
      }
    });
    room.on(RoomEvent.ParticipantConnected, () => {
      flushExistingRemoteAudio(room);
    });
  }

  private async joinLiveKitRoom(roomName: string): Promise<void> {
    const tok = await firstValueFrom(
      this.http.post<LiveKitTokenResponse>('/api/tenant/livekit/token', {
        roomName,
        preferSecureWebSocket: wantsSecureLiveKitTransport(),
      }),
    );
    const url = resolveLiveKitWsUrl(tok.serverUrl ?? '');
    if (
      typeof globalThis !== 'undefined' &&
      'isSecureContext' in globalThis &&
      globalThis.isSecureContext &&
      url.startsWith('ws://')
    ) {
      throw new Error(
        'LiveKit URL is ws:// but this page is HTTPS; browsers block that (mixed content). Use npm run start:https with the /lk proxy, or set LiveKit:SecureUrl to a wss:// endpoint.',
      );
    }
    const room = new Room(pttRoomOptions);
    this.registerRoomHandlers(room);
    await room.connect(url, tok.accessToken, pttConnectOptions);
    await room.localParticipant?.setMicrophoneEnabled(false);
    this.remoteAudioUnlocked = false;
    try {
      await room.startAudio();
      this.remoteAudioUnlocked = true;
    } catch {
      /* gesture chain may be broken after awaits — first PTT press will retry */
    }
    this.room = room;
    flushExistingRemoteAudio(room);
  }

  async setTalk(on: boolean): Promise<void> {
    if (!this.connected() || !this.room?.localParticipant) return;
    if (this.talking === on) return;
    this.talking = on;
    if (on && this.room && !this.remoteAudioUnlocked) {
      try {
        await this.room.startAudio();
        this.remoteAudioUnlocked = true;
      } catch (e) {
        console.warn('startAudio', e);
      }
    }
    try {
      await this.room.localParticipant.setMicrophoneEnabled(on);
      if (on) {
        this.hint.set(null);
        this.errorDetail.set(null);
      }
    } catch (e) {
      console.error(e);
      if (on) {
        this.talking = false;
        this.hint.set(this.i18n.t('ptt.micTalkFailed'));
        this.errorDetail.set(formatMicAccessError(e, (k) => this.i18n.t(k)));
      }
    }
  }

  onTouchStart(ev: TouchEvent): void {
    ev.preventDefault();
    void this.setTalk(true);
  }

  onTouchEnd(ev: TouchEvent): void {
    ev.preventDefault();
    void this.setTalk(false);
  }

  async disconnect(): Promise<void> {
    await this.teardownRoom();
    this.connected.set(false);
    this.status.set(this.i18n.t('ptt.disconnected'));
  }
}

function formatPttConnectError(e: unknown): string {
  if (e instanceof HttpErrorResponse) {
    if (typeof e.error === 'string' && e.error.length > 0) {
      return `${e.status} — ${e.error}`;
    }
    if (e.error && typeof e.error === 'object') {
      const o = e.error as Record<string, unknown>;
      const msg = o['message'] ?? o['title'];
      if (typeof msg === 'string') return `${e.status} — ${msg}`;
    }
    return `${e.status} ${e.statusText || ''}`.trim();
  }
  if (e instanceof Error) return e.message;
  if (e && typeof e === 'object' && 'message' in e && typeof (e as { message: unknown }).message === 'string') {
    return (e as { message: string }).message;
  }
  return '';
}
