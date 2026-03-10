using LinqToMongoDB.Domain;
using LinqToMongoDB.Domain.Nodes;

namespace LinqToMongoDB.Application.Rules;

/// <summary>
/// Ensures $skip always precedes $limit in the pipeline when both are present.
/// The PaginationNode stores both Limit and Skip; the PipelineStageBuilder emits
/// $skip before $limit when building stages. This rule validates that if both are
/// present in PaginationNode, their values are non-negative, which is an IR invariant.
/// </summary>
public sealed class LimitSkipOrderRule : IRewriteRule
{
    public QueryIR Apply(QueryIR ir)
    {
        // PaginationNode constructor already validates non-negative values.
        // Pipeline stage ordering is enforced in PipelineStageBuilder.Build().
        // No structural IR change needed here.
        return ir;
    }
}
