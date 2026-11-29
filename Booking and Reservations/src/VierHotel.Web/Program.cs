using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VierHotel.Web.Data;
using VierHotel.Web.Services;

var builder = WebApplication.CreateBuilder(args);
Directory.CreateDirectory(Path.Combine(builder.Environment.ContentRootPath, "App_Data"));
builder.Services.AddDataProtection().SetApplicationName("VierHotel")
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "App_Data", "keys")));
builder.Services.Configure<HotelOptions>(builder.Configuration.GetSection("Hotel"));
builder.Services.AddSingleton<HotelClock>();
var connectionString = HotelDatabase.ConnectionString(builder.Configuration, builder.Environment.ContentRootPath);
builder.Services.AddDbContext<HotelDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddScoped<HotelService>();
// The mini project opens directly to the dashboard. Forms still use anti-forgery tokens.
builder.Services.AddControllersWithViews(options => options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
var app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<HotelDbContext>();
    await HotelDatabase.Initialize(db, scope.ServiceProvider.GetRequiredService<HotelClock>(), app.Environment.ContentRootPath);
}
if (!app.Environment.IsDevelopment()) { app.UseExceptionHandler("/Error"); app.UseHsts(); app.UseHttpsRedirection(); }
app.UseStaticFiles();
app.UseRouting();
app.MapControllerRoute("default", "{controller=Dashboard}/{action=Index}/{id?}");
app.Run();

public partial class Program { }
