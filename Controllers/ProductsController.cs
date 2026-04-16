using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProductsSearchApi.Data;
using ProductsSearchApi.Models;
using ProductsSearchApi.Services;
using System.Text.Json;

namespace ProductsSearchApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ProductsController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly EmbeddingService _embeddingService;

        public ProductsController(AppDbContext context, EmbeddingService embeddingService)
        {
            _context = context;
            _embeddingService = embeddingService;
        }

        [HttpPost]
        public async Task<ActionResult<Product>> AddProduct([FromBody] ProductDto dto)
        {
            var textToEmbed = $"Product: {dto.Name}. Description: {dto.Description}. Price: {dto.Price}";
            var embeddingArray = await _embeddingService.GetEmbeddingAsync(textToEmbed);
            
            var product = new Product
            {
                Name = dto.Name,
                Description = dto.Description,
                Price = dto.Price,
                Embedding = JsonSerializer.Serialize(embeddingArray)
            };

            _context.Products.Add(product);
            await _context.SaveChangesAsync();

            return Ok(product);
        }

        [HttpGet("search")]
        public async Task<ActionResult<IEnumerable<Product>>> Search([FromQuery] string query)
        {
            if (string.IsNullOrWhiteSpace(query))
                return BadRequest("Search query cannot be empty");

            var queryEmbedding = await _embeddingService.GetEmbeddingAsync(query);
            
            var allProducts = await _context.Products.ToListAsync();
            
            var scoredProducts = allProducts.Select(p => new 
            {
                Product = p,
                Similarity = CosineSimilarity(queryEmbedding, JsonSerializer.Deserialize<float[]>(p.Embedding) ?? Array.Empty<float>())
            })
            .OrderByDescending(x => x.Similarity)
            .Take(5)
            .Select(x => x.Product)
            .ToList();

            return Ok(scoredProducts);
        }

        [HttpPost("seed")]
        public async Task<IActionResult> Seed()
        {
            // Only seed if empty
            if (await _context.Products.AnyAsync())
            {
                return BadRequest("Database is already seeded.");
            }

            var seedData = new[] 
            {
                new ProductDto { Name = "Nike Running Shoes", Description = "Comfortable running shoes for daily use", Price = 4500 },
                new ProductDto { Name = "Adidas Sneakers", Description = "Stylish sneakers for casual wear", Price = 5500 },
                new ProductDto { Name = "Casio Watch", Description = "Digital watch with alarm and stopwatch", Price = 1200 },
                new ProductDto { Name = "Puma T-Shirt", Description = "Cotton t-shirt for summer", Price = 800 },
                new ProductDto { Name = "Sony Headphones", Description = "Noise cancelling wireless headphones", Price = 8000 }
            };

            foreach (var item in seedData)
            {
                var textToEmbed = $"Product: {item.Name}. Description: {item.Description}. Price: {item.Price}";
                var embeddingArray = await _embeddingService.GetEmbeddingAsync(textToEmbed);
                var product = new Product
                {
                    Name = item.Name,
                    Description = item.Description,
                    Price = item.Price,
                    Embedding = JsonSerializer.Serialize(embeddingArray)
                };
                _context.Products.Add(product);
            }

            await _context.SaveChangesAsync();
            return Ok(new { message = "Seeding completed successfully." });
        }

        private float CosineSimilarity(float[] vectorA, float[] vectorB)
        {
            if (vectorA.Length == 0 || vectorB.Length == 0 || vectorA.Length != vectorB.Length) return 0;
            float dotProduct = 0;
            float normA = 0;
            float normB = 0;
            for (int i = 0; i < vectorA.Length; i++)
            {
                dotProduct += vectorA[i] * vectorB[i];
                normA += vectorA[i] * vectorA[i];
                normB += vectorB[i] * vectorB[i];
            }
            if (normA == 0 || normB == 0) return 0;
            return dotProduct / (float)(Math.Sqrt(normA) * Math.Sqrt(normB));
        }
    }

    public class ProductDto
    {
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal Price { get; set; }
    }
}
