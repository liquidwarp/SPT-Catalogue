using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Liquidwarp.Catalogue;

// One instance per connected client profile. The server's durable receipt decides the outcome,
// even when the inventory callback was lost or reported a transport error.
public sealed class SpawnSession
{
    private long _lastSequence;
    private bool _uncertain;
    private bool _busy;

    public void Resume(long sequence)
    {
        if (!_busy && !_uncertain) _lastSequence = Math.Max(_lastSequence, sequence);
    }

    public async Task<SpawnReceipt> Issue(IReadOnlyList<SpawnLine> lines, ISet<string> unlocked,
        Func<long, IReadOnlyList<SpawnLine>, Task<string>> send, Func<Task<SpawnReceipt>> readReceipt)
    {
        if (_busy) throw new SpawnNotice("A gear request is still pending.");
        _busy = true;
        try
        {
            if (_uncertain)
            {
                var recovered = await readReceipt();
                var landed = recovered.Sequence > _lastSequence;
                _lastSequence = recovered.Sequence;
                _uncertain = false;
                if (landed) throw new SpawnNotice("Your previous request reached your inventory. Reopen the profile if the items are missing.");
            }

            // The catalogue may have changed since the player opened the picker.
            foreach (var line in lines)
            {
                if (!unlocked.Contains(line.TemplateId))
                    throw new SpawnNotice("The requested gear is no longer in your catalogue.");
                if (line.BuildParts != null)
                    foreach (var part in line.BuildParts)
                        if (!unlocked.Contains(part.TemplateId))
                            throw new SpawnNotice("The requested build is no longer unlocked.");
            }

            var sequence = checked(_lastSequence + 1);
            _uncertain = true;
            var error = await send(sequence, lines);
            var receipt = await readReceipt();
            _lastSequence = receipt.Sequence;
            _uncertain = false;
            if (receipt.Sequence >= sequence && (receipt.Sequence != sequence || !GearProtocol.SameRequest(lines, receipt.Lines)))
                throw new SpawnNotice("The receipt belongs to another gear request. Check your stash before trying again.");
            if (receipt.Sequence != sequence)
            {
                if (!string.IsNullOrEmpty(error)) throw new SpawnNotice(error);
                throw new SpawnNotice(lines is [{ Target: not null }]
                    ? "Could not place the item in the selected grid."
                    : "Gear was not issued. Check the space in your stash and try again.");
            }
            return receipt;
        }
        finally { _busy = false; }
    }
}

public sealed class SpawnNotice : Exception
{
    public SpawnNotice(string message) : base(message) { }
}

public enum StashUseResult { NotIssued, Applied, InStash }

public static class StashSelection
{
    public static async Task<StashUseResult> IssueAndUse<T>(string template, Func<string, Task<List<T>?>> issue, Func<T, bool> use,
        Func<bool>? discardParts = null)
    {
        var discardAtClick = discardParts?.Invoke();
        var items = await issue(template);
        if (items == null || items.Count == 0) return StashUseResult.NotIssued;
        // A live swap re-enters Select, which reads the current setting when deciding what to discard.
        if (discardAtClick != discardParts?.Invoke()) return StashUseResult.InStash;
        return items.Count == 1 && use(items[0]) ? StashUseResult.Applied : StashUseResult.InStash;
    }
}
