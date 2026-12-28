using MovieStoreShowcaseSharp.Services;
using MovieStoreShowcaseSharp.Services.Trailers;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddSingleton<LocaleStore>();
builder.Services.AddSingleton<MovieGenerator>();
builder.Services.AddSingleton<TrailerService>();

var app = builder.Build();

app.UseStaticFiles();
app.UseRouting();
app.UseAuthorization();

app.MapControllers();
app.MapStaticAssets();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
