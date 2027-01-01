namespace AxiomSharp.Logic;

/// <summary>Inference rule by which a clause was derived.</summary>
public enum ClauseRule
{
    /// <summary>A clause of the problem.</summary>
    Input,

    /// <summary>An axiom of equality.</summary>
    EqualityAxiom,

    /// <summary>Binary resolution.</summary>
    Resolution,

    /// <summary>Factoring.</summary>
    Factoring,

    /// <summary>Equality resolution.</summary>
    EqualityResolution,

    /// <summary>Paramodulation.</summary>
    Paramodulation,

    /// <summary>Rewriting with a unit equation.</summary>
    Demodulation,
}

internal static class ClauseRuleText
{
    public static string Describe(this ClauseRule value) => value switch
    {
        ClauseRule.Input => "input",
        ClauseRule.EqualityAxiom => "equality axiom",
        ClauseRule.Resolution => "resolution",
        ClauseRule.Factoring => "factoring",
        ClauseRule.EqualityResolution => "equality resolution",
        ClauseRule.Paramodulation => "paramodulation",
        ClauseRule.Demodulation => "demodulation",
        _ => value.ToString(),
    };
}
