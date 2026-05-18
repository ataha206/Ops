using FleetManagement.Api;
using FleetManagement.Api.Alerts;
using FleetManagement.Api.Services;
using FleetManagement.Api.Telematics;
using FleetManagement.Application.Abstractions;
using FleetManagement.Domain.Entities;
using FleetManagement.Domain.Enums;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FleetManagement.Api.Controllers;

/// <summary>Mobile field app: jobs and activity for linked <see cref="Person"/> and/or fleet <see cref="Driver"/>; vehicle telemetry only when a driver (vehicle) link exists.</summary>
[Authorize(Policy = "TenantDriver")]
[ApiController]
[Route("api/tenant/driver")]
public sealed class DriverPortalController : ControllerBase
{
    public const int MaxTelemetryPointsPerRequest = 120;

    private readonly FleetDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly VehicleGpsIngestionService _gpsIngestion;
    private readonly PersonGpsIngestionService _personGpsIngestion;
    private readonly FleetAlertEvaluationService _alerts;
    private readonly IWebHostEnvironment _env;
    private readonly JobUploadsOptions _uploads;

    public DriverPortalController(
        FleetDbContext db,
        ITenantContext tenant,
        VehicleGpsIngestionService gpsIngestion,
        PersonGpsIngestionService personGpsIngestion,
        FleetAlertEvaluationService alerts,
        IWebHostEnvironment env,
        IOptions<JobUploadsOptions> uploads)
    {
        _db = db;
        _tenant = tenant;
        _gpsIngestion = gpsIngestion;
        _personGpsIngestion = personGpsIngestion;
        _alerts = alerts;
        _env = env;
        _uploads = uploads.Value;
    }

    /// <summary><c>personId</c> = field app profile; <c>driverId</c> = fleet driver / assigned vehicles (optional).</summary>
    public sealed record FieldMeDto(
        Guid? PersonId,
        Guid? DriverId,
        string FirstName,
        string LastName,
        IReadOnlyList<DriverVehicleDto> AssignedVehicles);

    public sealed record DriverVehicleDto(Guid Id, string PlateNumber, string? TelematicsImei);

    public sealed record PostTelemetryRequest(
        Guid? VehicleId,
        IReadOnlyList<TelemetryPointDto> Points);

    public sealed record TelemetryPointDto(
        DateTime RecordedAtUtc,
        double Latitude,
        double Longitude,
        int? SpeedKph,
        double? HeadingDegrees,
        int? BatteryPercent);

    private bool TryGetFieldTenant(out Guid tenantId, out Guid? personId, out Guid? driverId)
    {
        personId = _tenant.PersonId;
        driverId = _tenant.DriverId;
        if (_tenant.TenantId is not { } tid)
        {
            tenantId = default;
            return false;
        }

        tenantId = tid;
        return personId.HasValue || driverId.HasValue;
    }

    private static bool JobMatchesActor(FleetJob j, Guid? personId, Guid? driverId) =>
        (personId.HasValue && j.PersonId == personId)
        || (driverId.HasValue && j.DriverId == driverId);

    [HttpGet("me")]
    public async Task<ActionResult<FieldMeDto>> Me(CancellationToken cancellationToken)
    {
        if (!TryGetFieldTenant(out var tenantId, out var personId, out var driverId))
            return Unauthorized();

        string first;
        string last;
        if (personId.HasValue)
        {
            var person = await _db.Persons.AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == personId.Value && p.TenantId == tenantId, cancellationToken);
            if (person == null)
                return Forbid();
            first = person.FirstName;
            last = person.LastName;
        }
        else
        {
            var driver = await _db.Drivers.AsNoTracking()
                .FirstOrDefaultAsync(d => d.Id == driverId!.Value && d.TenantId == tenantId, cancellationToken);
            if (driver == null)
                return Forbid();
            first = driver.FirstName;
            last = driver.LastName;
        }

        IReadOnlyList<DriverVehicleDto> vehicles;
        if (driverId.HasValue)
        {
            vehicles = await _db.Vehicles.AsNoTracking()
                .Where(v => v.TenantId == tenantId && v.AssignedDriverId == driverId)
                .OrderBy(v => v.PlateNumber)
                .Select(v => new DriverVehicleDto(v.Id, v.PlateNumber, v.TelematicsImei))
                .ToListAsync(cancellationToken);
        }
        else
        {
            vehicles = Array.Empty<DriverVehicleDto>();
        }

        return Ok(new FieldMeDto(personId, driverId, first, last, vehicles));
    }

    [HttpGet("jobs")]
    public async Task<ActionResult<IReadOnlyList<FleetJobsController.FleetJobDto>>> MyJobs(
        CancellationToken cancellationToken)
    {
        if (!TryGetFieldTenant(out _, out var personId, out var driverId))
            return Unauthorized();

        var items = await _db.FleetJobs
            .AsNoTracking()
            .Where(j => JobMatchesActor(j, personId, driverId)
                        && j.Status != FleetJobStatus.Completed
                        && j.Status != FleetJobStatus.Cancelled)
            .OrderBy(j => j.ScheduledAtUtc ?? j.CreatedAtUtc)
            .ThenBy(j => j.CreatedAtUtc)
            .Select(j => new FleetJobsController.FleetJobDto(
                j.Id,
                j.Title,
                j.Description,
                j.VehicleId,
                j.DriverId,
                j.PersonId,
                j.Status,
                j.ScheduledAtUtc,
                j.DeadlineAtUtc,
                j.CompletedAtUtc,
                j.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return Ok(items);
    }

    public sealed record DriverJobDetailDto(
        FleetJobsController.FleetJobDto Job,
        IReadOnlyList<FleetJobsController.FleetJobActivityDto> Activities);

    [HttpGet("jobs/{id:guid}")]
    public async Task<ActionResult<DriverJobDetailDto>> GetMyJob(Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetFieldTenant(out var tenantId, out var personId, out var driverId))
            return Unauthorized();

        var job = await _db.FleetJobs.AsNoTracking()
            .FirstOrDefaultAsync(
                j => j.Id == id && j.TenantId == tenantId && JobMatchesActor(j, personId, driverId),
                cancellationToken);
        if (job == null)
            return NotFound();

        var dto = new FleetJobsController.FleetJobDto(
            job.Id,
            job.Title,
            job.Description,
            job.VehicleId,
            job.DriverId,
            job.PersonId,
            job.Status,
            job.ScheduledAtUtc,
            job.DeadlineAtUtc,
            job.CompletedAtUtc,
            job.CreatedAtUtc);

        var activities = await _db.FleetJobActivities.AsNoTracking()
            .Where(a => a.FleetJobId == id)
            .OrderBy(a => a.OccurredAtUtc)
            .Select(a => new FleetJobsController.FleetJobActivityDto(
                a.Id,
                (int)a.Type,
                a.OccurredAtUtc,
                a.Latitude,
                a.Longitude,
                a.PreviousStatus.HasValue ? (int)a.PreviousStatus.Value : null,
                a.NewStatus.HasValue ? (int)a.NewStatus.Value : null,
                a.NoteText,
                a.MediaUrl,
                a.MediaMimeType,
                a.OriginalFileName))
            .ToListAsync(cancellationToken);

        return Ok(new DriverJobDetailDto(dto, activities));
    }

    public sealed record PatchJobStatusRequest(
        FleetJobStatus Status,
        double? Latitude,
        double? Longitude,
        DateTime? OccurredAtUtc);

    [HttpPatch("jobs/{id:guid}/status")]
    public async Task<ActionResult<FleetJobsController.FleetJobDto>> PatchMyJobStatus(
        Guid id,
        [FromBody] PatchJobStatusRequest body,
        CancellationToken cancellationToken)
    {
        if (!TryGetFieldTenant(out var tenantId, out var personId, out var driverId))
            return Unauthorized();

        var now = DateTime.UtcNow;
        var occurred = body.OccurredAtUtc ?? now;
        if (occurred > now.AddMinutes(2))
            return BadRequest("occurredAtUtc is too far in the future.");
        if (occurred < now.AddDays(-2))
            return BadRequest("occurredAtUtc is too old.");

        var job = await _db.FleetJobs.FirstOrDefaultAsync(
            j => j.Id == id && j.TenantId == tenantId && JobMatchesActor(j, personId, driverId),
            cancellationToken);
        if (job == null)
            return NotFound();

        var prev = job.Status;
        if (prev != body.Status)
        {
            job.Status = body.Status;
            if (body.Status == FleetJobStatus.Completed)
                job.CompletedAtUtc = occurred;
            else if (prev == FleetJobStatus.Completed)
                job.CompletedAtUtc = null;

            _db.FleetJobActivities.Add(new FleetJobActivity
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                FleetJobId = job.Id,
                DriverId = personId.HasValue ? null : driverId,
                PersonId = personId,
                Type = FleetJobActivityType.StatusChanged,
                OccurredAtUtc = occurred,
                Latitude = body.Latitude,
                Longitude = body.Longitude,
                PreviousStatus = prev,
                NewStatus = body.Status
            });
            await _db.SaveChangesAsync(cancellationToken);
        }

        return Ok(new FleetJobsController.FleetJobDto(
            job.Id,
            job.Title,
            job.Description,
            job.VehicleId,
            job.DriverId,
            job.PersonId,
            job.Status,
            job.ScheduledAtUtc,
            job.DeadlineAtUtc,
            job.CompletedAtUtc,
            job.CreatedAtUtc));
    }

    public sealed record PostJobNoteRequest(
        string Text,
        double? Latitude,
        double? Longitude,
        DateTime? OccurredAtUtc);

    [HttpPost("jobs/{id:guid}/note")]
    public async Task<ActionResult<FleetJobsController.FleetJobActivityDto>> PostMyJobNote(
        Guid id,
        [FromBody] PostJobNoteRequest body,
        CancellationToken cancellationToken)
    {
        if (!TryGetFieldTenant(out var tenantId, out var personId, out var driverId))
            return Unauthorized();
        if (string.IsNullOrWhiteSpace(body.Text))
            return BadRequest("Text is required.");

        var now = DateTime.UtcNow;
        var occurred = body.OccurredAtUtc ?? now;
        if (occurred > now.AddMinutes(2))
            return BadRequest("occurredAtUtc is too far in the future.");

        var job = await _db.FleetJobs.AsNoTracking()
            .FirstOrDefaultAsync(
                j => j.Id == id && j.TenantId == tenantId && JobMatchesActor(j, personId, driverId),
                cancellationToken);
        if (job == null)
            return NotFound();

        var text = body.Text.Trim();
        if (text.Length > 4000)
            return BadRequest("Note is too long.");

        var row = new FleetJobActivity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FleetJobId = id,
            DriverId = personId.HasValue ? null : driverId,
            PersonId = personId,
            Type = FleetJobActivityType.NoteAdded,
            OccurredAtUtc = occurred,
            Latitude = body.Latitude,
            Longitude = body.Longitude,
            NoteText = text
        };
        _db.FleetJobActivities.Add(row);
        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new FleetJobsController.FleetJobActivityDto(
            row.Id,
            (int)row.Type,
            row.OccurredAtUtc,
            row.Latitude,
            row.Longitude,
            null,
            null,
            row.NoteText,
            row.MediaUrl,
            row.MediaMimeType,
            row.OriginalFileName));
    }

    public sealed class PostJobMediaForm
    {
        public IFormFile File { get; set; } = null!;
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public DateTime? OccurredAtUtc { get; set; }
    }

    [RequestFormLimits(MultipartBodyLengthLimit = 104_857_600)]
    [HttpPost("jobs/{id:guid}/media")]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<FleetJobsController.FleetJobActivityDto>> PostMyJobMedia(
        Guid id,
        [FromForm] PostJobMediaForm form,
        CancellationToken cancellationToken)
    {
        if (!TryGetFieldTenant(out var tenantId, out var personId, out var driverId))
            return Unauthorized();
        if (form.File.Length == 0)
            return BadRequest("File is required.");

        var now = DateTime.UtcNow;
        var occurred = form.OccurredAtUtc ?? now;
        if (occurred > now.AddMinutes(2))
            return BadRequest("occurredAtUtc is too far in the future.");

        var job = await _db.FleetJobs.AsNoTracking()
            .FirstOrDefaultAsync(
                j => j.Id == id && j.TenantId == tenantId && JobMatchesActor(j, personId, driverId),
                cancellationToken);
        if (job == null)
            return NotFound();

        var mime = form.File.ContentType ?? "";
        if (!mime.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
            && !mime.StartsWith("video/", StringComparison.OrdinalIgnoreCase))
            return BadRequest("Only image or video files are allowed.");

        var ext = Path.GetExtension(form.File.FileName);
        if (string.IsNullOrEmpty(ext) || ext.Length > 16)
            ext = mime.StartsWith("video/", StringComparison.OrdinalIgnoreCase) ? ".mp4" : ".jpg";

        var stored = $"{Guid.NewGuid():N}{ext}";
        var prefix = _uploads.RequestPath.TrimEnd('/');
        var relativeUrl = $"{prefix}/{tenantId:N}/{id:N}/{stored}";
        var dir = Path.Combine(_env.ContentRootPath, _uploads.RootFolder, tenantId.ToString("N"), id.ToString("N"));
        Directory.CreateDirectory(dir);
        var fullPath = Path.Combine(dir, stored);
        await using (var fs = System.IO.File.Create(fullPath))
        {
            await form.File.CopyToAsync(fs, cancellationToken);
        }

        var row = new FleetJobActivity
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FleetJobId = id,
            DriverId = personId.HasValue ? null : driverId,
            PersonId = personId,
            Type = FleetJobActivityType.MediaAttached,
            OccurredAtUtc = occurred,
            Latitude = form.Latitude,
            Longitude = form.Longitude,
            MediaUrl = relativeUrl,
            MediaMimeType = string.IsNullOrWhiteSpace(mime) ? null : mime,
            OriginalFileName = form.File.FileName.Length > 256
                ? form.File.FileName[..256]
                : form.File.FileName
        };
        _db.FleetJobActivities.Add(row);
        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new FleetJobsController.FleetJobActivityDto(
            row.Id,
            (int)row.Type,
            row.OccurredAtUtc,
            row.Latitude,
            row.Longitude,
            null,
            null,
            row.NoteText,
            row.MediaUrl,
            row.MediaMimeType,
            row.OriginalFileName));
    }

    [HttpGet("trips")]
    public async Task<ActionResult<IReadOnlyList<TripsController.TripRowDto>>> MyTrips(
        [FromQuery] DateTime fromUtc,
        [FromQuery] DateTime toUtc,
        CancellationToken cancellationToken)
    {
        const int maxRangeDays = 31;
        if (!TryGetFieldTenant(out var tenantId, out _, out var driverId))
            return Unauthorized();
        if (driverId is not { } dId)
            return Ok(Array.Empty<TripsController.TripRowDto>());

        if (toUtc <= fromUtc)
            return BadRequest("toUtc must be after fromUtc.");
        if ((toUtc - fromUtc).TotalDays > maxRangeDays)
            return BadRequest($"Range must not exceed {maxRangeDays} days.");

        var vidList = await _db.Vehicles.AsNoTracking()
            .Where(v => v.TenantId == tenantId && v.AssignedDriverId == dId)
            .Select(v => v.Id)
            .ToListAsync(cancellationToken);

        if (vidList.Count == 0)
            return Ok(Array.Empty<TripsController.TripRowDto>());

        var dtos = await (
            from t in _db.VehicleTrips.AsNoTracking()
            join v in _db.Vehicles.AsNoTracking() on t.VehicleId equals v.Id
            where vidList.Contains(t.VehicleId)
                  && t.StartedAtUtc < toUtc
                  && t.EndedAtUtc > fromUtc
            orderby t.StartedAtUtc descending
            select new TripsController.TripRowDto(
                t.Id,
                t.VehicleId,
                v.PlateNumber,
                t.StartedAtUtc,
                t.EndedAtUtc,
                t.StartLatitude,
                t.StartLongitude,
                t.EndLatitude,
                t.EndLongitude,
                t.DistanceKm,
                t.DurationSeconds,
                t.IdleSeconds,
                t.MaxSpeedKph,
                t.PointCount)).ToListAsync(cancellationToken);

        return Ok(dtos);
    }

    [HttpGet("incidents")]
    public async Task<ActionResult<IReadOnlyList<IncidentsController.IncidentDto>>> MyIncidents(
        CancellationToken cancellationToken)
    {
        if (!TryGetFieldTenant(out _, out var personId, out var driverId))
            return Unauthorized();

        var items = await _db.Incidents
            .AsNoTracking()
            .Where(i =>
                (personId.HasValue && i.PersonId == personId)
                || (driverId.HasValue && i.DriverId == driverId))
            .OrderByDescending(i => i.OccurredAtUtc)
            .Select(i => new IncidentsController.IncidentDto(
                i.Id,
                i.VehicleId,
                i.DriverId,
                i.PersonId,
                i.Title,
                i.Description,
                i.Severity,
                i.OccurredAtUtc,
                i.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return Ok(items);
    }

    [HttpGet("fuel")]
    public async Task<ActionResult<IReadOnlyList<FuelLogsController.FuelLogDto>>> MyFuelLogs(
        CancellationToken cancellationToken)
    {
        if (!TryGetFieldTenant(out var tenantId, out _, out var driverId))
            return Unauthorized();
        if (driverId is not { } dId)
            return Ok(Array.Empty<FuelLogsController.FuelLogDto>());

        var vehicleIds = await _db.Vehicles.AsNoTracking()
            .Where(v => v.TenantId == tenantId && v.AssignedDriverId == dId)
            .Select(v => v.Id)
            .ToListAsync(cancellationToken);

        if (vehicleIds.Count == 0)
            return Ok(Array.Empty<FuelLogsController.FuelLogDto>());

        var items = await (
                from f in _db.FuelLogs.AsNoTracking()
                join v in _db.Vehicles.AsNoTracking() on f.VehicleId equals v.Id
                join fs in _db.FuelStations.AsNoTracking() on f.FuelStationId equals fs.Id into fsG
                from fs in fsG.DefaultIfEmpty()
                join inv in _db.FuelInvoices.AsNoTracking() on f.FuelInvoiceId equals inv.Id into invG
                from inv in invG.DefaultIfEmpty()
                where vehicleIds.Contains(f.VehicleId)
                orderby f.FilledAtUtc descending
                select new FuelLogsController.FuelLogDto(
                    f.Id,
                    f.VehicleId,
                    v.PlateNumber,
                    f.Liters,
                    f.Cost,
                    f.Liters > 0 ? f.Cost / f.Liters : null,
                    f.OdometerKm,
                    f.FilledAtUtc,
                    f.StationName,
                    f.FuelStationId,
                    fs != null ? fs.Name : null,
                    f.FuelInvoiceId,
                    inv != null ? inv.InvoiceNumber : null,
                    f.Notes))
            .ToListAsync(cancellationToken);

        return Ok(items);
    }

    [HttpPost("telemetry")]
    public async Task<ActionResult<int>> PostTelemetry(
        [FromBody] PostTelemetryRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetFieldTenant(out var tenantId, out var personId, out var driverId))
            return Unauthorized();

        if (request.Points.Count == 0)
            return BadRequest("No points.");
        if (request.Points.Count > MaxTelemetryPointsPerRequest)
            return BadRequest($"At most {MaxTelemetryPointsPerRequest} points per request.");

        var now = DateTime.UtcNow;
        foreach (var p in request.Points)
        {
            if (p.RecordedAtUtc > now.AddMinutes(10))
                return BadRequest("RecordedAtUtc too far in the future.");
            if (p.RecordedAtUtc < now.AddDays(-2))
                return BadRequest("RecordedAtUtc too old (max ~2 days).");
        }

        var records = request.Points
            .OrderBy(p => p.RecordedAtUtc)
            .Select(p => new TeltonikaGpsRecord(
                p.Latitude,
                p.Longitude,
                p.RecordedAtUtc,
                p.SpeedKph,
                p.HeadingDegrees,
                p.BatteryPercent))
            .ToList();

        if (request.VehicleId is { } vehicleId)
        {
            if (driverId is not { } dId)
                return BadRequest("Vehicle telemetry requires a fleet driver link on your user account.");

            var vehicle = await _db.Vehicles
                .FirstOrDefaultAsync(
                    v => v.Id == vehicleId && v.TenantId == tenantId && v.AssignedDriverId == dId,
                    cancellationToken);
            if (vehicle == null)
                return BadRequest("Vehicle not found or not assigned to you.");

            var n = await _gpsIngestion.IngestAsync(_db, _alerts, vehicle, records, cancellationToken);
            return Ok(n);
        }

        if (personId is not { } pId)
            return BadRequest("Person GPS requires a person link on your user account, or send a vehicle id for driver telemetry.");

        var person = await _db.Persons
            .FirstOrDefaultAsync(p => p.Id == pId && p.TenantId == tenantId, cancellationToken);
        if (person == null)
            return BadRequest("Person not found.");

        var pn = await _personGpsIngestion.IngestAsync(_db, person, records, cancellationToken);
        return Ok(pn);
    }
}
