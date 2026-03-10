using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace LinqToMongoDB.IntegrationTests.Models;

public sealed class OrderDocument
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string Id { get; set; } = ObjectId.GenerateNewId().ToString();

    public string CustomerId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    [BsonRepresentation(BsonType.Decimal128)]
    public decimal Amount { get; set; }
    public string Category { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
