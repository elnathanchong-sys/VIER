global using VIER;
using Microsoft.AspNetCore.Authentication.Cookies;
using VIER.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

// connect to the database
// online (Azure): uses the "DB" connection string set in the Azure portal
// own PC: no connection string is set, so it uses the LocalDB file like before
string? connection = builder.Configuration.GetConnectionString("DB");

if (string.IsNullOrEmpty(connection))
{
    connection = $@"
        Data Source=(LocalDB)\MSSQLLocalDB;
        AttachDbFilename={builder.Environment.ContentRootPath}\VIER_DB.mdf;
        Database=VIER_DB;
        Trusted_Connection=True;
        TrustServerCertificate=True;
    ";
}

builder.Services.AddSqlServer<DB>(connection);

// cookie login
// TEMPORARY: the paths point to the test login until the real login (User & Account module) is joined in
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/TestLogin/Login";
        options.AccessDeniedPath = "/TestLogin/AccessDenied";
    });

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<Helper>();

// TEMPORARY: test bookings, swap this for the real class once the Booking & Reservation module is joined in
builder.Services.AddScoped<IBookingLookup, TempBookingLookup>();
var app = builder.Build();

// show the detailed error page only on our own PCs, not to visitors of the live site
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}

app.UseHttpsRedirection();
// photos, CSS and JS: browsers keep their own copy for 7 days, so returning visitors download less
// (CSS/JS use asp-append-version and uploads get new names, so changed files are still picked up)
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        ctx.Context.Response.Headers.CacheControl = "public,max-age=604800";
    }
});
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}"
);

app.Run();
