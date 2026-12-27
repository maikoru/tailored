namespace Tailored;

/// <summary>
/// The engine's verdict for one input class during a diagnostic walk. Produced by
/// <see cref="Tailor.Explain"/> and <see cref="Tailor.ExplainOver"/>; unlike Merge these
/// methods are never cached - the decisions rebuild per call so the trace can name the
/// evicting class, which the fast path deliberately throws away.
/// </summary>
/// <param name="ClassName">The input class as written.</param>
/// <param name="ClassGroupId">The class group it resolved to, or null for external and
/// unrecognized classes - which are always kept.</param>
/// <param name="Kept">False when a later class in the same group evicted this one.</param>
/// <param name="EvictedBy">The winning class's name, or null when kept.</param>
public sealed record MergeDecision(
    string ClassName,
    string? ClassGroupId,
    bool Kept,
    string? EvictedBy
);

/// <summary>A merge result plus one decision per input class, in input order.</summary>
/// <param name="Result">Exactly what Merge/MergeOver would return for the same inputs.</param>
/// <param name="Decisions">Per-class verdicts; for ExplainOver, base classes come first.</param>
public sealed record MergeOutcome(string Result, IReadOnlyList<MergeDecision> Decisions);

/// <summary>
/// One suspect class found by <see cref="Tailor.Check"/>. Advisory by design: a finding
/// names a registration shape that is almost certainly unintended, but only the owner
/// knows whether evicting Tailwind's vocabulary was the plan.
/// </summary>
/// <param name="ClassName">The suspect class, as sampled.</param>
/// <param name="Reason">What about it looks wrong, phrased for a config file's author.</param>
public sealed record CheckFinding(string ClassName, string Reason);

/// <summary>The result of a registration check; empty findings means every sample behaved.</summary>
/// <param name="Findings">Suspect classes with their reasons.</param>
public sealed record CheckReport(IReadOnlyList<CheckFinding> Findings)
{
    /// <summary>True when no suspect was found - the common case for a healthy config.</summary>
    public bool IsClean => Findings.Count == 0;
}
