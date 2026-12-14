namespace MINT.EShop.Core.Entities.Product
{
    public class Category
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public required string Name { get; set; }
        public required string Slug { get; set; }
        public List<Product> Products { get; set; } = [];
    }
}
