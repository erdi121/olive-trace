using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using OliveTrace.Core;

namespace OliveTrace.Web.Pages;

public sealed class ActivityModel(Ledger ledger, IEventStore store) : PageModel
{
    private const int Shown = 40;

    /// <summary>The newest entry on the page. Empty means the newest of all.</summary>
    [BindProperty(SupportsGet = true)]
    public long? To { get; set; }

    public long Total => ledger.LastSequence;

    public IReadOnlyList<(StoredEvent Stored, string Text)> Entries { get; private set; } = [];

    public ChainCheck? Check { get; private set; }

    public long? Newer { get; private set; }

    public long? Older { get; private set; }

    public Task OnGetAsync(CancellationToken cancellation) => ReadAsync(cancellation);

    public async Task OnPostCheckAsync(CancellationToken cancellation)
    {
        Check = await ledger.CheckChainAsync(cancellation);
        await ReadAsync(cancellation);
    }

    private async Task ReadAsync(CancellationToken cancellation)
    {
        var last = Math.Clamp(To ?? Total, 1, Total);
        var entries = new List<(StoredEvent, string)>(Shown);
        var before = Math.Max(0, last - Shown);
        await foreach (var stored in store.ReadAsync(before, (int)(last - before), cancellation))
        {
            entries.Add((stored, Words.Describe(stored.Read(), ledger.Estate)));
        }

        entries.Reverse();
        Entries = entries;
        Newer = last < Total ? Math.Min(Total, last + Shown) : null;
        Older = last > Shown ? last - Shown : null;
    }
}
