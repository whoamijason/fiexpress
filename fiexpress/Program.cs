using fiexpress.Controllers;
using fiexpress.Data;
using fiexpress.Models;
using fiexpress.Services;
using Microsoft.EntityFrameworkCore;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// ========================================
// SERVICE CONFIGURATION
// ========================================

// Configure Controllers with enhanced JSON serialization options
builder.Services.AddControllers().AddJsonOptions(options =>
{
    // Prevent reference cycles in JSON
    options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;

    // Formatted JSON (helpful for development)
    options.JsonSerializerOptions.WriteIndented = true;

    // Omit null properties
    options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;

    // Serialize enums as strings
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

// Configure CORS to allow requests from the frontend
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.WithOrigins(
                "https://localhost:7071",
                "https://localhost:5001",
                "http://localhost:7071",
                "http://localhost:5001"
            )
            .AllowAnyMethod()
            .AllowAnyHeader()
            .AllowCredentials(); // Allow cookies/credentials
    });
});

// Configure DbContext with SQL Server
builder.Services.AddDbContext<MyDbContext>(options =>
{
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        sqlOptions =>
        {
            // Retry connection on transient failures
            sqlOptions.EnableRetryOnFailure(
                maxRetryCount: 5,
                maxRetryDelay: TimeSpan.FromSeconds(30),
                errorNumbersToAdd: null
            );

            // Timeout for long-running commands
            sqlOptions.CommandTimeout(60);
        }
    );

    // Development only: detailed SQL logging
    if (builder.Environment.IsDevelopment())
    {
        options.EnableSensitiveDataLogging();
        options.EnableDetailedErrors();
    }
});

builder.Services.AddScoped<IStatisticsService, StatisticsService>();

// Add distributed memory cache BEFORE sessions
builder.Services.AddDistributedMemoryCache();

// Configure sessions for authentication
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(2);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
});

// Configure cookie authentication
builder.Services.AddAuthentication("CookieAuth")
    .AddCookie("CookieAuth", options =>
    {
        options.LoginPath = "/login";
        options.LogoutPath = "/api/auth/logout";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Cookie.Name = "FiExpressAuth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Strict;
    });

builder.Services.AddAuthorization();

// Swagger/OpenAPI
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "FiExpress API",
        Version = "v1",
        Description = "Employee Attendance and Time Tracking System API",
        Contact = new Microsoft.OpenApi.Models.OpenApiContact
        {
            Name = "FiExpress Team"
        }
    });
});

// Register application services
builder.Services.AddScoped<EmployeesController>();

// RFID capture service
builder.Services.AddSingleton<IRfidCaptureService, RfidCaptureService>();
builder.Services.AddHttpContextAccessor();

// Telegram notification service
builder.Services.Configure<TelegramSettings>(
    builder.Configuration.GetSection("TelegramSettings"));

builder.Services.AddHttpClient<ITelegramService, TelegramService>();
builder.Services.AddScoped<ITelegramService, TelegramService>();

var app = builder.Build();

// Inject HttpContextAccessor into the RFID capture service
using (var scope = app.Services.CreateScope())
{
    var captureService = scope.ServiceProvider.GetRequiredService<IRfidCaptureService>();
    var httpContextAccessor = scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
    captureService.RegisterHttpContextAccessor(httpContextAccessor);
}

// ========================================
// MIDDLEWARE PIPELINE
// ========================================

// CORS must run FIRST
app.UseCors("AllowAll");

// Serve static files (HTML, CSS, JS, images)
app.UseDefaultFiles();
app.UseStaticFiles();

// Enable Swagger in development only
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "FiExpress API V1");
        options.RoutePrefix = "swagger";
    });
}

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

// Sessions (must run BEFORE Authentication)
app.UseSession();

// Authentication and Authorization
app.UseAuthentication();
app.UseAuthorization();

// Custom request logging middleware
app.Use(async (context, next) =>
{
    var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
    logger.LogInformation($"Request: {context.Request.Method} {context.Request.Path}");

    await next();

    logger.LogInformation($"Response: {context.Response.StatusCode}");
});

// Map controllers
app.MapControllers();

// Health check endpoint
app.MapGet("/health", async (MyDbContext db) =>
{
    try
    {
        var canConnect = await db.Database.CanConnectAsync();
        return Results.Ok(new
        {
            status = canConnect ? "healthy" : "unhealthy",
            database = canConnect ? "connected" : "disconnected",
            timestamp = DateTime.Now
        });
    }
    catch (Exception ex)
    {
        return Results.Problem(
            detail: ex.Message,
            statusCode: 503,
            title: "Database connection failed"
        );
    }
}).WithTags("Health");

// SPA fallback
app.MapFallbackToFile("index.html");

// Verify database connection on startup
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var logger = services.GetRequiredService<ILogger<Program>>();

    try
    {
        var context = services.GetRequiredService<MyDbContext>();
        var canConnect = await context.Database.CanConnectAsync();

        if (canConnect)
        {
            logger.LogInformation("Database connection successful");

            // Summary table counts
            var employeeCount = await context.Employees.CountAsync();
            var departmentCount = await context.Departments.CountAsync();

            logger.LogInformation($"Database summary: {employeeCount} employees, {departmentCount} departments");
        }
        else
        {
            logger.LogError("Could not connect to the database");
        }
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Error verifying database connection");
    }

    logger.LogInformation("FiExpress API started successfully");
}

app.Run();
