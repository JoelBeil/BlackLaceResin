using System.Security.Claims;
using System.Threading.RateLimiting;
using BlackLaceResin.Domain;
using BlackLaceResin.Infrastructure;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/Admin", "Administrator");
    options.Conventions.AllowAnonymousToPage("/Admin/Login");
    options.Conventions.AllowAnonymousToPage("/Admin/Logout");
});
builder.Services.AddSingleton<ImageProcessor>();
builder.Services.AddSingleton<CatalogRepository>();
builder.Services.AddSingleton<IPasswordHasher<SiteUser>, PasswordHasher<SiteUser>>();
builder.Services.AddSingleton<UserRepository>();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.LoginPath = "/Admin/Login";
    options.AccessDeniedPath = "/Account/Denied";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = false;
    options.Events.OnValidatePrincipal = async context =>
    {
        var id = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        var users = context.HttpContext.RequestServices.GetRequiredService<UserRepository>();
        var user = long.TryParse(id, out var userId) ? users.Get(userId) : null;
        if (user is null)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return;
        }
        var principal = AccountSignIn.CreatePrincipal(user);
        context.ReplacePrincipal(principal);
    };
});
builder.Services.AddAuthorization(options => options.AddPolicy("Administrator", policy => policy.RequireRole("Admin")));
builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "App_Data", "keys")));
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", context => HttpMethods.IsPost(context.Request.Method)
        ? RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(15), QueueLimit = 0 })
        : RateLimitPartition.GetNoLimiter("read"));
    options.AddPolicy("registration", context => HttpMethods.IsPost(context.Request.Method)
        ? RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromHours(1), QueueLimit = 0 })
        : RateLimitPartition.GetNoLimiter("read"));
    options.AddPolicy("requests", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromHours(1), QueueLimit = 0 }));
});

var app = builder.Build();
var catalog = app.Services.GetRequiredService<CatalogRepository>();
catalog.Initialize();
catalog.Upgrade();
app.Services.GetRequiredService<UserRepository>().Initialize();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
    app.Use(async (context, next) =>
    {
        if (!context.Request.IsHttps)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsync("HTTPS is required.");
            return;
        }
        await next();
    });
}
app.UseHttpsRedirection();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/branding/banner.png", (IWebHostEnvironment environment) =>
    Results.File(Path.Combine(environment.ContentRootPath, "banner.png"), "image/png"));
app.MapGet("/images/{id:int}", (int id, bool? thumbnail, CatalogRepository repository) =>
{
    var image = repository.GetImage(id, thumbnail == true);
    return image is null ? Results.NotFound() : Results.File(image, "image/jpeg");
});
app.MapStaticAssets();
app.MapRazorPages().WithStaticAssets();
app.Run();
