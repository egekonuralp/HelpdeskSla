using HelpdeskSla.Application.Interfaces;
using HelpdeskSla.Application.Services;
using HelpdeskSla.Infrastructure.Persistence;
using HelpdeskSla.Infrastructure.Repositories;
using HelpdeskSla.Api.ExceptionHandling;
using HelpdeskSla.Api.BackgroundServices;
using HelpdeskSla.Infrastructure.Notifications;
using Microsoft.EntityFrameworkCore;
using HelpdeskSla.Application.Common.Options;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services
    .AddOptions<SlaOptions>()
    .Bind(builder.Configuration.GetSection(SlaOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

// Database
builder.Services.AddDbContext<HelpdeskDbContext>(options => options.UseSqlServer(
    builder.Configuration.GetConnectionString("DefaultConnection")));

// Repository And UnitOfWork
builder.Services.AddScoped<ITicketRepository, EfTicketRepository>();
builder.Services.AddScoped<IUnitOfWork, EfUnitOfWork>();

// Application Services
builder.Services.AddScoped<TicketService>();
builder.Services.AddSingleton<ISlaPolicy, SlaPolicy>();
builder.Services.AddSingleton(TimeProvider.System);

// SLA Escalation
builder.Services
    .AddOptions<EscalationOptions>()
    .Bind(builder.Configuration.GetSection(EscalationOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddScoped<IEscalationNotificationRepository, EfEscalationNotificationRepository>();
builder.Services.AddScoped<IEscalationNotifier, LoggingEscalationNotifier>();
builder.Services.AddScoped<EscalationService>();
builder.Services.AddScoped<EscalationNotificationDispatcher>();
builder.Services.AddHostedService<SlaEscalationWorker>();

// Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

app.UseExceptionHandler();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();

public partial class Program { }
