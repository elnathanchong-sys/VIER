global using VIER;
using Microsoft.AspNetCore.Authentication.Cookies;
using VIER.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

// connect to the database
builder.Services.AddSqlServer<DB>($@"
    Data Source=(LocalDB)\MSSQLLocalDB;
    AttachDbFilename={builder.Environment.ContentRootPath}\VIER_DB.mdf;
    Database=VIER_DB;
    Trusted_Connection=True;
    TrustServerCertificate=True;
");

// cookie login
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/TestLogin/Login";
        options.AccessDeniedPath = "/TestLogin/AccessDenied";
    });

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<Helper>();

// TEMPORARY: fake bookings for Additional Services (swap for Jefferson's real bookings later)
builder.Services.AddScoped<IBookingLookup, TempBookingLookup>();
var app = builder.Build();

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
