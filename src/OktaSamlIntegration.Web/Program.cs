using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OktaSamlIntegration.Core.Configuration;
using OktaSamlIntegration.Core.Interfaces;
using OktaSamlIntegration.Infrastructure.Services;
using OktaSamlIntegration.Web.Middleware;

using OktaSamlIntegration.Infrastructure.Providers;

var builder = WebApplication.CreateBuilder(args);

// 1. Bind configurations
builder.Services.Configure<SamlSettings>(builder.Configuration.GetSection("SamlSettings"));
builder.Services.Configure<BrokerSettings>(builder.Configuration.GetSection("BrokerSettings"));

// 2. Register core & infrastructure dependencies
builder.Services.AddHttpContextAccessor();
builder.Services.AddMemoryCache();

builder.Services.AddTransient<IReplayDetector, MemoryCacheReplayDetector>();
builder.Services.AddTransient<ISamlValidator, SamlValidator>();
builder.Services.AddTransient<IUserOnboardingService, DefaultUserOnboardingService>();
builder.Services.AddTransient<IUserLookupService, DefaultUserLookupService>();
builder.Services.AddTransient<ISessionService, DefaultSessionService>();
builder.Services.AddTransient<IUserClassificationService, UserClassificationService>();

builder.Services.AddTransient<IAuthenticationProvider, OktaSamlProvider>();

// 3. Register controllers
builder.Services.AddControllers();

// 4. Configure Standard Cookie Authentication matching existing app session behaviors (optional helper)
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "AppSessionCookie";
        options.LoginPath = "/Auth/Login";
        options.LogoutPath = "/Auth/Logout";
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Lax;
    });

var app = builder.Build();

// 5. Global SAML/Auth Error Middleware
app.UseMiddleware<SamlExceptionMiddleware>();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// 6. Map controllers
app.MapControllers();

// Mock landing endpoint
app.MapGet("/", async (HttpContext context) =>
{
    context.Response.ContentType = "text/html";
    await context.Response.WriteAsync("<h3>Enterprise SAML Gateway</h3><p><a href='/Auth/Login'>Log in with Okta SAML 2.0</a></p>");
});

app.Run();
