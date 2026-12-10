using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace MINT.EShop.API.IntegrationTests;

public class ShopikApiFactory : WebApplicationFactory<Program>
{
    public static readonly Guid UserId = Guid.NewGuid();
    public static readonly Guid ClientAccountId = Guid.NewGuid();

    public ShopikApiFactory()
    {
        // Змінні середовища переважають appsettings.json і user secrets
        Environment.SetEnvironmentVariable("DatabaseType", "0");   // InMemory
        Environment.SetEnvironmentVariable("ConnectionStrings__InMemory", $"IntegrationTests-{Guid.NewGuid()}");
        Environment.SetEnvironmentVariable("JwtSettings__SecretKey", "integration-tests-secret-key-32-bytes-min!");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            // Тестова схема стає схемою за замовчуванням замість JWT
            services.AddAuthentication(TestAuthHandler.SchemeName)
                    .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
        });
    }
}