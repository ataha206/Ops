import { TrackPoint } from '../models';

export interface PlaybackSample {
  latitude: number;
  longitude: number;
  /** Degrees clockwise from north (map symbol rotation). */
  bearingDeg: number;
  speedKph: number | null;
  /** Interpolated instant along the route (epoch ms). */
  atUtcMs: number;
  segmentIndex: number;
  segmentU: number;
}

function initialBearingDeg(lat1: number, lon1: number, lat2: number, lon2: number): number {
  const φ1 = (lat1 * Math.PI) / 180;
  const φ2 = (lat2 * Math.PI) / 180;
  const Δλ = ((lon2 - lon1) * Math.PI) / 180;
  const y = Math.sin(Δλ) * Math.cos(φ2);
  const x = Math.cos(φ1) * Math.sin(φ2) - Math.sin(φ1) * Math.cos(φ2) * Math.cos(Δλ);
  const θ = Math.atan2(y, x);
  return ((θ * 180) / Math.PI + 360) % 360;
}

/** Shortest-path interpolation between compass bearings. */
function lerpAngleDeg(a: number, b: number, t: number): number {
  let d = ((b - a + 540) % 360) - 180;
  return (a + d * t + 360) % 360;
}

/**
 * Time-based route sampling with linear position interpolation (smooth playback between GPS fixes).
 */
export class TrackPlaybackEngine {
  private points: TrackPoint[] = [];
  private timesMs: number[] = [];

  setTrack(points: TrackPoint[]): void {
    this.points = points;
    this.timesMs = points.map((p) => Date.parse(p.recordedAtUtc));
  }

  get length(): number {
    return this.points.length;
  }

  /** Wall-clock span between first and last sample (0 if fewer than 2 points). */
  get timespanMs(): number {
    if (this.timesMs.length < 2) return 0;
    return Math.max(0, this.timesMs[this.timesMs.length - 1]! - this.timesMs[0]!);
  }

  /** Progress [0, 1] along total track duration. */
  sample(progress01: number): PlaybackSample | null {
    if (this.points.length === 0) return null;
    const p = Math.min(1, Math.max(0, progress01));
    const tStart = this.timesMs[0]!;
    if (this.points.length === 1) {
      const pt = this.points[0]!;
      return {
        latitude: pt.latitude,
        longitude: pt.longitude,
        bearingDeg: normalizeHeading(pt.headingDegrees) ?? 0,
        speedKph: pt.speedKph,
        atUtcMs: tStart,
        segmentIndex: 0,
        segmentU: 0,
      };
    }
    const targetT = tStart + p * this.timespanMs;
    return this.sampleAtUtcMs(targetT);
  }

  sampleAtUtcMs(targetT: number): PlaybackSample | null {
    const pts = this.points;
    const times = this.timesMs;
    const n = pts.length;
    if (n === 0) return null;
    if (n === 1) {
      const pt = pts[0]!;
      return {
        latitude: pt.latitude,
        longitude: pt.longitude,
        bearingDeg: normalizeHeading(pt.headingDegrees) ?? 0,
        speedKph: pt.speedKph,
        atUtcMs: targetT,
        segmentIndex: 0,
        segmentU: 0,
      };
    }

    if (targetT <= times[0]!) {
      const a = pts[0]!;
      const b = pts[1]!;
      const course = initialBearingDeg(a.latitude, a.longitude, b.latitude, b.longitude);
      return {
        latitude: a.latitude,
        longitude: a.longitude,
        bearingDeg: normalizeHeading(a.headingDegrees) ?? course,
        speedKph: a.speedKph,
        atUtcMs: targetT,
        segmentIndex: 0,
        segmentU: 0,
      };
    }
    if (targetT >= times[n - 1]!) {
      const a = pts[n - 2]!;
      const b = pts[n - 1]!;
      const course = initialBearingDeg(a.latitude, a.longitude, b.latitude, b.longitude);
      const last = pts[n - 1]!;
      return {
        latitude: last.latitude,
        longitude: last.longitude,
        bearingDeg: normalizeHeading(last.headingDegrees) ?? course,
        speedKph: last.speedKph,
        atUtcMs: targetT,
        segmentIndex: n - 2,
        segmentU: 1,
      };
    }

    let i = 0;
    while (i < n - 1 && times[i + 1]! < targetT) i++;

    const tA = times[i]!;
    const tB = times[i + 1]!;
    const u = tB === tA ? 0 : (targetT - tA) / (tB - tA);
    const a = pts[i]!;
    const b = pts[i + 1]!;

    const latitude = a.latitude + u * (b.latitude - a.latitude);
    const longitude = a.longitude + u * (b.longitude - a.longitude);

    const course = initialBearingDeg(a.latitude, a.longitude, b.latitude, b.longitude);
    const h0 = normalizeHeading(a.headingDegrees);
    const h1 = normalizeHeading(b.headingDegrees);
    let outBearing = course;
    if (h0 != null && h1 != null) outBearing = lerpAngleDeg(h0, h1, u);
    else if (h0 != null) outBearing = lerpAngleDeg(h0, course, u);
    else if (h1 != null) outBearing = lerpAngleDeg(course, h1, u);

    const speedKph = interpSpeed(a.speedKph, b.speedKph, u);

    return {
      latitude,
      longitude,
      bearingDeg: outBearing,
      speedKph,
      atUtcMs: targetT,
      segmentIndex: i,
      segmentU: u,
    };
  }
}

function normalizeHeading(h: number | null | undefined): number | null {
  if (h == null || Number.isNaN(h)) return null;
  return ((h % 360) + 360) % 360;
}

function interpSpeed(a: number | null, b: number | null, u: number): number | null {
  if (a != null && b != null) return Math.round(a + u * (b - a));
  if (a != null) return a;
  if (b != null) return b;
  return null;
}
