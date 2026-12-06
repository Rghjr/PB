using System.Text;
using System.Text.Json.Serialization;
using Attractions.Data;
using Attractions.Services;

namespace Attractions;

public class Program
{
    public static void Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.InputEncoding = Encoding.UTF8;

        DataSeeder.Seed();

        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddSingleton<FeatureService>();
        builder.Services.AddSingleton<AttractionService>();
        builder.Services.AddSingleton<OfferService>();
        builder.Services.AddSingleton<AddonService>();
        builder.Services.AddSingleton<OfferExtensionService>();
        builder.Services.AddSingleton<OrderService>();

        builder.Services
            .AddControllers()
            .AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
                options.JsonSerializerOptions.PropertyNameCaseInsensitive = true;
            });

        builder.Services.AddCors(options =>
        {
            options.AddDefaultPolicy(policy =>
                policy.AllowAnyOrigin()
                      .AllowAnyMethod()
                      .AllowAnyHeader());
        });

        var app = builder.Build();

        if (!string.IsNullOrEmpty(JsonFeatureStore.LastWarningMessage))
        {
            app.Logger.LogWarning("{Warning}", JsonFeatureStore.LastWarningMessage);
        }

        app.UseCors();
        app.UseDefaultFiles();
        app.UseStaticFiles();
        app.MapControllers();
        app.MapFallbackToFile("index.html");

        app.Run();
    }
}
