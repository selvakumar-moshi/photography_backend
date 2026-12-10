using System.Text;
using Amazon.S3;
using DotNetEnv;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using Photo.Admin.Backend.Configuration;
using Photo.Admin.Backend.Interface;
using Photo.Admin.Backend.Middleware;
using Photo.Admin.Backend.Models;
using Photo.Admin.Backend.Models.Response;
using Photo.Admin.Backend.Services;

// Load .env file if it exists
var envPath = Path.Combine(Directory.GetCurrentDirectory(), ".env");
if (File.Exists(envPath))
{
    Env.Load(envPath);
}

var builder = WebApplication.CreateBuilder(args);

// ========== JWT Configuration with Multiple Issuers/Audiences ==========
var jwtSettings = builder.Configuration.GetSection("JwtSettings");
builder.Services.Configure<JwtSettings>(jwtSettings);

// Read values from configuration
var secret = jwtSettings["Secret"] ?? throw new InvalidOperationException("JWT Secret is missing in configuration.");

// Get issuers from configuration (support both array and comma-separated string)
var issuers = new List<string>();
var issuersArray = builder.Configuration.GetSection("JwtSettings:Issuers").Get<string[]>();
if (issuersArray != null && issuersArray.Length > 0)
{
    issuers.AddRange(issuersArray);
}
else
{
    // Fallback to comma-separated string format
    var issuersString = jwtSettings["Issuers"] ?? jwtSettings["Issuer"] ?? "http://localhost:5297";
    issuers.AddRange(issuersString.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()));
}

// Get audiences from configuration (support both array and comma-separated string)
var audiences = new List<string>();
var audiencesArray = builder.Configuration.GetSection("JwtSettings:Audiences").Get<string[]>();
if (audiencesArray != null && audiencesArray.Length > 0)
{
    audiences.AddRange(audiencesArray);
}
else
{
    // Fallback to comma-separated string format
    var audiencesString = jwtSettings["Audiences"] ?? jwtSettings["Audience"] ?? "http://localhost:3000";
    audiences.AddRange(audiencesString.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()));
}

var expiryMinutes = int.Parse(jwtSettings["ExpiryMinutes"] ?? "480");

// Validate secret
if (secret.Length < 32)
{
    throw new InvalidOperationException($"JWT Secret must be at least 32 characters. Current: {secret.Length}");
}

// Log the configuration
Console.WriteLine($"=== JWT Configuration ===");
Console.WriteLine($"Secret Length: {secret.Length} characters");
Console.WriteLine($"Issuers: {string.Join(", ", issuers)}");
Console.WriteLine($"Audiences: {string.Join(", ", audiences)}");
Console.WriteLine($"Expiry Minutes: {expiryMinutes}");
Console.WriteLine($"=========================");

// Create and register JwtSettings
var jwtSettingsObj = new JwtSettings
{
    Secret = secret,
    Issuers = issuers,
    Audiences = audiences,
    ExpiryMinutes = expiryMinutes
};

// Register JwtSettings as singleton
builder.Services.AddSingleton(jwtSettingsObj);

builder.Services.Configure<JwtSettings>(options =>
{
    options.Secret = secret;
    options.Issuers = issuers;
    options.Audiences = audiences;
    options.ExpiryMinutes = expiryMinutes;
});

var key = Encoding.UTF8.GetBytes(secret);

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = false;
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(key),
        ValidateIssuer = true,
        ValidIssuers = issuers, // Multiple issuers supported
        ValidateAudience = true,
        ValidAudiences = audiences, // Multiple audiences supported
        ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero
    };
    options.Events = new JwtBearerEvents
    {
        OnAuthenticationFailed = context =>
        {
            Console.WriteLine($"Authentication failed: {context.Exception.Message}");
            if (context.Exception.GetType() == typeof(SecurityTokenExpiredException))
            {
                context.Response.Headers["Token-Expired"] = "true";
            }
            return Task.CompletedTask;
        },
        // Signature and lifetime are valid; also require the token's session to still be current
        // (changing or resetting the password ends all earlier sessions).
        OnTokenValidated = SessionValidator.ValidateAsync
    };
});

builder.Services.AddAuthorization();
// ========================================

// ========== MVC / JSON / validation ==========
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Return model-validation failures in the same ApiResponse envelope as every other error
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var errors = context.ModelState
            .Where(x => x.Value?.Errors.Count > 0)
            .SelectMany(x => x.Value!.Errors.Select(e => new ValidationError
            {
                Field = x.Key,
                Message = string.IsNullOrEmpty(e.ErrorMessage) ? "Invalid value." : e.ErrorMessage
            }))
            .ToList();

        return new BadRequestObjectResult(new ApiResponse<object>
        {
            Success = false,
            Message = "Validation failed",
            Errors = errors,
            StatusCode = StatusCodes.Status400BadRequest
        });
    };
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo { Title = "Photography Contest API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme. Example: \"Authorization: Bearer {token}\"",
        Name = "Authorization",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });

    c.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// CORS Configuration
var allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? [];

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy => policy
        .WithOrigins(allowedOrigins)
        .AllowAnyMethod()
        .AllowAnyHeader()
        .AllowCredentials()
        .WithExposedHeaders("Content-Disposition", "Token-Expired"));
});

// ========== Rate limiting for auth endpoints (per client IP) ==========
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
    // Registration form email-availability check: called while the user types, so looser than "auth"
    // but still limited to slow down email enumeration.
    options.AddPolicy("email-check", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 30,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

// ========== Options ==========
builder.Services.Configure<PhotoUploadOptions>(builder.Configuration.GetSection("PhotoUpload"));
builder.Services.Configure<AppOptions>(builder.Configuration.GetSection("App"));
// Contestant registration rules (edition, minimum age, contest time zone)
builder.Services.Configure<RegistrationOptions>(builder.Configuration.GetSection("Registration"));
// Server clock — the authoritative "registration date" for age eligibility
builder.Services.AddSingleton(TimeProvider.System);
// Admin account seeded at startup from the "Admin" section (override per environment via env vars / user-secrets)
builder.Services.Configure<BootstrapAdminOptions>(builder.Configuration.GetSection("Admin"));

// ========== Image storage: AWS S3, or local disk in Development without AWS credentials ==========
var awsCredentialsFile = AwsS3Configuration.ResolveProfilesLocation(builder.Configuration);
var useLocalStorage = builder.Environment.IsDevelopment() && !File.Exists(awsCredentialsFile);
if (useLocalStorage)
{
    Console.WriteLine($"WARNING: No AWS credentials file at '{awsCredentialsFile}'. " +
                      $"Development mode: photos are stored on local disk under '{LocalStorageService.FolderName}/'.");
    builder.Services.AddSingleton<IStorageService, LocalStorageService>();
}
else
{
    builder.Services.AddSingleton<IAmazonS3>(sp =>
    {
        var configuration = sp.GetRequiredService<IConfiguration>();
        return AwsS3Configuration.ConfigureS3Client(configuration);
    });
    builder.Services.AddSingleton<IStorageService, S3StorageService>();
}

// ========== MongoDB ==========
builder.Services.AddSingleton<MongoDbContext>();
builder.Services.AddHostedService<DatabaseInitializer>();

// ========== Blind judging: contestant numbers, photo entry codes, metadata-free judging copies ==========
builder.Services.AddSingleton<IEntryCodeService, EntryCodeService>();
builder.Services.AddSingleton<IJudgingImageService, JudgingImageService>();
// Registered after DatabaseInitializer so the unique indexes exist before codes are back-filled.
builder.Services.AddHostedService<BlindJudgingBackfillService>();

// ========== Application services ==========
builder.Services.AddScoped<IJwtService, JwtService>();
builder.Services.AddScoped<IEmailSender, LoggingEmailSender>();
builder.Services.AddScoped<IContestSettingsService, ContestSettingsService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IUserProfileService, UserProfileService>();
builder.Services.AddScoped<IPhotoService, PhotoService>();
builder.Services.AddScoped<IAdminService, AdminService>();
builder.Services.AddScoped<IJuryService, JuryService>();
builder.Services.AddScoped<IEvaluationService, EvaluationService>();

// Multipart limit = max image size + 1 MB for form fields
var maxUploadMb = builder.Configuration.GetValue<int?>("PhotoUpload:MaxFileSizeMB") ?? 5;
builder.Services.Configure<FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = (maxUploadMb + 1) * 1024L * 1024L;
    options.MultipartHeadersLengthLimit = 1024 * 1024;
});

// Health checks
builder.Services.AddHealthChecks();

// Add response compression for better performance
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
});

var app = builder.Build();

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Photography Contest API v1");
        c.RoutePrefix = "swagger";
    });
}
else
{
    app.UseHttpsRedirection();
}

// Development-only: serve locally stored photos (see LocalStorageService)
if (useLocalStorage)
{
    var uploadsRoot = LocalStorageService.GetRootPath(app.Environment);
    Directory.CreateDirectory(uploadsRoot);
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(uploadsRoot),
        RequestPath = LocalStorageService.RequestPath
    });
}

// Use CORS
app.UseCors("AllowAll");

// Add global exception handling middleware
app.UseMiddleware<ExceptionHandlingMiddleware>();

app.UseRateLimiter();

// Use response compression
app.UseResponseCompression();

// ========== Add Authentication & Authorization ==========
app.UseAuthentication();
app.UseAuthorization();
// ========================================================

// Map health checks
app.MapHealthChecks("/health", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json";
        var response = new
        {
            status = report.Status.ToString(),
            checks = report.Entries.Select(e => new
            {
                name = e.Key,
                status = e.Value.Status.ToString(),
                description = e.Value.Description,
                duration = e.Value.Duration.TotalMilliseconds
            }),
            totalDuration = report.TotalDuration.TotalMilliseconds,
            timestamp = DateTime.UtcNow
        };
        await context.Response.WriteAsJsonAsync(response);
    }
});

// Map a simple status endpoint
app.MapGet("/status", () => new
{
    status = "running",
    timestamp = DateTime.UtcNow,
    environment = app.Environment.EnvironmentName,
    version = "1.0.0"
});

app.MapControllers();

app.Run();