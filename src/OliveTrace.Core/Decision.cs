using System.Collections.Immutable;

namespace OliveTrace.Core;

/// <summary>A broken rule, in words that tell the user what to do.</summary>
public sealed record Problem(string Field, string Message);

/// <summary>The outcome of an operation: either the events it causes, or the reasons why not.</summary>
public sealed record Decision
{
    private Decision(ImmutableArray<EstateEvent> events, ImmutableArray<Problem> problems)
    {
        Events = events;
        Problems = problems;
    }

    public ImmutableArray<EstateEvent> Events { get; }

    public ImmutableArray<Problem> Problems { get; }

    public bool IsAccepted => Problems.IsEmpty;

    public static Decision Accept(params ReadOnlySpan<EstateEvent> events) => new([.. events], []);

    public static Decision Reject(params ReadOnlySpan<Problem> problems) => new([], [.. problems]);
}

/// <summary>Collects broken rules, so the user sees all of them at once.</summary>
public sealed class Checks
{
    private readonly List<Problem> problems = [];

    public Checks That(bool rule, string field, string messageIfBroken)
    {
        if (!rule)
        {
            problems.Add(new Problem(field, messageIfBroken));
        }

        return this;
    }

    public Decision Then(Func<EstateEvent[]> events) =>
        problems.Count == 0 ? Decision.Accept(events()) : Decision.Reject([.. problems]);
}
