using Serilog;
using Taproom.Middleware;
using Taproom.Repositories;
using Taproom.Repositories.Redis;
using Taproom.Services;

var builder = WebApplication.CreateBuilder(args);

// Configure Serilog
Log.Logger = new LoggerConfiguration()
    .WriteTo.Console()
    .WriteTo.File("logs/taproom-.txt", rollingInterval: RollingInterval.Day)
    .CreateLogger();

builder.Host.UseSerilog();

// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddRazorPages(); // Razor Pages 지원 추가
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Configure CORS
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(builder =>
    {
        builder.AllowAnyOrigin()
               .AllowAnyMethod()
               .AllowAnyHeader();
    });
});

// Configure Redis
var redisConnectionString = builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379";
builder.Services.AddSingleton<IRedisConnectionFactory>(sp => new RedisConnectionFactory(redisConnectionString));

// Register repositories
builder.Services.AddScoped<IMessageRepository, RedisMessageRepository>();
builder.Services.AddScoped<IChannelRepository, RedisChannelRepository>();
builder.Services.AddScoped<IUserSessionRepository, RedisUserSessionRepository>();
builder.Services.AddScoped<IRateLimitRepository, RedisRateLimitRepository>();

// Register services
builder.Services.AddScoped<IMessageService, MessageService>();
builder.Services.AddScoped<IChannelService, ChannelService>();
builder.Services.AddScoped<IUserSessionService, UserSessionService>();
builder.Services.AddScoped<IChannelSubscriptionService, ChannelSubscriptionService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseSerilogRequestLogging();
app.UseErrorHandling(); // Custom error handling middleware
app.UseHttpsRedirection();
app.UseStaticFiles(); // 정적 파일 지원 (CSS, JS, 이미지)
app.UseCors();
app.UseMiddleware<SessionValidationMiddleware>(); // Session validation middleware

// Map controllers and pages
app.MapControllers();
app.MapRazorPages(); // Razor Pages 라우팅

// 루트 경로를 Chat 페이지로 리디렉션
app.MapGet("/", () => Results.Redirect("/Setup"));

// Health check endpoint
app.MapGet("/health", () => Results.Ok(new { status = "healthy", timestamp = DateTime.UtcNow }));

app.Run();

record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}

// Make Program class public for testing
public partial class Program { }
