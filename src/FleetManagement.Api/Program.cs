using System.IdentityModel.Tokens.Jwt;
using System.Text;
using FleetManagement.Api;
using FleetManagement.Api.Alerts;
using FleetManagement.Api.LiveKit;
using FleetManagement.Api.Services;
using FleetManagement.Api.Telemetry;
using FleetManagement.Api.Telematics;
using FleetManagement.Application.Security;
using FleetManagement.Infrastructure;
using FleetManagement.Infrastructure.Auth;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<TeltonikaListenerOptions>(builder.Configuration.GetSection(TeltonikaListenerOptions.SectionName));
builder.Services.Configure<TripEngineOptions>(builder.Configuration.GetSection(TripEngineOptions.SectionName));
builder.Services.Configure<DriverBehaviorOptions>(builder.Configuration.GetSection(DriverBehaviorOptions.SectionName));
builder.Services.Configure<FleetAlertOptions>(builder.Configuration.GetSection(FleetAlertOptions.SectionName));
builder.Services.Configure<LiveKitOptions>(builder.Configuration.GetSection(LiveKitOptions.SectionName));
builder.Services.Configure<JobUploadsOptions>(builder.Configuration.GetSection(JobUploadsOptions.SectionName));
builder.Services.AddSingleton<LiveKitTokenService>();
builder.Services.AddHostedService<TeltonikaTcpListenerHostedService>();
builder.Services.AddScoped<TripProcessingService>();
builder.Services.AddScoped<TripTimelineService>();
builder.Services.AddHostedService<TripReconstructionHostedService>();
builder.Services.AddScoped<DriverBehaviorProcessingService>();
builder.Services.AddHostedService<DriverBehaviorHostedService>();
builder.Services.AddScoped<FleetAlertNotificationDispatcher>();
builder.Services.AddScoped<FleetAlertEvaluationService>();
builder.Services.AddHostedService<FleetAlertMonitorHostedService>();
builder.Services.AddScoped<FuelInsightsService>();
builder.Services.AddScoped<VehicleGpsIngestionService>();
builder.Services.AddScoped<PersonGpsIngestionService>();

builder.Services.AddFleetInfrastructure(builder.Configuration);
builder.Services.AddControllers();

builder.Services.AddCors(options =>
{
    options.AddPolicy("spa", policy =>
    {
        if (builder.Environment.IsDevelopment())
        {
            // Angular (4200) + Flutter Web (random port), other local front-ends during dev.
            policy
                .SetIsOriginAllowed(static origin =>
                {
                    if (string.IsNullOrWhiteSpace(origin)) return false;
                    if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri)) return false;
                    if (string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase)
                        || uri.Host == "127.0.0.1")
                        return true;
                    // ng serve --host 0.0.0.0: open from http://192.168.x.x:4200 on the LAN.
                    return DevelopmentCors.IsPrivateLanHost(uri.Host);
                })
                .AllowAnyHeader()
                .AllowAnyMethod();
        }
        else
        {
            policy.WithOrigins(
                    "http://localhost:4200",
                    "https://localhost:4200")
                .AllowAnyHeader()
                .AllowAnyMethod();
        }
    });
});

var jwtSection = builder.Configuration.GetSection(JwtOptions.SectionName);
var jwt = jwtSection.Get<JwtOptions>() ?? throw new InvalidOperationException("Jwt configuration section is missing.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(2),
            RoleClaimType = "role",
            NameClaimType = JwtRegisteredClaimNames.Sub
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("Platform", p => p.RequireRole(AppRoles.PlatformAdmin));

    options.AddPolicy("TenantAdmin", p => p.RequireAssertion(ctx =>
        ctx.User.IsInRole(AppRoles.TenantAdmin)
        && Guid.TryParse(ctx.User.FindFirst("tenant_id")?.Value, out _)));

    options.AddPolicy("TenantUser", p => p.RequireAssertion(ctx =>
        Guid.TryParse(ctx.User.FindFirst("tenant_id")?.Value, out _)
        && (ctx.User.IsInRole(AppRoles.TenantAdmin) || ctx.User.IsInRole(AppRoles.TenantMember))));

    options.AddPolicy("TenantDriver", p => p.RequireAssertion(ctx =>
        Guid.TryParse(ctx.User.FindFirst("tenant_id")?.Value, out _)
        && (Guid.TryParse(ctx.User.FindFirst("driver_id")?.Value, out _)
            || Guid.TryParse(ctx.User.FindFirst("person_id")?.Value, out _))
        && (ctx.User.IsInRole(AppRoles.TenantAdmin) || ctx.User.IsInRole(AppRoles.TenantMember))));
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    // Nested controller DTOs share short names (e.g. LatLngDto, TrackPointDto); default schema ids collide → 500 on /swagger/v1/swagger.json.
    c.CustomSchemaIds(type => (type.FullName ?? type.Name).Replace('+', '.'));
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Rocaf Fleet API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Use: Bearer {your JWT}"
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseHttpsRedirection();
}
app.UseCors("spa");
var uploadOpts = app.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<JobUploadsOptions>>().Value;
var uploadRoot = Path.Combine(app.Environment.ContentRootPath, uploadOpts.RootFolder);
Directory.CreateDirectory(uploadRoot);
var uploadReqPath = uploadOpts.RequestPath;
if (string.IsNullOrEmpty(uploadReqPath) || uploadReqPath[0] != '/')
    throw new InvalidOperationException("JobUploads:RequestPath must start with '/'.");
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadRoot),
    RequestPath = uploadReqPath
});
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

await DbSeeder.SeedAsync(app.Services);

app.Run();
