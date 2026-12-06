global using VIER;
using Microsoft.AspNetCore.Authentication.Cookies;
using VIER.Models;
using VIER.Services;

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
builder.Services.AddScoped<HotelClock>();
builder.Services.AddScoped<HotelService>();

// real bookings (Reservation table) for services, My Stay, Report a problem and the daily cleaning
builder.Services.AddScoped<IBookingLookup, DbBookingLookup>();

// session: keeps the guest's booking (dates, rooms, extras) between the booking steps
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

// Booking & Reservation: 11:00 am check-out, no-shows and moving guests off rooms under repair (every 5 minutes)
builder.Services.AddHostedService<AutoJobs>();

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
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}"
);

app.Run();
