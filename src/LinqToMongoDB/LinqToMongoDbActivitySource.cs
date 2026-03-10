using System.Diagnostics;

namespace LinqToMongoDB;

internal static class LinqToMongoDbActivitySource
{
    internal static readonly ActivitySource Source = new("LinqToMongoDB", "1.0.0");
}
