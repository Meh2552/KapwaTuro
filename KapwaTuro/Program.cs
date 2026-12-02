using KapwaTuro.Data;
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
    });

builder.Services.AddRazorPages(options =>
{
    // pages you have to be logged in to see
    options.Conventions.AuthorizePage("/Questions/Ask");
    options.Conventions.AuthorizePage("/Tutoring/Create");
    options.Conventions.AuthorizeFolder("/Messages");
    options.Conventions.AuthorizePage("/Calendar");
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

app.UseHttpsRedirection();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

app.Run();
