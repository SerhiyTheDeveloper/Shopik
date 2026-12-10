using Microsoft.Extensions.DependencyInjection;
using MINT.EShop.API.Wrappers;
using MINT.EShop.Business.DTOs.OrderItems;
using MINT.EShop.Business.DTOs.Orders;
using MINT.EShop.Core.Entities.Product;
using MINT.EShop.Core.Entities.UserData;
using MINT.EShop.Core.Enums;
using MINT.EShop.Infrastructure;
using System.Net;
using System.Net.Http.Json;

namespace MINT.EShop.API.IntegrationTests;

[TestFixture]
public class OrdersApiTests
{
    private ShopikApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public void OneTimeSetUp() => _factory = new ShopikApiFactory();

    [OneTimeTearDown]
    public void OneTimeTearDown() => _factory.Dispose();

    [SetUp]
    public void SetUp()
    {
        _client = _factory.CreateClient();
        _client.DefaultRequestHeaders.Add(TestAuthHandler.HeaderName, "true");
    }

    [TearDown]
    public void TearDown() => _client.Dispose();

    [Test]
    public async Task CreateOrder_EmptyOrderItems_Returns400WithValidationError()
    {
        var request = CreateRequest() with { OrderItems = [] };

        var response = await _client.PostAsJsonAsync("/api/v1/orders", request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        var body = await response.Content.ReadFromJsonAsync<APIResponse>();
        Assert.That(body!.Errors, Does.Contain("At least one order item is required."));
    }

    [Test]
    public async Task CreateOrder_WithoutAuthentication_Returns401()
    {
        using var anonymousClient = _factory.CreateClient();   // без тестового заголовка

        var response = await anonymousClient.PostAsJsonAsync("/api/v1/orders", CreateRequest());

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task CreateOrder_ValidRequest_OrderCreated()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        User user = new()
        {
            Id = ShopikApiFactory.UserId,
            Email = "test@example.com",
            FirstName = "TestName"
        };
        ClientAccount clientAccount = new()
        {
            Id = ShopikApiFactory.ClientAccountId,
            UserId = user.Id,
            PhoneNumber = "380931234567"
        };
        user.ClientAccount = clientAccount;
        db.Users.Add(user);
        Product mouse = new()
        {
            Name = "Gaming Mouse",
            Description = "High precision gaming mouse",
            Price = 500m,
            Stock = 10,
            ImageUrl = "",
            Category = new Category { Name = "Test category", Slug = $"category-{Guid.NewGuid()}" },
            Producer = new Producer { Name = "Test producer", Slug = $"producer-{Guid.NewGuid()}" },
            CategoryId = Guid.Empty,
            ProducerId = Guid.Empty
        };
        db.Products.Add(mouse);
        await db.SaveChangesAsync();

        var request = CreateRequest() with
        {
            OrderItems =
            [
                new() {
                    ProductId = mouse.Id,
                    Quantity = 2
                }
            ]
        };

        var response = await _client.PostAsJsonAsync("/api/v1/orders", request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var body = await response.Content.ReadFromJsonAsync<APIResponse<OrderResponse>>();
        Assert.That(body!.Data!.TotalAmount, Is.EqualTo(1000m));

        using var afterScope = _factory.Services.CreateScope();
        var afterDb = afterScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var order = await afterDb.Orders.FindAsync(body.Data.Id);
        Assert.That(order, Is.Not.Null);
        Product product = await afterDb.Products.FindAsync(mouse.Id) ?? throw new KeyNotFoundException();
        Assert.That(product.Stock, Is.EqualTo(8));
    }

    private static CreateOrderRequest CreateRequest() => new()
    {
        OrderItems = [],
        Region = "Волинська область",
        City = "Луцьк",
        DeliveryService = DeliveryService.NovaPoshta,
        DeliveryPoint = "Відділення №1",
        PaymentMethod = PaymentMethod.CashOnDelivery,
        RecipientPhone = "+380931234567"
    };
}