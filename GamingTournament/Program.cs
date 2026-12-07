using GamingTournament.Data;
using GamingTournament.Middleware;
using GamingTournament.Models;
using GamingTournament.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Serilog;
using Serilog.Events;

var builder = WebApplication.CreateBuilder(args);

// Логване: конзола + файл logs/log-ГГГГММДД.txt (нов файл всеки ден,
// пази се последните 14). Всичко от Microsoft под Warning се скрива,
// иначе всяка SQL заявка влиза в лога
builder.Host.UseSerilog((hostContext, configuration) =>
{
    configuration
        .MinimumLevel.Information()
        .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
        .Enrich.FromLogContext()
        .WriteTo.Console()
        .WriteTo.File(
            Path.Combine(
                hostContext.HostingEnvironment.ContentRootPath,
                "logs",
                "log-.txt"),
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: 14,
            outputTemplate:
            "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] " +
            "{Message:lj}{NewLine}{Exception}");
});

// Лични настройки, които не влизат в Git (виж .gitignore).
// Пример: { "DatabaseProvider": "Sqlite" } - за компютър без SQL Server
builder.Configuration.AddJsonFile(
    "appsettings.Local.json",
    optional: true,
    reloadOnChange: true);

// "SqlServer" (по подразбиране) или "Sqlite"
string databaseProvider =
    builder.Configuration["DatabaseProvider"] ?? "SqlServer";

bool useSqlite = string.Equals(
    databaseProvider,
    "Sqlite",
    StringComparison.OrdinalIgnoreCase);

builder.Services.AddDbContext<ApplicationDbContext>(
    options =>
    {
        if (useSqlite)
        {
            options.UseSqlite(
                builder.Configuration.GetConnectionString("Sqlite"));
        }
        else
        {
            options.UseSqlServer(
                builder.Configuration.GetConnectionString("SqlServer"));
        }
    }
);

builder.Services
    .AddDefaultIdentity<ApplicationUser>(options =>
    {
        options.SignIn.RequireConfirmedAccount = false;

        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = true;
        options.Password.RequiredLength = 6;
    })
    .AddRoles<IdentityRole>()
    // нашият UserManager: всеки нов потребител получава роля Player
    .AddUserManager<PlayerUserManager>()
    .AddEntityFrameworkStores<ApplicationDbContext>();

// Без достъп (напр. админ натиска "Кандидатствай"): вместо пренасочване
// към английската страница на Identity връщаме код 403, а
// UseStatusCodePagesWithReExecute (по-долу) показва нашата страница
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;

        return Task.CompletedTask;
    };
});

builder.Services.AddControllersWithViews();

// Справки (Задание 7)
builder.Services.AddScoped<IReportService, ReportService>();

// Експорт на справки (Задание 10): Strategy + Factory.
// Три стратегии с един и същ интерфейс; фабриката получава всички.
// Нов формат = нов клас + един ред тук
builder.Services.AddSingleton<IReportExporter, PdfReportExporter>();
builder.Services.AddSingleton<IReportExporter, ExcelReportExporter>();
builder.Services.AddSingleton<IReportExporter, CsvReportExporter>();
builder.Services.AddSingleton<ReportExporterFactory>();

// Логата на отборите във wwwroot/uploads/teams (Задание 5)
builder.Services.AddSingleton<TeamLogoStorage>();

var app = builder.Build();

using (IServiceScope scope = app.Services.CreateScope())
{
    IServiceProvider services = scope.ServiceProvider;

    ApplicationDbContext context =
        services.GetRequiredService<
            ApplicationDbContext
        >();

    if (useSqlite)
    {
        // SQLite: таблиците се създават директно от моделите
        // (миграциите са писани за SQL Server)
        await context.Database.EnsureCreatedAsync();

        // EnsureCreated не добавя нови таблици към вече съществуваща
        // база, затова журналът на грешките се създава отделно
        await DatabaseUpgrades.EnsureErrorLogsTableAsync(context);

        // и колоната Teams.LogoPath (SQL Server я получава с миграция)
        await DatabaseUpgrades.EnsureTeamLogoColumnAsync(context);
    }
    else
    {
        // SQL Server: създава базата и прилага всички миграции,
        // които още не са приложени
        await context.Database.MigrateAsync();
    }

    RoleManager<IdentityRole> roleManager =
        services.GetRequiredService<
            RoleManager<IdentityRole>
        >();

    UserManager<ApplicationUser> userManager =
        services.GetRequiredService<
            UserManager<ApplicationUser>
        >();

    // Две роли: администратор и играч.
    // Треньорът не е роля - това е играч, записан в Teams.CoachId
    string[] roles =
    {
        "Admin",
        "Player"
    };

    foreach (string role in roles)
    {
        bool roleExists =
            await roleManager.RoleExistsAsync(role);

        if (!roleExists)
        {
            await roleManager.CreateAsync(
                new IdentityRole(role)
            );
        }
    }

    string adminEmail = "admin@gaming.com";
    string adminPassword = "Admin123!";

    ApplicationUser? adminUser =
        await userManager.FindByEmailAsync(adminEmail);

    if (adminUser == null)
    {
        adminUser = new ApplicationUser
        {
            UserName = adminEmail,
            Email = adminEmail,
            EmailConfirmed = true
        };

        IdentityResult result =
            await userManager.CreateAsync(
                adminUser,
                adminPassword
            );

        if (result.Succeeded)
        {
            await userManager.AddToRoleAsync(
                adminUser,
                "Admin"
            );

            // PlayerUserManager.CreateAsync даде роля Player и на
            // админа - той не е играч, затова я махаме
            await userManager.RemoveFromRoleAsync(
                adminUser,
                "Player"
            );
        }
    }
    else
    {
        bool isAdmin =
            await userManager.IsInRoleAsync(
                adminUser,
                "Admin"
            );

        if (!isAdmin)
        {
            await userManager.AddToRoleAsync(
                adminUser,
                "Admin"
            );
        }
    }

    // Начални данни: отбори, играчи, треньори, заявки, мачове.
    // Само ако базата още няма отбори
    await SeedData.SeedAsync(context, userManager);

    // База, създадена преди ролята Player: старите потребители
    // нямат роля. Всеки, който не е Admin, получава Player.
    // При следващо стартиране всички вече имат роля - нищо не се прави
    List<ApplicationUser> allUsers =
        await userManager.Users.ToListAsync();

    foreach (ApplicationUser user in allUsers)
    {
        bool isAdmin =
            await userManager.IsInRoleAsync(user, "Admin");

        bool isPlayer =
            await userManager.IsInRoleAsync(user, "Player");

        if (!isAdmin && !isPlayer)
        {
            await userManager.AddToRoleAsync(user, "Player");
        }
    }
}

// Първият middleware: хваща всяка необработена грешка, записва я във
// файла и в базата и показва страница 500 вместо stack trace
app.UseMiddleware<ExceptionHandlingMiddleware>();

// 404, 403 и т.н. без тяло -> /Home/HttpStatus?code=404
app.UseStatusCodePagesWithReExecute("/Home/HttpStatus", "?code={0}");

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
        name: "default",
        pattern:
        "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages()
    .WithStaticAssets();

app.Run();