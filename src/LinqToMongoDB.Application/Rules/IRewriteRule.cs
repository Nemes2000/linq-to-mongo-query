using LinqToMongoDB.Domain;

namespace LinqToMongoDB.Application.Rules;

public interface IRewriteRule
{
    QueryIR Apply(QueryIR ir);
}
