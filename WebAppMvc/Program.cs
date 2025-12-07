using Microsoft.EntityFrameworkCore;
using System.Data.Common;
using WebAppMvc.Models;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();

// Configuration SQL Server
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        sqlServerOptionsAction: sqlOptions =>
        {
            sqlOptions.EnableRetryOnFailure(
                maxRetryCount: 5,
                maxRetryDelay: TimeSpan.FromSeconds(30),
                errorNumbersToAdd: null);
        }
    ));

var app = builder.Build();

// Créer automatiquement la base de données au démarrage (avec diagnostics)
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var logger = services.GetRequiredService<ILogger<Program>>();
    try
    {
        var context = services.GetRequiredService<ApplicationDbContext>();

        // Check database connectivity
        var canConnect = await context.Database.CanConnectAsync();
        if (!canConnect)
        {
            logger.LogError("Impossible de se connecter à la base de données. Vérifiez la chaîne de connexion et que le serveur SQL est accessible.");
        }
        else
        {
            logger.LogInformation("Connexion à la base de données réussie.");

            // Inspect if important tables exist
            bool ordersExists = false;
            bool produitsExists = false;
            try
            {
                DbConnection conn = context.Database.GetDbConnection();
                await conn.OpenAsync();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_NAME IN ('Orders','OrderItems','Produits','Categories')";
                var result = await cmd.ExecuteScalarAsync();
                var count = Convert.ToInt32(result ?? 0);
                // if count < 4 then some tables are missing
                if (count >= 4)
                {
                    ordersExists = true;
                    produitsExists = true;
                }
                await conn.CloseAsync();
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Impossible d'interroger INFORMATION_SCHEMA.TABLES (peut-être que la base est vide ou que les permissions manquent).");
            }

            if (!ordersExists || !produitsExists)
            {
                // Try to apply migrations first (recommended)
                try
                {
                    logger.LogInformation("Tentative d'application des migrations EF Core (si présentes)...");
                    await context.Database.MigrateAsync();
                    logger.LogInformation("Migrations appliquées.");
                }
                catch (Exception migEx)
                {
                    logger.LogWarning(migEx, "Échec de l'application des migrations. Tentative de création de la base via EnsureCreated().");
                    try
                    {
                        // In development, it's acceptable to recreate the DB to pick up model changes
                        if (app.Environment.IsDevelopment())
                        {
                            logger.LogInformation("Environnement Development: suppression et recréation de la base de données pour synchroniser le schéma.");
                            context.Database.EnsureDeleted();
                            context.Database.EnsureCreated();
                            logger.LogInformation("Base recréée.");
                        }
                        else
                        {
                            context.Database.EnsureCreated();
                            logger.LogInformation("EnsureCreated appelé.");
                        }
                    }
                    catch (Exception createEx)
                    {
                        logger.LogError(createEx, "Échec de la création de la base de données via EnsureCreated.");
                    }
                }
            }
            else
            {
                logger.LogInformation("Les tables principales semblent présentes.");
            }
        }
    }
    catch (Exception ex)
    {
        var logger2 = services.GetRequiredService<ILogger<Program>>();
        logger2.LogError(ex, "Erreur lors de la verification/creation de la base de donnees");
    }
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();