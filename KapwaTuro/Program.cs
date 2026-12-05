using KapwaTuro.Data;
using KapwaTuro.Helpers;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Database (SQL Server). The connection string is in appsettings.json.
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Login using cookies. The cookie is created in Account/Login and Account/Register.
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromDays(7);
        options.SlidingExpiration = true;
        // check that the account still exists and its role is up to date
        options.Events.OnValidatePrincipal = LoginCookie.CheckAsync;
    });

builder.Services.AddRazorPages(options =>
{
    // pages you have to be logged in to see
    options.Conventions.AuthorizePage("/Questions/Ask");
    options.Conventions.AuthorizePage("/Tutoring/Create");
    options.Conventions.AuthorizePage("/Tutoring/Mine");
    options.Conventions.AuthorizePage("/Tutoring/History");
    options.Conventions.AuthorizePage("/Tutoring/EditRequest");
    options.Conventions.AuthorizePage("/Tutoring/Session");
    options.Conventions.AuthorizeFolder("/Messages");
    options.Conventions.AuthorizePage("/Calendar");
    options.Conventions.AuthorizePage("/Account/EditProfile");
    options.Conventions.AuthorizePage("/Notifications");
    options.Conventions.AuthorizePage("/Report");
    options.Conventions.AuthorizeFolder("/Moderation"); // the page itself checks for moderator
});

var app = builder.Build();

// Create the database and add sample data the first time
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await DbSeeder.SeedAsync(db);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

// show our own page instead of a blank one for things like 404
app.UseStatusCodePagesWithReExecute("/Oops", "?code={0}");

app.UseHttpsRedirection();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// Handle one form at a time. Without this, double clicking a button could run it twice
// at the same moment (ex. +10 points twice, or two bookings for the same time).
var oneAtATime = new SemaphoreSlim(1, 1);
app.Use(async (context, next) =>
{
    if (!HttpMethods.IsPost(context.Request.Method))
    {
        await next();
        return;
    }

    // read the whole form first, so a slow connection doesn't make everyone else wait
    if (context.Request.HasFormContentType)
        await context.Request.ReadFormAsync();

    await oneAtATime.WaitAsync(context.RequestAborted);
    try
    {
        await next();
    }
    finally
    {
        oneAtATime.Release();
    }
});

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

app.Run();
