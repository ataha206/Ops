export interface TenantListItem {
  id: string;
  name: string;
  slug: string;
  isActive: boolean;
  subscriptionPlan: number;
  contactEmail: string | null;
  createdAtUtc: string;
}

export interface Vehicle {
  id: string;
  plateNumber: string;
  make: string | null;
  model: string | null;
  year: number | null;
  vin: string | null;
  status: number;
  odometerKm: number;
  assignedDriverId: string | null;
  color: string | null;
  bodyStyle: number;
  fuelType: number;
  transmission: number;
  engineDisplacementCc: number | null;
  enginePowerHp: number | null;
  seatingCapacity: number | null;
  curbWeightKg: number | null;
  grossVehicleWeightKg: number | null;
  payloadCapacityKg: number | null;
  axleCount: number | null;
  tireSize: string | null;
  registrationExpiryUtc: string | null;
  insuranceCompany: string | null;
  insurancePolicyNumber: string | null;
  insuranceExpiryUtc: string | null;
  purchaseDateUtc: string | null;
  additionalSpecifications: string | null;
  lastLatitude: number | null;
  lastLongitude: number | null;
  lastGpsAtUtc: string | null;
  liveState: number;
  lastSpeedKph: number | null;
  photoUrl: string | null;
  nextMaintenanceDueOdometerKm: number | null;
  nextOilChangeDueOdometerKm: number | null;
  oilChangeIntervalKm: number | null;
  technicalInspectionExpiryUtc: string | null;
  colorListItemId: string | null;
  manufacturerListItemId: string | null;
  vehicleModelListItemId: string | null;
  fuelTypeListItemId: string | null;
  bodyStyleListItemId: string | null;
  tenantInsuranceCompanyId: string | null;
  /** Teltonika / FM device IMEI for inbound TCP telematics (Codec 8). */
  telematicsImei: string | null;
  createdAtUtc: string;
}

/** `GET /api/tenant/vehicle-health/overview` */
export interface VehicleHealthRow {
  vehicleId: string;
  plateNumber: string;
  odometerKm: number;
  registrationExpiryUtc: string | null;
  insuranceExpiryUtc: string | null;
  technicalInspectionExpiryUtc: string | null;
  nextMaintenanceDueOdometerKm: number | null;
  nextOilChangeDueOdometerKm: number | null;
  oilChangeIntervalKm: number | null;
  registrationDaysRemaining: number | null;
  insuranceDaysRemaining: number | null;
  inspectionDaysRemaining: number | null;
  maintenanceKmRemaining: number | null;
  oilKmRemaining: number | null;
  /** 0 ok, 1 due soon, 2 critical */
  healthBand: number;
}

export interface VehicleScheduledMaintenanceReminder {
  jobId: string;
  vehicleId: string;
  plateNumber: string;
  title: string;
  type: number;
  status: number;
  scheduledAtUtc: string | null;
  odometerKm: number | null;
}

export interface VehicleHealthOverview {
  vehicles: VehicleHealthRow[];
  scheduledJobs: VehicleScheduledMaintenanceReminder[];
}

export interface Driver {
  id: string;
  personId: string | null;
  firstName: string;
  lastName: string;
  nationalId: string | null;
  licenseNumber: string | null;
  licenseExpiryUtc: string | null;
  licenseClassListItemId: string | null;
  permittedVehicleClassListItemId: string | null;
  phone: string | null;
  email: string | null;
  isActive: boolean;
  safetyScore: number | null;
  starRating: number | null;
  violationCount: number;
  createdAtUtc: string;
}

export interface Person {
  id: string;
  firstName: string;
  lastName: string;
  phone: string | null;
  email: string | null;
  kind: number;
  notes: string | null;
  isActive: boolean;
  createdAtUtc: string;
}

/** Labels via <code>personKind.{value}</code> in i18n. */
export const personKindOptions = [{ value: 0 }, { value: 1 }, { value: 2 }, { value: 99 }] as const;

export interface FleetJob {
  id: string;
  title: string;
  description: string | null;
  vehicleId: string | null;
  driverId: string | null;
  /** Field-app assignee (mobile); separate from fleet driver. */
  personId: string | null;
  status: number;
  scheduledAtUtc: string | null;
  deadlineAtUtc: string | null;
  completedAtUtc: string | null;
  createdAtUtc: string;
}

/** `GET /api/tenant/jobs/{id}/activities` — ordered oldest-first. */
export interface FleetJobActivity {
  id: string;
  type: number;
  occurredAtUtc: string;
  latitude: number | null;
  longitude: number | null;
  previousStatus: number | null;
  newStatus: number | null;
  noteText: string | null;
  mediaUrl: string | null;
  mediaMimeType: string | null;
  originalFileName: string | null;
}

export interface MaintenanceJob {
  id: string;
  vehicleId: string;
  title: string;
  type: number;
  odometerKm: number | null;
  scheduledAtUtc: string | null;
  completedAtUtc: string | null;
  notes: string | null;
  status: number;
  createdAtUtc: string;
}

export interface FuelLog {
  id: string;
  vehicleId: string;
  plateNumber: string;
  liters: number;
  cost: number;
  pricePerLiter: number | null;
  odometerKm: number | null;
  filledAtUtc: string;
  stationName: string | null;
  fuelStationId: string | null;
  fuelStationName: string | null;
  fuelInvoiceId: string | null;
  fuelInvoiceNumber: string | null;
  notes: string | null;
}

export interface FuelStationRow {
  id: string;
  name: string;
  address: string | null;
  notes: string | null;
  isActive: boolean;
  createdAtUtc: string;
}

export interface FuelInvoiceRow {
  id: string;
  invoiceNumber: string;
  supplierName: string | null;
  issuedAtUtc: string;
  totalAmount: number;
  notes: string | null;
  createdAtUtc: string;
}

export interface FuelEfficiencySegment {
  vehicleId: string;
  plateNumber: string;
  previousFillUtc: string;
  currentFillUtc: string;
  previousOdometerKm: number | null;
  currentOdometerKm: number | null;
  deltaKm: number;
  litersForSegment: number;
  litersPer100Km: number | null;
}

export interface FuelAnomaly {
  kind: string;
  fuelLogId: string;
  vehicleId: string;
  plateNumber: string;
  filledAtUtc: string;
  detail: string;
  metricValue: number | null;
}

export interface FuelSpendSummary {
  vehicleId: string;
  plateNumber: string;
  totalLiters: number;
  totalCost: number;
  fillCount: number;
}

export interface FuelInsights {
  efficiencySegments: FuelEfficiencySegment[];
  anomalies: FuelAnomaly[];
  spendByVehicle: FuelSpendSummary[];
}

export interface Incident {
  id: string;
  vehicleId: string | null;
  driverId: string | null;
  personId: string | null;
  title: string;
  description: string | null;
  severity: number;
  occurredAtUtc: string;
  createdAtUtc: string;
}

export interface Organization {
  id: string;
  name: string;
  slug: string;
  isActive: boolean;
  subscriptionPlan: number;
  contactEmail: string | null;
  currencyCode: string;
  currencySymbol: string | null;
  settingsJson: string | null;
  createdAtUtc: string;
}

export interface TenantUser {
  id: string;
  email: string;
  fullName: string | null;
  roles: string[];
  driverId: string | null;
  personId: string | null;
}

export interface DashboardSummary {
  vehicles: number;
  drivers: number;
  openJobs: number;
  scheduledMaintenance: number;
  incidentsLast30Days: number;
  fuelCostLast30Days: number;
}

export interface LiveVehiclePin {
  vehicleId: string;
  plateNumber: string;
  latitude: number | null;
  longitude: number | null;
  lastGpsAtUtc: string | null;
  liveState: number;
  lastSpeedKph: number | null;
  /** Degrees clockwise from north (0–360), when telematics provides course. */
  lastHeadingDegrees: number | null;
  assignedDriverId: string | null;
  driverDisplayName: string | null;
}

export interface LivePersonPin {
  personId: string;
  firstName: string;
  lastName: string;
  latitude: number | null;
  longitude: number | null;
  lastGpsAtUtc: string | null;
  liveState: number;
  lastSpeedKph: number | null;
  lastHeadingDegrees: number | null;
}

export interface LiveFleetMapResponse {
  vehicles: LiveVehiclePin[];
  persons: LivePersonPin[];
}

export interface ExpiringDocumentItem {
  category: string;
  entityType: string;
  entityId: string;
  label: string;
  expiresAtUtc: string;
  isExpired: boolean;
}

export interface FleetAnalyticsOverview {
  vehiclesActiveLive: number;
  vehiclesIdleLive: number;
  vehiclesOfflineLive: number;
  averageDriverSafetyScore: number | null;
  averageDriverStarRating: number | null;
  totalDriverViolations: number;
  vehiclesOdometerPastMaintenanceThreshold: number;
  fuelCostLast30Days: number;
  fuelLitersLast30Days: number;
}

/** Mirrors API `SystemListCategory`. */
export enum SystemListCategory {
  VehicleColor = 0,
  Manufacturer = 1,
  VehicleModel = 2,
  ModelYear = 3,
  FuelType = 4,
  BodyStyle = 5,
  DriverLicenseClass = 6,
}

export interface SystemListItemOption {
  id: string;
  parentId: string | null;
  code: string | null;
  name: string;
  nameEn: string | null;
  yearValue: number | null;
  sortOrder: number;
}

export interface InsuranceCompanyRow {
  id: string;
  name: string;
  isActive: boolean;
  sortOrder: number;
}

export interface TrackPoint {
  latitude: number;
  longitude: number;
  recordedAtUtc: string;
  speedKph: number | null;
  /** Course over ground from device when present (degrees from north). */
  headingDegrees?: number | null;
}

/** Timeline pins for track playback (stops, idle, geofence, alerts). */
export interface VehiclePlaybackMarker {
  atUtc: string;
  kind: string;
  title: string;
  subtitle: string | null;
  latitude: number | null;
  longitude: number | null;
}

export interface LatLng {
  latitude: number;
  longitude: number;
}

export interface Geofence {
  id: string;
  name: string;
  description: string | null;
  ring: LatLng[];
  colorHex: string | null;
  isActive: boolean;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface GeofenceShape {
  id: string;
  name: string;
  colorHex: string | null;
  isActive: boolean;
  ring: LatLng[];
}

export interface GeofenceStaySegment {
  subjectKind: 'vehicle' | 'person';
  subjectId: string;
  displayName: string;
  geofenceId: string | null;
  geofenceName: string | null;
  enteredAtUtc: string;
  exitedAtUtc: string | null;
}

export interface GeofenceReportTrack {
  subjectKind: 'vehicle' | 'person';
  subjectId: string;
  label: string;
  points: TrackPoint[];
}

export interface GeofencingReport {
  geofences: GeofenceShape[];
  segments: GeofenceStaySegment[];
  tracks: GeofenceReportTrack[];
}

/** Row from `/api/tenant/reports/stop-periods` */
export interface StopPeriodRow {
  subjectKind: 'vehicle' | 'person';
  subjectId: string;
  displayName: string;
  startedAtUtc: string;
  endedAtUtc: string;
  latitude: number;
  longitude: number;
  durationSeconds: number;
  maxRadiusMeters: number;
}

/** Row from `/api/tenant/trips` */
export interface TripRow {
  id: string;
  vehicleId: string;
  plateNumber: string;
  startedAtUtc: string;
  endedAtUtc: string;
  startLatitude: number;
  startLongitude: number;
  endLatitude: number;
  endLongitude: number;
  distanceKm: number;
  durationSeconds: number;
  idleSeconds: number;
  maxSpeedKph: number | null;
  pointCount: number;
}

/** `GET /api/tenant/trips/{id}/timeline` */
export interface TripTimelineItem {
  kind: string;
  atUtc: string;
  endUtc: string | null;
  title: string;
  subtitle: string | null;
  latitude: number | null;
  longitude: number | null;
  durationSeconds: number | null;
  detail: string | null;
}

export interface TripTimelineHeader {
  id: string;
  vehicleId: string;
  plateNumber: string;
  startedAtUtc: string;
  endedAtUtc: string;
  distanceKm: number;
  durationSeconds: number;
  idleSeconds: number;
  maxSpeedKph: number | null;
  pointCount: number;
}

export interface TripTimelineResponse {
  trip: TripTimelineHeader;
  items: TripTimelineItem[];
}

export interface DriverBehaviorSummary {
  driverId: string | null;
  driverName: string | null;
  periodFromUtc: string;
  periodToUtcExclusive: string;
  avgScore: number | null;
  daysWithData: number;
  overspeedCount: number;
  harshBrakingCount: number;
  harshAccelerationCount: number;
  sharpCorneringCount: number;
  excessiveIdleMinutes: number;
  distanceKm: number;
  drivingTimeMinutes: number;
}

export interface DriverBehaviorLeaderboardRow {
  rank: number;
  driverId: string;
  driverName: string;
  avgScore: number;
  daysScored: number;
  distanceKm: number;
}

export interface DriverBehaviorAlert {
  id: string;
  driverId: string;
  driverName: string;
  vehicleId: string;
  plateNumber: string;
  alertType: number;
  occurredAtUtc: string;
  speedKph: number | null;
  metricValue: number | null;
  acknowledgedAtUtc: string | null;
}

export interface DriverBehaviorWeeklyDriverRow {
  driverId: string;
  driverName: string;
  avgScore: number;
  eventTotal: number;
  distanceKm: number;
}

export interface DriverBehaviorWeeklySlice {
  isoYear: number;
  isoWeek: number;
  weekStartUtc: string;
  weekEndUtcExclusive: string;
  rows: DriverBehaviorWeeklyDriverRow[];
}

/** Labels via i18n: `plan.${value}` */
export const subscriptionPlans = [{ value: 0 }, { value: 1 }, { value: 2 }] as const;

export const vehicleStatuses = [{ value: 0 }, { value: 1 }, { value: 2 }] as const;

/** Telemetry presence: Active / Idle / Offline — labels `vehicleLiveState.${value}` */
export const vehicleLiveStates = [{ value: 0 }, { value: 1 }, { value: 2 }] as const;

export const fuelTypes = [
  { value: 0 },
  { value: 1 },
  { value: 2 },
  { value: 3 },
  { value: 4 },
  { value: 5 },
  { value: 6 },
  { value: 7 },
  { value: 8 },
  { value: 9 },
] as const;

export const bodyStyles = [
  { value: 0 },
  { value: 1 },
  { value: 2 },
  { value: 3 },
  { value: 4 },
  { value: 5 },
  { value: 6 },
  { value: 7 },
  { value: 8 },
  { value: 9 },
  { value: 10 },
  { value: 11 },
  { value: 12 },
  { value: 13 },
  { value: 14 },
] as const;

export const transmissionTypes = [{ value: 0 }, { value: 1 }, { value: 2 }, { value: 3 }, { value: 4 }, { value: 5 }] as const;

export const fleetJobStatuses = [{ value: 0 }, { value: 1 }, { value: 2 }, { value: 3 }] as const;

export const maintenanceTypes = [{ value: 0 }, { value: 1 }, { value: 2 }, { value: 3 }] as const;

export const maintenanceStatuses = [{ value: 0 }, { value: 1 }, { value: 2 }, { value: 3 }] as const;

export const incidentSeverities = [{ value: 0 }, { value: 1 }, { value: 2 }, { value: 3 }] as const;

/** FleetAlertChannels flags — aligns with API enum. */
export const FleetAlertChannels = {
  None: 0,
  Log: 1,
  Email: 2,
  Sms: 4,
  Push: 8,
  WhatsApp: 16,
} as const;

/** FleetAlertRuleType enum values from API. */
export const fleetAlertRuleTypeValues = [0, 1, 2, 3, 4, 5, 6, 7] as const;

export interface FleetAlertRule {
  id: string;
  name: string;
  isEnabled: boolean;
  ruleType: number;
  parametersJson: string;
  channels: number;
  cooldownMinutes: number;
  recipientEmails: string | null;
  recipientPhones: string | null;
  vehicleIdsJson: string | null;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface FleetAlertEventRow {
  id: string;
  ruleId: string;
  ruleName: string;
  vehicleId: string;
  vehiclePlate: string;
  ruleType: number;
  firedAtUtc: string;
  title: string;
  detail: string | null;
  channelsDispatched: number;
  dispatchLog: string | null;
}
