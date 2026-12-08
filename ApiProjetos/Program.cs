using ApiProjetos.Services.Experiences;
using ApiProjetos.Services.Projects;
using ApiProjetos.Services.Skills;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

builder.Services.AddEndpointsApiExplorer();

// Configuração do Swagger com headers customizados
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "ApiProjetos", Version = "v1" });
    c.EnableAnnotations();

    // X-Api-Key
    c.AddSecurityDefinition("X-Api-Key", new OpenApiSecurityScheme
    {
        Name = "X-Api-Key",
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Header,
        Description = "Sua API Key"
    });

    // X-Api-Signature
    c.AddSecurityDefinition("X-Api-Signature", new OpenApiSecurityScheme
    {
        Name = "X-Api-Signature",
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Header,
        Description = "Assinatura da requisição"
    });

    // Aplica os dois headers globalmente
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "X-Api-Key" }
            },
            new string[] {}
        },
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "X-Api-Signature" }
            },
            new string[] {}
        }
    });
});

builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);
builder.Services.AddScoped<SkillService>();
builder.Services.AddScoped<ProjectService>();
builder.Services.AddScoped<ExperienceService>();

builder.Services.AddDbContext<PostgreDBSettings>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors();

app.UseMiddleware<HmacValidationMiddleware>();

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();

public partial class Program { }
