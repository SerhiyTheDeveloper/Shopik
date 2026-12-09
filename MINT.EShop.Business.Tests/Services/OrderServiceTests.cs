using MINT.EShop.Business.DTOs.OrderItems;
using MINT.EShop.Business.DTOs.Orders;
using MINT.EShop.Business.Services;
using MINT.EShop.Core.Entities.Order;
using MINT.EShop.Core.Entities.Product;
using MINT.EShop.Core.Entities.UserData;
using MINT.EShop.Core.Enums;
using MINT.EShop.Core.Interfaces;
using Moq;
using System.Xml.Linq;

namespace MINT.EShop.Business.Tests.Services
{
    [TestFixture]
    public class OrderServiceTests
    {
        private Mock<IUnitOfWork> _unitOfWorkMock = null!;
        private Mock<IOrderRepository> _ordersMock = null!;
        private Mock<IProductRepository> _productsMock = null!;
        private Mock<IUserRepository> _usersMock = null!;
        private OrderService _sut = null!;

        private static readonly Guid _userId = Guid.NewGuid();
        private static readonly Guid _clientAccountId = Guid.NewGuid();

        [SetUp]
        public void SetUp()
        {
            _ordersMock = new Mock<IOrderRepository>();
            _productsMock = new Mock<IProductRepository>();
            _usersMock = new Mock<IUserRepository>();

            _unitOfWorkMock = new Mock<IUnitOfWork>();
            _unitOfWorkMock.Setup(u => u.Orders).Returns(_ordersMock.Object);
            _unitOfWorkMock.Setup(u => u.Products).Returns(_productsMock.Object);
            _unitOfWorkMock.Setup(u => u.Users).Returns(_usersMock.Object);

            _sut = new OrderService(_unitOfWorkMock.Object);
        }

        [Test]
        public async Task UpdateStatusAsync_OrderNotFound_ReturnsFalseAndSavesNothing()
        {
            var result = await _sut.UpdateStatusAsync(Guid.NewGuid(), OrderStatus.Paid);

            Assert.That(result, Is.False);
            _unitOfWorkMock.Verify(u => u.CompleteAsync(), Times.Never());
        }

        [TestCase(OrderStatus.Delivered)]
        [TestCase(OrderStatus.Paid)]
        [TestCase(OrderStatus.Pending)]
        [TestCase(OrderStatus.Shipped)]
        public void UpdateStatusAsync_CancelledOrderToOtherStatus_ThrowsInvalidAndSavesNothing(OrderStatus status)
        {
            Order order = CreateOrder(OrderStatus.Cancelled);
            _ordersMock.Setup(o => o.GetByIdAsync(order.Id)).ReturnsAsync(order);

            Assert.ThrowsAsync<InvalidOperationException>(() => _sut.UpdateStatusAsync(order.Id, status));
            _unitOfWorkMock.Verify(u => u.CompleteAsync(), Times.Never());
        }

        [TestCase(OrderStatus.Pending)]
        [TestCase(OrderStatus.Paid)]
        public async Task UpdateStatusAsync_CancelFromPendingOrPaid_RestocksProducts(OrderStatus status)
        {
            Product mouse = CreateProduct(10, 500m);
            Product keyboard = CreateProduct(5, 1500m);
            SetUpProducts(mouse, keyboard);
            Order order = SetUpOrder(status, (mouse, 2), (keyboard, 1));

            var result = await _sut.UpdateStatusAsync(order.Id, OrderStatus.Cancelled);

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.True);
                Assert.That(order.Status, Is.EqualTo(OrderStatus.Cancelled));
                Assert.That(mouse.Stock, Is.EqualTo(12));
                Assert.That(keyboard.Stock, Is.EqualTo(6));
            });
            _unitOfWorkMock.Verify(u => u.CompleteAsync(), Times.Once());
        }

        [TestCase(OrderStatus.Shipped)]
        [TestCase(OrderStatus.Delivered)]
        public async Task UpdateStatusAsync_CancelFromShippedOrDelivered_DoesNotRestock(OrderStatus status)
        {
            Product mouse = CreateProduct(10, 500m);
            Product keyboard = CreateProduct(5, 1500m);
            SetUpProducts(mouse, keyboard);
            Order order = SetUpOrder(status, (mouse, 2), (keyboard, 1));

            var result = await _sut.UpdateStatusAsync(order.Id, OrderStatus.Cancelled);

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.True);
                Assert.That(order.Status, Is.EqualTo(OrderStatus.Cancelled));
                Assert.That(mouse.Stock, Is.EqualTo(10));
                Assert.That(keyboard.Stock, Is.EqualTo(5));
            });
            _unitOfWorkMock.Verify(u => u.CompleteAsync(), Times.Once());
        }

        [Test]
        public async Task UpdateStatusAsync_CancelAlreadyCancelled_DoesNotRestock()
        {
            Product mouse = CreateProduct(10, 500m);
            Product keyboard = CreateProduct(5, 1500m);
            SetUpProducts(mouse, keyboard);
            Order order = SetUpOrder(OrderStatus.Cancelled, (mouse, 2), (keyboard, 1));

            var result = await _sut.UpdateStatusAsync(order.Id, OrderStatus.Cancelled);

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.True);
                Assert.That(order.Status, Is.EqualTo(OrderStatus.Cancelled));
                Assert.That(mouse.Stock, Is.EqualTo(10));
                Assert.That(keyboard.Stock, Is.EqualTo(5));
            });
            _unitOfWorkMock.Verify(u => u.CompleteAsync(), Times.Once());
        }

        [TestCase(OrderStatus.Pending, OrderStatus.Paid)]
        [TestCase(OrderStatus.Paid, OrderStatus.Shipped)]
        [TestCase(OrderStatus.Shipped, OrderStatus.Delivered)]
        [TestCase(OrderStatus.Delivered, OrderStatus.Pending)]
        public async Task UpdateStatusAsync_ValidTransitionWithoutCancellation_ChangesStatus(OrderStatus from, OrderStatus to)
        {
            Product mouse = CreateProduct(10, 500m);
            Product keyboard = CreateProduct(5, 1500m);
            SetUpProducts(mouse, keyboard);
            Order order = SetUpOrder(from, (mouse, 2), (keyboard, 1));

            var result = await _sut.UpdateStatusAsync(order.Id, to);

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.True);
                Assert.That(order.Status, Is.EqualTo(to));
                Assert.That(mouse.Stock, Is.EqualTo(10));
                Assert.That(keyboard.Stock, Is.EqualTo(5));
            });
            _unitOfWorkMock.Verify(u => u.CompleteAsync(), Times.Once());
        }

        [Test]
        public async Task CancelMyAsync_OrderNotFound_ReturnsFalseAndSavesNothing()
        {
            //_usersMock.Setup(u => u.GetByIdAsync(_userId)).ReturnsAsync(new User
            //{
            //    Id = _userId,
            //    Email = "test@gmail.com",
            //    FirstName = "User",
            //    ClientAccount = new ClientAccount
            //    {
            //        Id = _clientAccountId,
            //        PhoneNumber = "0000000000",
            //        UserId = _userId
            //    }
            //});
            var result = await _sut.CancelMyAsync(_clientAccountId, Guid.NewGuid());

            Assert.That(result, Is.False);
            _unitOfWorkMock.Verify(u => u.CompleteAsync(), Times.Never());
        }

        [Test]
        public void CancelMyAsync_OtherClientOrder_ThrowsUnauthorizedAndSavesNothing()
        {
            Order order = CreateOrder();
            _ordersMock.Setup(o => o.GetByIdAsync(order.Id)).ReturnsAsync(order);

            Assert.ThrowsAsync<UnauthorizedAccessException>(() => _sut.CancelMyAsync(Guid.NewGuid(), order.Id));
            _unitOfWorkMock.Verify(u => u.CompleteAsync(), Times.Never());
        }

        [TestCase(OrderStatus.Shipped)]
        [TestCase(OrderStatus.Delivered)]
        [TestCase(OrderStatus.Paid)]
        public void CancelMyAsync_OrderNotPending_ThrowsInvalidAndSavesNothing(OrderStatus status)
        {
            Order order = CreateOrder(status);
            _ordersMock.Setup(o => o.GetByIdAsync(order.Id)).ReturnsAsync(order);

            Assert.ThrowsAsync<InvalidOperationException>(() => _sut.CancelMyAsync(_clientAccountId, order.Id));
            _unitOfWorkMock.Verify(u => u.CompleteAsync(), Times.Never());
        }

        [Test]
        public async Task CancelMyAsync_AlreadyCancelled_ReturnsTrueWithoutChanges()
        {
            Order order = CreateOrder(OrderStatus.Cancelled);
            _ordersMock.Setup(o => o.GetByIdAsync(order.Id)).ReturnsAsync(order);

            var result = await _sut.CancelMyAsync(_clientAccountId, order.Id);

            Assert.That(result, Is.True);
            _unitOfWorkMock.Verify(u => u.CompleteAsync(), Times.Never());
        }

        [Test]
        public async Task CancelMyAsync_PendingOrder_CancelsAndRestocks()
        {
            Product mouse = CreateProduct(10, 500m);
            Product keyboard = CreateProduct(5, 1500m);
            SetUpProducts(mouse, keyboard);
            Order order = SetUpOrder(OrderStatus.Pending, (mouse, 2), (keyboard, 1));

            var result = await _sut.CancelMyAsync(_clientAccountId, order.Id);

            Assert.Multiple(() =>
            {
                Assert.That(result, Is.True);
                Assert.That(order.Status, Is.EqualTo(OrderStatus.Cancelled));
                Assert.That(mouse.Stock, Is.EqualTo(12));
                Assert.That(keyboard.Stock, Is.EqualTo(6));
            });
            _unitOfWorkMock.Verify(u => u.CompleteAsync(), Times.Once());
        }

        [Test]
        public void CreateAsync_UserNotFound_ThrowsKeyNotFoundAndSavesNothing()
        {
            CreateOrderRequest orderRequest = CreateOrderRequest();

            var ex = Assert.ThrowsAsync<KeyNotFoundException>(() => _sut.CreateAsync(Guid.NewGuid(), orderRequest));
            Assert.That(ex?.Message, Is.EqualTo("User not found."));
            _unitOfWorkMock.Verify(u => u.CompleteAsync(), Times.Never());
        }

        [Test]
        public void CreateAsync_ProductNotFound_ThrowsKeyNotFoundAndSavesNothing()
        {
            SetUpUser();
            CreateOrderRequest orderRequest = CreateOrderRequest(orderItems: (Guid.NewGuid(), 2));

            var ex = Assert.ThrowsAsync<KeyNotFoundException>(() => _sut.CreateAsync(_userId, orderRequest));
            Assert.That(ex?.Message, Is.EqualTo($"Product with ID {orderRequest.OrderItems[0].ProductId} not found."));
            _unitOfWorkMock.Verify(u => u.CompleteAsync(), Times.Never());
        }

        [Test]
        public void CreateAsync_NotEnoughStock_InvalidAndSavesNothing()
        {
            Product mouse = CreateProduct(1, 500m);
            SetUpProducts(mouse);
            SetUpUser();
            CreateOrderRequest orderRequest = CreateOrderRequest(orderItems: (mouse.Id, 2));

            var ex = Assert.ThrowsAsync<InvalidOperationException>(() => _sut.CreateAsync(_userId, orderRequest));
            Assert.That(ex?.Message, Does.Contain($"Not enough stock"));
            _unitOfWorkMock.Verify(u => u.CompleteAsync(), Times.Never());
        }

        [Test]
        public async Task CreateAsync_QuantityEqualsStock_CreatesOrderAndEmptiesStock()
        {
            Product mouse = CreateProduct(2, 500m);
            SetUpProducts(mouse);
            SetUpUser();
            CreateOrderRequest orderRequest = CreateOrderRequest(orderItems: (mouse.Id, 2));

            await _sut.CreateAsync(_userId, orderRequest);

            Assert.That(mouse.Stock, Is.EqualTo(0));
        }

        [Test]
        public async Task CreateAsync_ValidRequest_SavesOrderOnce()
        {
            Product mouse = CreateProduct(10, 500m);
            SetUpProducts(mouse);
            SetUpUser();
            CreateOrderRequest orderRequest = CreateOrderRequest(orderItems: (mouse.Id, 2));

            var result = await _sut.CreateAsync(_userId, orderRequest);

            _ordersMock.Verify(o => o.AddAsync(It.IsAny<Order>()), Times.Once());
            _unitOfWorkMock.Verify(u => u.CompleteAsync(), Times.Once());
        }

        [Test]
        public async Task CreateAsync_ValidRequest_CreatesOrderWithTrimmedAndCorrectData()
        {
            Product mouse = CreateProduct(10, 500m);
            Product keyboard = CreateProduct(5, 1500m);
            SetUpProducts(mouse, keyboard);
            SetUpUser();
            CreateOrderRequest orderRequest = CreateOrderRequest(
                "Volyn ", " Lutsk", " Galushevski Street ", " 1234567890   ", (mouse.Id, 2), (keyboard.Id, 1));
            
            var result = await _sut.CreateAsync(_userId, orderRequest);
            
            Assert.Multiple(() =>
            {
                Assert.That(result.Id, Is.Not.EqualTo(Guid.Empty));
                Assert.That(result.ClientId, Is.EqualTo(_clientAccountId));
                Assert.That(result.OrderDate, Is.EqualTo(DateTime.UtcNow).Within(TimeSpan.FromSeconds(5)));
                Assert.That(result.Status, Is.EqualTo(OrderStatus.Pending));
                Assert.That(result.TotalAmount, Is.EqualTo(2500m));
                Assert.That(result.Region, Is.EqualTo("Volyn"));
                Assert.That(result.City, Is.EqualTo("Lutsk"));
                Assert.That(result.DeliveryService, Is.EqualTo(orderRequest.DeliveryService));
                Assert.That(result.DeliveryPoint, Is.EqualTo("Galushevski Street"));
                Assert.That(result.PaymentMethod, Is.EqualTo(orderRequest.PaymentMethod));
                Assert.That(result.RecipientPhone, Is.EqualTo("1234567890"));
                Assert.That(result.OrderItems, Has.Count.EqualTo(2));
                Assert.That(result.OrderItems[0].ProductId, Is.EqualTo(mouse.Id));
                Assert.That(result.OrderItems[0].Quantity, Is.EqualTo(2));
                Assert.That(result.OrderItems[0].UnitPrice, Is.EqualTo(mouse.Price));
                Assert.That(result.OrderItems[1].ProductId, Is.EqualTo(keyboard.Id));
                Assert.That(result.OrderItems[1].Quantity, Is.EqualTo(1));
                Assert.That(result.OrderItems[1].UnitPrice, Is.EqualTo(keyboard.Price));
            });
        }

        [Test]
        public async Task CreateAsync_ValidRequest_ReducesProductStock()
        {
            Product mouse = CreateProduct(10, 500m);
            Product keyboard = CreateProduct(5, 1500m);
            SetUpProducts(mouse, keyboard);
            SetUpUser();
            CreateOrderRequest orderRequest = CreateOrderRequest(orderItems: [(mouse.Id, 2), (keyboard.Id, 1)]);

            await _sut.CreateAsync(_userId, orderRequest);

            Assert.Multiple(() =>
            {
                Assert.That(mouse.Stock, Is.EqualTo(8));
                Assert.That(keyboard.Stock, Is.EqualTo(4));
            });
        }

        private static Product CreateProduct(int stock, decimal price) => new()
        {
            Id = Guid.NewGuid(),
            Name = "Test product",
            Description = "",
            Price = price,
            Stock = stock,
            CategoryId = Guid.NewGuid(),
            ProducerId = Guid.NewGuid(),
            ImageUrl = ""
        };

        private static Order CreateOrder(OrderStatus orderStatus = OrderStatus.Pending, decimal totalAmount = 0) => new()
        {
            Id = Guid.NewGuid(),
            ClientAccountId = _clientAccountId,
            OrderDate = DateTime.UtcNow,
            TotalAmount = totalAmount,
            Region = "",
            City = "",
            DeliveryService = DeliveryService.NovaPoshta,
            DeliveryPoint = "",
            PaymentMethod = PaymentMethod.CashOnDelivery,
            RecipientPhone = "",
            Status = orderStatus
        };

        private static CreateOrderRequest CreateOrderRequest(
            string region = "Test region", string city = "Test city", string deliveryPoint = "Test point",
            string recipientPhone = "0000000000", params (Guid ProductId, int Quantity)[] orderItems)
            => new()
        {
            Region = region,
            City = city,
            DeliveryService = DeliveryService.NovaPoshta,
            DeliveryPoint = deliveryPoint,
            PaymentMethod = PaymentMethod.CashOnDelivery,
            RecipientPhone = recipientPhone,
            OrderItems = orderItems.Select(item => new CreateOrderItemRequest
            {
                ProductId = item.ProductId,
                Quantity = item.Quantity
            }).ToList()
        };

        private static void AddItem(Order order, Product product, int quantity) => order.OrderItems.Add(new OrderItem
        {
           OrderId = order.Id,
           ProductId = product.Id,
           Quantity = quantity,
           UnitPrice = product.Price
        });

        private void SetUpProducts(params Product[] products) => _productsMock
            .Setup(p => p.GetByIdsAsync(It.Is<IEnumerable<Guid>>(ids => products
                .All(product => ids.Contains(product.Id)))))
            .ReturnsAsync(products);

        private Order SetUpOrder(OrderStatus status, params (Product Product, int Quantity)[] items)
        {
            var order = CreateOrder(status);
            foreach (var (product, quantity) in items)
                AddItem(order, product, quantity);

            _ordersMock.Setup(o => o.GetByIdAsync(order.Id)).ReturnsAsync(order);
            return order;
        }

        private void SetUpUser()
        {
            _usersMock.Setup(u => u.GetByIdAsync(_userId)).ReturnsAsync(new User
            {
                Id = _userId,
                Email = "test@example.com",
                FirstName = "Test",
                ClientAccount = new ClientAccount
                {
                    Id = _clientAccountId,
                    PhoneNumber = "0000000000",
                    UserId = _userId
                }
            });
        }
    }
}
