using LinqToMongoDB;
using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;

// ── Connection ───────────────────────────────────────────────────────────────

var mongoUri = Environment.GetEnvironmentVariable("MONGO_URI") ?? "mongodb://localhost:27017";
var client = new MongoClient(mongoUri);
var db = client.GetDatabase("linq_to_mongo_demo");
var collection = db.GetCollection<Product>("products");

// ── Seed ─────────────────────────────────────────────────────────────────────

await collection.DeleteManyAsync(FilterDefinition<Product>.Empty);
await collection.InsertManyAsync(new[]
{
    new Product { Name = "Laptop",     Category = "Electronics", Price = 1299.99m, Stock = 45 },
    new Product { Name = "Mouse",      Category = "Electronics", Price =   29.99m, Stock = 200 },
    new Product { Name = "Keyboard",   Category = "Electronics", Price =   79.99m, Stock = 150 },
    new Product { Name = "Desk",       Category = "Furniture",   Price =  499.99m, Stock = 20 },
    new Product { Name = "Chair",      Category = "Furniture",   Price =  249.99m, Stock = 35 },
    new Product { Name = "Monitor",    Category = "Electronics", Price =  399.99m, Stock = 60 },
    new Product { Name = "Headphones", Category = "Electronics", Price =   89.99m, Stock = 80 },
    new Product { Name = "Webcam",     Category = "Electronics", Price =   59.99m, Stock = 0  },
});

Console.WriteLine("=== LinqToMongoDB Demo ===\n");

// ── 1. ToListAsync — all electronics ordered by price ────────────────────────

var electronics = await collection
    .AsLinqQueryable()
    .Where(p => p.Category == "Electronics")
    .OrderBy(p => p.Price)
    .ToListAsync();

Console.WriteLine("Electronics (ordered by price):");
foreach (var p in electronics)
    Console.WriteLine($"  {p.Name,-12} ${p.Price,8:F2}");

// ── 2. OrderBy + Take — 3 cheapest overall ───────────────────────────────────

var cheapest = await collection
    .AsLinqQueryable()
    .OrderBy(p => p.Price)
    .Take(3)
    .ToListAsync();

Console.WriteLine("\nTop 3 cheapest:");
foreach (var p in cheapest)
    Console.WriteLine($"  {p.Name,-12} ${p.Price,8:F2}");

// ── 3. CountAsync — in-stock items ───────────────────────────────────────────

var inStockCount = await collection
    .AsLinqQueryable()
    .Where(p => p.Stock > 0)
    .CountAsync();

Console.WriteLine($"\nIn-stock products: {inStockCount}");

// ── 4. AnyAsync — any furniture? ─────────────────────────────────────────────

var hasFurniture = await collection
    .AsLinqQueryable()
    .Where(p => p.Category == "Furniture")
    .AnyAsync();

Console.WriteLine($"Has furniture: {hasFurniture}");

// ── 5. FirstOrDefaultAsync — specific product ────────────────────────────────

var monitor = await collection
    .AsLinqQueryable()
    .Where(p => p.Name == "Monitor")
    .FirstOrDefaultAsync();

Console.WriteLine($"\nMonitor lookup: {monitor?.Name} at ${monitor?.Price:F2}");

// ── 6. Skip + Take — page 2, page size 3 ─────────────────────────────────────

var page2 = await collection
    .AsLinqQueryable()
    .OrderBy(p => p.Name)
    .Skip(3)
    .Take(3)
    .ToListAsync();

Console.WriteLine("\nPage 2 (alphabetical, size 3):");
foreach (var p in page2)
    Console.WriteLine($"  {p.Name}");

// ── 7. String Contains ───────────────────────────────────────────────────────

var withBoard = await collection
    .AsLinqQueryable()
    .Where(p => p.Name.Contains("board"))
    .ToListAsync();

Console.WriteLine($"\nProducts containing 'board': {string.Join(", ", withBoard.Select(p => p.Name))}");

// ── 8. Compound filter + OrderByDescending ───────────────────────────────────

var midRange = await collection
    .AsLinqQueryable()
    .Where(p => p.Price >= 50m && p.Price <= 200m)
    .OrderByDescending(p => p.Price)
    .ToListAsync();

Console.WriteLine("\nMid-range ($50–$200, descending):");
foreach (var p in midRange)
    Console.WriteLine($"  {p.Name,-12} ${p.Price,8:F2}");

Console.WriteLine("\nDone.");

// ── Model ─────────────────────────────────────────────────────────────────────

public sealed class Product
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = ObjectId.GenerateNewId().ToString();

    public string Name     { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal Price   { get; set; }
    public int Stock       { get; set; }
}
