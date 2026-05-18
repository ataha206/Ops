import { Routes } from '@angular/router';
import {
  authGuard,
  platformGuard,
  tenantAdminGuard,
  tenantGuard,
} from './core/guards';

export const routes: Routes = [
  {
    path: 'login',
    loadComponent: () =>
      import('./pages/login/login.component').then((m) => m.LoginComponent),
  },
  {
    path: 'platform',
    canActivate: [authGuard, platformGuard],
    loadComponent: () =>
      import('./shell/platform-shell.component').then((m) => m.PlatformShellComponent),
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'tenants' },
      {
        path: 'tenants',
        loadComponent: () =>
          import('./pages/platform/tenant-list.component').then((m) => m.TenantListComponent),
      },
    ],
  },
  {
    path: 'app',
    canActivate: [authGuard, tenantGuard],
    loadComponent: () =>
      import('./shell/tenant-shell.component').then((m) => m.TenantShellComponent),
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      {
        path: 'dashboard',
        loadComponent: () =>
          import('./pages/tenant/dashboard.component').then((m) => m.DashboardComponent),
      },
      {
        path: 'fleet-map',
        loadComponent: () =>
          import('./pages/tenant/fleet-map.component').then((m) => m.FleetMapComponent),
      },
      {
        path: 'vehicle-track',
        loadComponent: () =>
          import('./pages/tenant/vehicle-track.component').then((m) => m.VehicleTrackComponent),
      },
      {
        path: 'geofencing',
        loadComponent: () =>
          import('./pages/tenant/geofencing-report.component').then((m) => m.GeofencingReportComponent),
      },
      {
        path: 'stop-periods',
        loadComponent: () =>
          import('./pages/tenant/stop-periods-report.component').then((m) => m.StopPeriodsReportComponent),
      },
      {
        path: 'trips',
        loadComponent: () =>
          import('./pages/tenant/trips-report.component').then((m) => m.TripsReportComponent),
      },
      {
        path: 'geofences',
        canActivate: [tenantAdminGuard],
        loadComponent: () =>
          import('./pages/tenant/geofences.component').then((m) => m.GeofencesComponent),
      },
      {
        path: 'documents-expiring',
        loadComponent: () =>
          import('./pages/tenant/documents-expiring.component').then((m) => m.DocumentsExpiringComponent),
      },
      {
        path: 'analytics',
        loadComponent: () =>
          import('./pages/tenant/analytics-overview.component').then((m) => m.AnalyticsOverviewComponent),
      },
      {
        path: 'driver-behavior',
        loadComponent: () =>
          import('./pages/tenant/driver-behavior.component').then((m) => m.DriverBehaviorComponent),
      },
      {
        path: 'fleet-alerts',
        loadComponent: () =>
          import('./pages/tenant/fleet-alerts.component').then((m) => m.FleetAlertsComponent),
      },
      {
        path: 'vehicles',
        loadComponent: () =>
          import('./pages/tenant/vehicles.component').then((m) => m.VehiclesComponent),
      },
      {
        path: 'vehicle-health',
        loadComponent: () =>
          import('./pages/tenant/vehicle-health.component').then((m) => m.VehicleHealthComponent),
      },
      {
        path: 'drivers',
        loadComponent: () =>
          import('./pages/tenant/drivers.component').then((m) => m.DriversComponent),
      },
      {
        path: 'persons',
        loadComponent: () =>
          import('./pages/tenant/persons.component').then((m) => m.PersonsComponent),
      },
      {
        path: 'ptt',
        loadComponent: () =>
          import('./pages/tenant/push-to-talk.component').then((m) => m.PushToTalkComponent),
      },
      {
        path: 'jobs',
        loadComponent: () =>
          import('./pages/tenant/jobs.component').then((m) => m.JobsComponent),
      },
      {
        path: 'maintenance',
        loadComponent: () =>
          import('./pages/tenant/maintenance.component').then((m) => m.MaintenanceComponent),
      },
      {
        path: 'fuel',
        loadComponent: () =>
          import('./pages/tenant/fuel.component').then((m) => m.FuelComponent),
      },
      {
        path: 'incidents',
        loadComponent: () =>
          import('./pages/tenant/incidents.component').then((m) => m.IncidentsComponent),
      },
      {
        path: 'organization',
        loadComponent: () =>
          import('./pages/tenant/organization.component').then((m) => m.OrganizationComponent),
      },
      {
        path: 'users',
        canActivate: [tenantAdminGuard],
        loadComponent: () =>
          import('./pages/tenant/users.component').then((m) => m.UsersComponent),
      },
    ],
  },
  { path: '', pathMatch: 'full', redirectTo: 'login' },
  { path: '**', redirectTo: 'login' },
];
