global using VIER;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using VIER.Data;
using VIER.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

// connect to the database
builder.Services.AddSqlServer<DB>($@"
    Data Source=(LocalDB)\MSSQLLocalDB;
    Database=VIER_DB;
    Trusted_Connection=True;
    TrustServerCertificate=True;
",
sqlServerOptionsAction: null,
optionsAction: options => options.ConfigureWarnings(w =>
    w.Ignore(RelationalEventId.PendingModelChangesWarning)));

// cookie login
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Login";
        options.AccessDeniedPath = "/AccessDenied";
    });

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<Helper>();
var app = builder.Build();

await DbSeeder.SeedSuperAdminAsync(app.Services);

app.UseDeveloperExceptionPage();
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}"
);

app.Run();