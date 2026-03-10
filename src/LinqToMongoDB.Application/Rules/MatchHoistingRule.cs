using LinqToMongoDB.Domain;

namespace LinqToMongoDB.Application.Rules;

/// <summary>
/// Ensures the filter stage is positioned as early as possible in the pipeline
/// (before sort and projection nodes). In the IR model, Filter is always a top-level
/// property on QueryIR; this rule validates and re-affirms that invariant.
/// The actual MongoDB pipeline stage ordering is enforced by PipelineStageBuilder
/// which emits $match first. This rule is a no-op structurally but acts as a
/// gate — future IR extensions that produce filter-like nodes inside groups
/// would hoist them here.
/// </summary>
public sealed class MatchHoistingRule : IRewriteRule
{
    public QueryIR Apply(QueryIR ir) => ir; // Filter is always top-level in v1 IR — already hoisted
}
