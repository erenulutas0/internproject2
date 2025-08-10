using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Text;
using FuelAnalysisBackend.Data;
using FuelAnalysisBackend.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();

// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// CORS ayarları
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// Database context
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));

// Services
builder.Services.AddScoped<IAnalysisService, AnalysisService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IWebScrapingService, WebScrapingService>();

// HTTP Client for web scraping
builder.Services.AddHttpClient();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseCors("AllowAll");

app.UseAuthorization();

app.MapControllers();

// Uygulama başlatılmadan önce arkaplanda Tank Son Durum scraping'ini başlat
try
{
    using var scope = app.Services.CreateScope();
    var scraping = scope.ServiceProvider.GetRequiredService<IWebScrapingService>();
    _ = Task.Run(async () =>
    {
        try
        {
            var res = await scraping.ScrapeTankStatusReportAsync();
            Console.WriteLine($"[Startup] Tank Son Durum: {(res.success ? "OK" : "FAIL")} {res.message} {res.data}");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Startup] Tank Son Durum hata: {ex.Message}");
        }
    });
}
catch { }

app.Run();