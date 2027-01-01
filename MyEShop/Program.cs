using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using MyEShop.Mappings;
using MyEShop.Migrations.Mappings;
using MyEShop.Models.DatabaseContext;
using MyEShop.Models.Services.Interface;
using MyEShop.Models.Services.Service;
using MyEShop.Services;
using Parbad;
using Parbad.AspNetCore;
using Parbad.Builder;
using Parbad.Gateway.ParbadVirtual;
using Parbad.Gateway.ZarinPal;
using Parbad.Storage.EntityFrameworkCore;
using Parbad.Storage.EntityFrameworkCore.Builder;
using System;
using System.Security.Claims;
using Zarinpal.AspNetCore;
using Zarinpal.AspNetCore.Consts;
using Zarinpal.AspNetCore.Enums;
using Zarinpal.AspNetCore.Extensions;
//using Microsoft.AspNetCore.DataProtection;


var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
//builder.Services.AddDbContext<MyEshopContext>(c =>
//c.UseSqlServer(builder.Configuration.GetConnectionString("MyConnection")));
//builder.Services.AddDbContextFactory<MyEshopContext>(c =>
//c.UseSqlServer(builder.Configuration.GetConnectionString("MyConnection")));
builder.Services.AddDbContext<MyEshopContext>(options =>
{
    options.UseSqlServer(builder.Configuration.GetConnectionString("MyConnection"));
}, optionsLifetime: ServiceLifetime.Singleton); // 👈 مهم: طول عمر Options را Singleton کن

// ۲. ثبت Factory برای Parbad (Singleton)
builder.Services.AddDbContextFactory<MyEshopContext>(options =>
{
    options.UseSqlServer(builder.Configuration.GetConnectionString("MyConnection"));
}, lifetime: ServiceLifetime.Singleton); // 👈 مهم: صراحتاً Singleton بودن Factory را مشخص کن
builder.Services.AddControllersWithViews();

builder.Services.AddRazorPages();
builder.Services.AddAutoMapper(cfg => cfg.AddMaps(typeof(ProductProfile).Assembly));
builder.Services.AddAutoMapper(cfg => cfg.AddMaps(typeof(CategoriesProfile).Assembly));
builder.Services.AddHttpClient<ZarinpalService>();

#region Parbad.zarinpal
builder.Services.AddParbad()
    .ConfigureGateways(gateways =>
    {
        //gateways.AddParbadVirtual().WithOptions(options => options.GatewayPath = "/MyVirtualGateway");
        gateways
            .AddZarinPal()
            .WithAccounts(accounts =>
            {
                accounts.AddInMemory(account =>
                {
                    //account.MerchantId = "xxxxxxxx-xxxx-xxxx-xxxx-xxxxxxxxxxxx"; // یک UUID دلخواه برای تست
                    account.MerchantId = "eaa46b01-819e-42ef-8a67-ba2bb7f69a32";
                    account.IsSandbox = true; // true = حالت تست زرین‌پال
                });
            });
    })
    .ConfigureHttpContext(httpContext => httpContext.UseDefaultAspNetCore())
    .ConfigureStorage(storage => storage.UseEfCore<MyEshopContext>());

#endregion

#region IOC
builder.Services.AddScoped<IGroupProductService, GroupProductService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IImageService, ImageService>();
#endregion

#region Authentication
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    options.DefaultSignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = CookieAuthenticationDefaults.AuthenticationScheme;
})
.AddCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Home/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromDays(10);
    options.SlidingExpiration = true;
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
});
#endregion

//builder.Services.AddDataProtection()
//    .PersistKeysToFileSystem(new DirectoryInfo(@"D:\Sites\site104860\wwwroot\App_Data\keys"));
#region AddDataProtection 
//var keysPath = Path.Combine(builder.Environment.ContentRootPath, "..", "private", "keys");

//builder.Services.AddDataProtection()
//    .SetApplicationName("MyEShop") // نام یکتای برنامه
//    .PersistKeysToFileSystem(new DirectoryInfo(keysPath))
//    .SetDefaultKeyLifetime(TimeSpan.FromDays(90));
#endregion


var app = builder.Build();

// این کد باعث می‌شود هنگام اجرای برنامه روی هاست، مایگریشن‌ها به صورت خودکار روی دیتابیس اعمال شوند
//using (var scope = app.Services.CreateScope())
//{
//    var services = scope.ServiceProvider;
//    try
//    {
//        var context = services.GetRequiredService<MyEshopContext>();
//        context.Database.Migrate(); // این خط جادو می‌کند!
//    }
//    catch (Exception ex)
//    {
//        var logger = services.GetRequiredService<ILogger<Program>>();
//        logger.LogError(ex, "An error occurred while migrating the database.");
//    }
//}

app.UseStatusCodePagesWithReExecute("/Home/Error404", "?statusCode={0}");

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

// ✅ Middleware بررسی دسترسی ادمین (اصلاح شده)
app.Use(async (context, next) =>
{
    // بررسی مسیرهای Admin
    if (context.Request.Path.StartsWithSegments("/Admin"))
    {
        // اگر کاربر لاگین نکرده بود
        if (!context.User.Identity.IsAuthenticated)
        {
            context.Response.Redirect("/Account/Login");
            return;
        }

        // گرفتن مقدار IsAdmin از Claims
        var isAdminClaim = context.User.FindFirst("IsAdmin")?.Value;
        var isAdmin = isAdminClaim == "True" || isAdminClaim == "true";

        // اگر ادمین نبود
        if (!isAdmin)
        {
            context.Response.Redirect("/Account/Login");
            return;
        }
    }
    await next();
});

app.MapRazorPages();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();