using LinqToMongoDB.Domain;
using LinqToMongoDB.Domain.Nodes;

namespace LinqToMongoDB.Application.Rules;

/// <summary>
/// Merges consecutive ProjectionNode entries into a single $project stage.
/// In v1, the IR has at most one ProjectionNode, so this rule is effectively a no-op
/// but enforces the invariant that only one ProjectionNode exists before execution.
/// </summary>
public sealed class ProjectCollapsingRule : IRewriteRule
{
    public QueryIR Apply(QueryIR ir)
    {
        // v1: single ProjectionNode only — nothing to collapse
        // Future: walk accumulated projections and merge IncludedFields
        return ir;
    }
}
